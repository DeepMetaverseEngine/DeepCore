#nullable enable
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DeepCore.Reflection;
using DeepEditor.Contracts;
using NPOI.SS.UserModel;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class DataTools
{
    private static async Task<JsonNode?> ImportLanguage(EditorCall call, CancellationToken ct)
    {
        if (call.Args["changes"] == null && call.Args["publish"]?.GetValue<bool>() == false)
            throw Invalid("Supply changes or enable publishing.");
        var result = new JsonObject();
        if (call.Args["changes"] != null) result["source"] = Table(call, ct);
        else CheckedRevision(call, Under(call, Source(call, "lang"), "lang.xlsx"));
        if (call.Args["publish"]?.GetValue<bool>() != false)
        {
            result["published"] = await Export(call, "lang2prop", ct);
            if (call.Args["sheet"] != null)
                result["verification"] = Table(call with { Tool = "language.verify", BaseRevision = null }, ct);
        }
        return result;
    }

    private static readonly Regex Placeholder = new(@"\{[0-9]+(?:[^{}]*)\}|%(?:\d+\$)?[sdf]",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static string[] Parameters(string text) => Placeholder.Matches(text).Select(m => m.Value).Order().ToArray();

    private static JsonNode? VerifyLanguage(EditorCall call, Column[] columns, Dictionary<string, IRow> index,
        string? key, string revision, CancellationToken ct)
    {
        string? locale = call.Args["locale"]?.GetValue<string>();
        var languages = columns.Where(c => !c.Key).ToArray();
        if (languages.Length == 0 || (locale != null && !languages.Any(c => c.Name == locale)))
            throw Invalid($"Unknown or missing locale {locale}.");
        var issues = new List<object>();
        int checkedCells = 0, missing = 0, outdated = 0, placeholders = 0;
        foreach (var column in languages)
        {
            if (locale != null && locale != column.Name) continue;
            var path = Under(call, Path.Combine(call.Root, "templates", "lang"), Path.Combine(column.Name, "lang.properties"));
            if (!File.Exists(path)) throw Failed($"Missing published locale {column.Name}.");
            var published = new Dictionary<string, string>(StringComparer.Ordinal);
            string? current = null;
            foreach (string line in File.ReadLines(path))
            {
                var separator = line.IndexOf(" = ", StringComparison.Ordinal);
                if (separator == 0) current = null;
                else if (separator > 0)
                {
                    current = line[..separator];
                    published[current] = line[(separator + 3)..];
                }
                else if (current != null) published[current] += "\n" + line;
            }
            foreach (var (id, row) in index)
            {
                ct.ThrowIfCancellationRequested();
                if (key != null && id != key) continue;
                string expected = CellText(row.GetCell(column.Index)).ReplaceLineEndings("\n");
                string source = CellText(row.GetCell(languages[0].Index));
                checkedCells++;
                if (expected.Length == 0) { missing++; Report(id, "empty"); }
                else if (!published.TryGetValue(id, out var actual) || actual != expected)
                { outdated++; Report(id, "not_published"); }
                if (expected.Length != 0 && !Parameters(expected).SequenceEqual(Parameters(source)))
                { placeholders++; Report(id, "placeholders"); }
            }
            void Report(string id, string reason)
            {
                if (issues.Count < 100) issues.Add(new { key = id, locale = column.Name, reason });
            }
        }
        return Wire.Node(new { revision, valid = missing + outdated + placeholders == 0, checkedCells, missing, outdated, placeholders, issues });
    }

    private static JsonNode? TemplateLanguage(EditorCall call)
    {
        string kind = call.Required("kind");
        int id = call.Id();
        string path = TemplateTools.PathOf(call, kind, id);
        var revision = CheckedRevision(call, path);
        var data = TemplateTools.Load(call, kind, id);
        if (call.Tool is "language.read" or "language.export")
        {
            var fields = FieldsWith<LocalizationTextAttribute>(data).Select(f => new { path = f.Path, value = f.Value });
            return Wire.Node(new { kind, id, revision, fields });
        }
        if (call.Args["changes"] is not JsonArray { Count: > 0 } changes) throw Invalid("Expected [{path, value}].");
        foreach (var item in changes)
        {
            if (item is not JsonObject change || change["path"]?.GetValue<string>() is not { } field ||
                change["value"]?.GetValue<string>() is not { } value || change["op"]?.ToString() is not (null or "set"))
                throw Invalid("Expected string path and value.");
            _ = AttributeAt<LocalizationTextAttribute>(data, field);
            var previous = FieldsWith<LocalizationTextAttribute>(data).Single(f => f.Path == field).Value ?? "";
            if (call.Tool == "language.verify")
            {
                if (previous != value) throw Failed($"Translation mismatch at {field}.");
            }
            else if (!Parameters(previous).SequenceEqual(Parameters(value)))
                throw Failed($"Placeholder mismatch at {field}.");
        }
        if (call.Tool == "language.verify") return Wire.Node(new { kind, id, revision, verified = changes.Count });
        TemplateTools.Apply(data, changes);
        return TemplateTools.Save(call, data);
    }
}
