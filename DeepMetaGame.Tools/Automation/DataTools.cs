#nullable enable
using System.Text.Json.Nodes;
using DeepEditor.Contracts;

namespace DeepMetaGame.Tools.Automation;

/// <summary>Worker entry points shared by all games. Only the project can register an exporter.</summary>
public sealed partial class DataTools : IEditorToolProvider
{
    private sealed record Exporter(string Dll, Func<string, string, string[]?> Arguments);
    private static Exporter? exporter;

    public static void Configure(string relativeToolDll, Func<string, string, string[]?> commandArgs)
    {
        ArgumentNullException.ThrowIfNull(commandArgs);
        if (Path.IsPathRooted(relativeToolDll) || !relativeToolDll.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("An editor-relative .dll path is required.", nameof(relativeToolDll));
        exporter = new(relativeToolDll, commandArgs);
    }

    public IEnumerable<ToolSpec> Tools { get; } = new[]
    {
        ToolSpec.Define("table.schema", "List Excel workbooks, sheets or fields. Book is relative to Templates/excel.", "book sheet"),
        ToolSpec.Define("table.query", "Read source rows by primary key or substring, with 0-based paging.", "book! sheet! key:any text offset:integer limit:integer"),
        ToolSpec.Define("table.patch", "Edit source workbook. changes = [{op: update|insert|delete, key, values:{field:value}}]. Use table.export or editor.save_and_bake afterwards.", "book! sheet! changes!:array", true),
        ToolSpec.Define("table.export", "Run the project's table exporter, including any project-specific scene sync. Optionally verify one sheet.", "book sheet key:any", true),
        ToolSpec.Define("table.verify", "Compare Excel keys and values with generated JSON. Set binary to compare every typed row, aggregate to also check the baked data center.", "book! sheet! key:any binary:boolean aggregate:boolean"),
        ToolSpec.Define("editor.save_and_bake", "Run project save, table export and aggregate bake. Optionally verify a table and key.", "book sheet key:any", true),
        ToolSpec.Define("config.read", "Read editor config, config_ext, config_global, terrain_definition or unit_action_definition.", "name! depth:integer"),
        ToolSpec.Define("config.patch", "Apply typed changes [{op,path,value}] to an editor configuration.", "name! changes!:array", true),
        ToolSpec.Define("language.read", "Read source language sheets and keys, or a template's marked texts by kind and id.", "sheet key:any text offset:integer limit:integer kind id:integer"),
        ToolSpec.Define("language.export", "Extract language CSV via the project tool or export marked template texts by kind and id.", "kind id:integer", true),
        ToolSpec.Define("language.import", "Apply [{op,key,values:{locale:text}}] to a language sheet and publish properties, or [{path,value}] to template kind and id.", "sheet changes:array publish:boolean kind id:integer", true),
        ToolSpec.Define("language.verify", "Check language keys, placeholders and published properties, or verify template texts against expected changes.", "sheet key:any locale kind id:integer changes:array"),
        ToolSpec.Define("resource.search", "Find files in res, resource properties and workbook asset IDs.", "text offset:integer limit:integer"),
        ToolSpec.Define("resource.bind", "Bind an existing resource to a template's ResourceID field (e.g. Body.ResID).", "kind! id!:integer path! resId!", true),
        ToolSpec.Define("resource.properties", "Read or patch [{op,path,value}] resource properties by resource ID.", "resId! changes:array", true),
        ToolSpec.Define("resource.audit", "Audit template ResourceID references against project assets.", "kind id:integer offset:integer limit:integer"),
        ToolSpec.Define("voxel.convert", "Convert vox2voxw, vox2scvx, zip2scvx, scvx2sobj or scvx2lod. Paths are relative to vox.", "command! input! output! grid:integer slice:integer lod:integer", true)
    };

    public async Task<JsonNode?> ExecuteAsync(EditorCall call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return call.Tool switch
        {
            "table.schema" or "table.query" or "table.patch" or "table.verify" => Table(call, ct),
            "table.export" => await Export(call, "xls", ct),
            "editor.save_and_bake" => await Export(call, "bake", ct),
            "config.read" or "config.patch" => Configuration(call),
            "language.read" or "language.export" or "language.import" or "language.verify"
                when call.Args["kind"] != null || call.Args["id"] != null => TemplateLanguage(call),
            "language.read" => Table(call, ct),
            "language.export" => await Export(call, "xls2lang", ct),
            "language.import" => await ImportLanguage(call, ct),
            "language.verify" => Table(call, ct),
            "resource.search" or "resource.bind" or "resource.audit" => Resources(call, ct),
            "resource.properties" => Properties(call),
            "voxel.convert" => await ConvertVoxel(call, ct),
            _ => throw new EditorFault("UNKNOWN_TOOL", call.Tool)
        };
    }

    private static EditorFault Invalid(string message) => new("INVALID_ARGUMENT", message);
    private static EditorFault Failed(string message) => new("VALIDATION_FAILED", message);
    private static int Offset(EditorCall call) => Math.Max(0, call.Args["offset"]?.GetValue<int>() ?? 0);
    private static int Limit(EditorCall call) => Math.Clamp(call.Args["limit"]?.GetValue<int>() ?? 50, 1, 500);
    private static string Source(EditorCall call, string area) =>
        Path.GetFullPath(Path.Combine(call.Root, "..", "Templates", area));

    private static string Under(EditorCall call, string directory, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains(':') ||
            name.Split('/', '\\').Any(s => s.Length == 0 || s.EndsWith('.') || s.EndsWith(' ')))
            throw Invalid($"Expected a relative file path under {directory}");
        return ChangeJournal.RequirePath(call.Root, Path.Combine(directory, name));
    }

    private static string CheckedRevision(EditorCall call, string path)
    {
        string revision = ChangeJournal.Revision(path);
        if (call.BaseRevision != null && call.BaseRevision != revision)
            throw new EditorFault("REVISION_CONFLICT", $"Re-read {path} before editing.");
        return revision;
    }

    private static IEnumerable<string> Files(string dir, string filter = "*")
    {
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateFiles(dir, filter, new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        }).Where(f => !Path.GetFileName(f).StartsWith("~$", StringComparison.Ordinal));
    }
}
