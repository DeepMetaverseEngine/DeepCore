#nullable enable
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using DeepEditor.Contracts;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;
using DeepMetaGame.Tools.FuncData;
using DeepMetaGame.Tools.SaveAll;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class CardTools
{
    // Run() normally invokes dotnet without checking its exit code. Keep its source
    // generator intact, then run the checked build only when explicitly requested.
    private sealed class Sources(EditorTemplatesData data, SaveEditorRuntime runtime) : CardRuntimeGenerator(data, runtime)
    {
        public override int BuildCardProject() => 0;
    }

    // CardRuntimeGenerator interpolates text verbatim into comments and string literals.
    private static void ValidateComment(string? name)
    {
        if (name?.IndexOfAny(['\r', '\n', '\u0085', '\u2028', '\u2029']) >= 0)
            throw Invalid("Template names used for card generation must be single-line.");
    }

    private static void ValidateLiteral(object? value)
    {
        if (value is string text)
        {
            ValidateComment(text);
            if (text.Contains('"') || text.Contains('\\'))
                throw Invalid("The card generator cannot escape quotes or backslashes.");
        }
        // Existing numeric editor controls may persist a decimal value even for
        // Int32 or Single columns. Keep the generator's original formatting.
        else if (!(value is bool or byte or sbyte or short or ushort or int or uint or long or ulong or decimal ||
                   value is float f && float.IsFinite(f) || value is double d && double.IsFinite(d) ||
                   value is Enum e && Enum.IsDefined(e.GetType(), e)))
            throw Invalid("Unsupported literal in card levels.");
    }

    private static async Task<JsonObject> Generate(EditorCall call, CancellationToken ct)
    {
        bool compile = call.Tool == "card.compile";
        const string project = "GameEditor.Code.csproj", assembly = "GameEditor.Code.dll";
        string destination = Path.Combine(call.Root, "code");
        string output = compile ? Path.Combine("bin", "Debug", assembly) : project;
        string OutputPath(string path) => ChangeJournal.RequirePath(call.Root, Path.Combine(destination, path));
        if (call.BaseRevision != null && ChangeJournal.Revision(OutputPath(output)) != call.BaseRevision)
            throw new EditorFault("REVISION_CONFLICT", $"The output has changed: {output}");

        string directory = Path.GetDirectoryName(TemplateTools.PathOf(call, "cards", 1))!;
        var data = new EditorTemplatesData();
        foreach (var path in Directory.EnumerateFiles(directory, "*.xml"))
        {
            ct.ThrowIfCancellationRequested();
            if (!int.TryParse(Path.GetFileNameWithoutExtension(path), out var id) || id <= 0) continue;
            var card = TemplateTools.Load<CardTemplate>(call, id);
            foreach (var field in card.Fields)
                foreach (var cell in field.Levels ?? [])
                    ValidateLiteral(cell.FieldValue);
            data.Put(card);
        }
        if (data.Cards.Count == 0) throw new EditorFault("NOT_FOUND", "No card templates to generate.");
        LoadTargets(call, data, ct);
        foreach (var target in data.AllTemplates()) ValidateComment(target.Name);

        // Publish only complete generator output. The sibling staging directory keeps
        // the project's ../bin references and prevents unrelated .cs files entering the DLL.
        string stage = Path.Combine(call.Root, ".deepeditor-cards-" + Guid.NewGuid().ToString("N"));
        var config = new SaveEditorConfig
        {
            cardBakeDir = new DirectoryInfo(Path.Combine(stage, "Cards")),
            cardBakeCSProjFile = new FileInfo(Path.Combine(stage, project))
        };
        var runtime = new SaveEditorRuntime(new DirectoryInfo(call.DataRoot), config);
        var files = data.Cards.Values.Select(c => Path.Combine("Cards", $"card_{c.ID}.cs")).ToList();
        files.Add(Path.Combine("Cards", "cards.cs"));
        files.Add(project);
        if (compile)
            foreach (var suffix in new[] { ".dll", ".pdb", ".deps.json" })
                files.Add(Path.Combine("bin", "Debug", "GameEditor.Code" + suffix));
        var before = files.ToDictionary(path => path, path => ChangeJournal.Revision(OutputPath(path)));
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            runtime.BakeCardDir.Create();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            new Sources(data, runtime).Run();
            ct.ThrowIfCancellationRequested();
            if (compile)
            {
                await Build(stage, project, ct);
                if (AssemblyName.GetAssemblyName(Path.Combine(stage, output)).Name != "GameEditor.Code")
                    throw new EditorFault("BUILD_FAILED", "Unexpected assembly after dotnet build.");
            }
            var changed = files.Where(path => ChangeJournal.Revision(Path.Combine(stage, path)) != before[path]).ToList();
            ChangeJournal.CaptureMany(call, changed.Select(OutputPath));
            foreach (string file in changed)
            {
                ct.ThrowIfCancellationRequested();
                ChangeJournal.WriteAllBytes(call, OutputPath(file), File.ReadAllBytes(Path.Combine(stage, file)), before[file]);
            }
            return Wire.Node(new
            {
                cards = data.Cards.Count, compiled = compile, exitCode = compile ? 0 : (int?)null,
                project = Path.Combine("code", project), output = Path.Combine("code", output),
                revision = ChangeJournal.Revision(OutputPath(output)), changed = changed.Count
            })!.AsObject();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    private static async Task Build(string directory, string project, CancellationToken ct)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            ArgumentList = { "build", project, "-o", Path.Combine(directory, "bin", "Debug"), "-c", "Debug",
                "--nologo", "-v:q", "-p:NuGetAudit=false" }
        };
        using var process = Process.Start(start) ?? throw new EditorFault("BUILD_FAILED", "Cannot start dotnet.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            ct.ThrowIfCancellationRequested();
            throw new EditorFault("BUILD_TIMEOUT", "Card compilation exceeded three minutes.", true);
        }
        string log = await stderr + await stdout;
        if (process.ExitCode != 0)
            throw new EditorFault("BUILD_FAILED", $"dotnet build exited {process.ExitCode}. {log[..Math.Min(log.Length, 6000)]}");
    }
}
