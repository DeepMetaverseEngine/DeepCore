#nullable enable
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepMetaGame.Data.ZoneEditor;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class DataTools
{
    private static async Task<string> Run(EditorCall call, string dll, IEnumerable<string> args, CancellationToken ct)
    {
        var program = Under(call, call.Root, dll);
        if (!File.Exists(program)) throw new EditorFault("NOT_AVAILABLE", $"Missing project tool: {dll}");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(program)!,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true
        };
        start.Environment["DEEPEDITOR_AUTOMATION"] = "1";
        start.ArgumentList.Add(program);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw Failed($"Cannot start {dll}.");
        process.StandardInput.Close();
        var log = new StringBuilder();
        string? error = null;
        // Some editor commands log validation failures and still exit successfully.
        var failures = new Regex(@"\b(?:ERROR|FATAL)\b|(?:^|\s)error [A-Z]+\d+:|\bDone ExitCode=-?[1-9]\d*|\w+Exception:|Load XLS (?:Sheet )?Error|生成失败|编译失败|烘焙失败",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        async Task Drain(StreamReader reader)
        {
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                lock (log)
                {
                    if (error == null && failures.IsMatch(line)) error = line[..Math.Min(line.Length, 1200)];
                    log.AppendLine(line);
                    if (log.Length > 8192) log.Remove(0, log.Length - 8192);
                }
            }
        }
        var output = Drain(process.StandardOutput);
        var stderr = Drain(process.StandardError);
        try { await process.WaitForExitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        finally { await Task.WhenAll(output, stderr).ConfigureAwait(false); }
        if (process.ExitCode != 0 || error != null)
            throw Failed($"{dll} exited with {process.ExitCode}. {error}\n{log}");
        return log.ToString();
    }

    // The project exporter may synchronize Excel and scenes even for an XLS-only
    // request. Capture these and generated card sources/assemblies, not just JSON.
    private static HashSet<string> BakeFiles(EditorCall call, string command)
    {
        var files = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        void Scan(string root, string glob = "*")
        {
            // Validate ancestors even when an output directory is currently empty.
            Under(call, root, ".path-check");
            files.UnionWith(Files(root, glob));
        }
        if (command is "xls2lang" or "lang2prop")
        {
            Scan(Source(call, "lang"));
            Scan(Path.Combine(call.Root, "templates", "lang"));
        }
        else
        {
            Scan(call.DataRoot);
            Scan(Path.Combine(call.Root, "templates"));
            Scan(Path.Combine(call.Root, "code", "Cards"));
            Scan(Path.Combine(call.Root, "code", "bin"));
            Scan(Path.Combine(call.Root, ".conflict"));
            Scan(Source(call, "excel"));
            Scan(Source(call, "lang"));
            var project = Under(call, call.Root, "code/GameEditor.Code.csproj");
            if (File.Exists(project)) files.Add(project);
        }
        return files;
    }

    private static async Task<JsonNode?> Export(EditorCall call, string command, CancellationToken ct)
    {
        var project = exporter;
        if (project == null || project.Arguments(call.Root, command) is not { } args)
            throw new EditorFault("NOT_AVAILABLE", $"No project exporter configured for {command}.");
        bool verify = command is "xls" or "bake" && call.Args["book"] != null;
        if (verify)
        {
            _ = call.Required("sheet");
            CheckedRevision(call, Under(call, Source(call, "excel"), call.Required("book")));
        }
        else if (command is "xls" or "bake" && (call.Args["sheet"] != null || call.Args["key"] != null))
            throw Invalid("Supply both book and sheet to verify an exported table.");
        var before = BakeFiles(call, command);
        ChangeJournal.CaptureMany(call, before);
        string log;
        string[] created = [];
        try
        {
            ct.ThrowIfCancellationRequested();
            log = await Run(call, project.Dll, args, ct);
        }
        finally
        {
            var after = BakeFiles(call, command);
            after.ExceptWith(before);
            created = after.ToArray();
            ChangeJournal.RecordCreated(call, created);
            // The child is stopped. Seal even a failed export so source and output
            // hashes can be guarded during recovery, including partial changes.
            ChangeJournal.Complete(call);
        }
        var result = new JsonObject { ["command"] = command, ["created"] = created.Length, ["logTail"] = log };
        if (command is "xls" or "bake")
        {
            var json = Files(Path.Combine(call.Root, "templates", "json"), "*.json").ToArray();
            if (json.Length == 0 && Files(Source(call, "excel"), "*.xlsx").Any()) throw Failed("Exporter produced no JSON tables.");
            result["jsonFiles"] = json.Length;
            if (verify) result["table"] = Table(call with { Tool = "table.verify", BaseRevision = null }, ct);
        }
        else
        {
            var files = command == "xls2lang" ? Files(Source(call, "lang"), "*.csv") :
                Files(Path.Combine(call.Root, "templates", "lang"), "*.properties");
            var artifacts = files.OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
            if (artifacts.Length == 0) throw Failed($"No language artifacts for {command}.");
            result["outputs"] = Wire.Node(artifacts.Take(20).Select(f => Path.GetRelativePath(call.Root, f)));
        }
        if (command == "bake")
        {
            string path = Under(call, call.DataRoot, EditorTemplates.META_SUFFIX.TrimStart('/', '\\'));
            using var templates = ZoneDataFactory.Factory.CreateEditorTemplates(call.DataRoot, false);
            var meta = templates.LoadMeta(File.ReadAllBytes(path));
            if (meta?.BattleDataCenter == null) throw Failed("Baked aggregate has no data center.");
            result["aggregateRevision"] = ChangeJournal.Revision(path);
            result["aggregateTables"] = meta.BattleDataCenter.Tables.Count;
        }
        return result;
    }

    private static async Task<JsonNode?> ConvertVoxel(EditorCall call, CancellationToken ct)
    {
        string command = call.Required("command");
        var (from, to) = command switch
        {
            "vox2voxw" => (".vox", ".voxw"), "vox2scvx" => (".vox", ".scvx"),
            "zip2scvx" => (".zip", ".scvx"), "scvx2sobj" => (".scvx", ".sobj"),
            "scvx2lod" => (".scvx", ".scvx"), _ => throw Invalid($"Unsupported conversion {command}.")
        };
        var dir = Path.Combine(call.Root, "vox");
        bool sliced = command == "zip2scvx" || (command == "vox2scvx" && call.Args["slice"] != null);
        string input = Under(call, dir, call.Required("input"));
        string target = call.Required("output");
        if (!File.Exists(input) || !input.EndsWith(from, StringComparison.OrdinalIgnoreCase)) throw Invalid($"Expected {from} input.");
        if (!sliced && !target.EndsWith(to, StringComparison.OrdinalIgnoreCase)) throw Invalid($"Expected {to} output.");
        var single = sliced ? null : Under(call, dir, target);
        if (string.Equals(input, single, StringComparison.OrdinalIgnoreCase)) throw Invalid("Input and output must differ.");
        if (sliced) _ = Under(call, dir, Path.Combine(target, ".path-check"));
        string? baseRevision = single == null ? null : CheckedRevision(call, single);
        var temp = Directory.CreateTempSubdirectory("deepeditor-vox-");
        try
        {
            var staging = sliced ? temp.FullName : Path.Combine(temp.FullName, "result" + to);
            var args = new List<string> { command, "-input=" + input, "-output=" + staging };
            foreach (string option in new[] { "grid", "slice", "lod" })
            {
                if (call.Args[option] is not JsonNode item) continue;
                int value = item.GetValue<int>();
                if (value <= 0 || (option == "grid" && command != "vox2scvx") ||
                    (option == "slice" && !sliced) || (option == "lod" && command != "scvx2lod"))
                    throw Invalid($"Invalid {option} for {command}.");
                args.Add($"-{option}={value}");
            }
            await Run(call, "bin/vox.dll", args, ct);
            var outputs = new JsonArray();
            var staged = Files(temp.FullName).ToArray();
            if (!staged.Any(f => f.EndsWith(to, StringComparison.OrdinalIgnoreCase)))
                throw Failed("Converter produced no voxel artifacts.");
            foreach (var file in staged)
            {
                ct.ThrowIfCancellationRequested();
                bool worldDefinition = command == "zip2scvx" && Path.GetFileName(file) == "world.xml";
                if ((!worldDefinition && !file.EndsWith(to, StringComparison.OrdinalIgnoreCase)) || new FileInfo(file).Length == 0)
                    throw Failed($"Unexpected voxel artifact {Path.GetFileName(file)}.");
                var destination = single ?? Under(call, dir, Path.Combine(target, Path.GetRelativePath(temp.FullName, file)));
                ChangeJournal.WriteAllBytes(call, destination, File.ReadAllBytes(file), baseRevision ?? ChangeJournal.Revision(destination));
                outputs.Add(new JsonObject { ["file"] = Path.GetRelativePath(dir, destination), ["revision"] = ChangeJournal.Revision(destination) });
            }
            return new JsonObject { ["command"] = command, ["outputs"] = outputs };
        }
        finally { temp.Delete(recursive: true); }
    }
}
