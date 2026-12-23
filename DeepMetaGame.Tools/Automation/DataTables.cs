#nullable enable
using System.Globalization;
using System.Text.Json.Nodes;
using DeepEditor.Contracts;
using DeepMetaGame.Data;
using DeepTools.LanguageXLS;
using DeepTools.LanguageXLS.XLS;
using NPOI.SS.UserModel;

namespace DeepMetaGame.Tools.Automation;

public sealed partial class DataTools
{
    private sealed record Column(int Index, string Name, string Type, bool Key, string? Comment);
    private static string CellText(ICell? cell) => cell?.CellType switch
    {
        CellType.Numeric => cell.NumericCellValue.ToString("G", CultureInfo.InvariantCulture),
        CellType.String => cell.StringCellValue,
        CellType.Boolean => cell.BooleanCellValue ? "true" : "false",
        CellType.Blank or null => "",
        _ => cell.ToString() ?? ""
    };

    private static Column[] Columns(ISheet sheet, bool language)
    {
        var header = sheet.GetRow(language ? 0 : 1) ?? throw Failed($"Missing header in {sheet.SheetName}");
        var columns = header.Cells.Select(c =>
        {
            string? comment = c.CellComment?.String?.String;
            return new Column(c.ColumnIndex, CellText(c),
                language ? "STRING" : CellText(sheet.GetRow(2)?.GetCell(c.ColumnIndex)).ToUpperInvariant(),
                language ? c.ColumnIndex == 0 : comment?.Contains("_key_", StringComparison.OrdinalIgnoreCase) == true,
                comment);
        }).Where(c => c.Name.Length > 0 && c.Type.Length > 0).ToArray();
        if (columns.Length == 0 || columns.Select(c => c.Name).Distinct().Count() != columns.Length)
            throw Failed($"Missing or duplicate columns in {sheet.SheetName}.");
        return columns;
    }

    private static Dictionary<string, IRow> Index(ISheet sheet, Column key, bool language, CancellationToken ct)
    {
        var rows = new Dictionary<string, IRow>(StringComparer.Ordinal);
        for (var i = language ? 1 : 3; i <= sheet.LastRowNum; i++)
        {
            ct.ThrowIfCancellationRequested();
            var row = sheet.GetRow(i);
            string value = CellText(row?.GetCell(key.Index));
            // The project exporter ignores blank primary keys, including spacer rows.
            if (row == null || value.Length == 0) continue;
            if (!rows.TryAdd(value, row))
                throw Failed($"Duplicate {key.Name}={value} in {sheet.SheetName}, rows {rows[value].RowNum + 1} and {i + 1}.");
        }
        return rows;
    }

    private static JsonNode? Table(EditorCall call, CancellationToken ct)
    {
        bool language = call.Tool.StartsWith("language.", StringComparison.Ordinal);
        string folder = Source(call, language ? "lang" : "excel");
        if (call.Tool == "table.schema" && call.Args["book"] == null)
            return Wire.Node(new { books = Files(folder, "*.xls*").Where(IsWorkbook).Select(f => Path.GetRelativePath(folder, f)).Order().ToArray() });

        string book = language ? "lang.xlsx" : call.Required("book");
        if (!IsWorkbook(book)) throw Invalid("Expected .xls or .xlsx.");
        string path = Under(call, folder, book);
        string revision = CheckedRevision(call, path);
        if (!File.Exists(path)) throw new EditorFault("NOT_FOUND", $"Missing source workbook: {book}");
        using var input = new MemoryStream(File.ReadAllBytes(path));
        using var workbook = WorkbookFactory.Create(input);
        if (call.Args["sheet"] == null && call.Tool is "table.schema" or "language.read")
            return Wire.Node(new { book, revision, sheets = Enumerable.Range(0, workbook.NumberOfSheets).Select(workbook.GetSheetName).ToArray() });
        if (call.Tool == "language.verify" && call.Args["sheet"] == null)
        {
            if (call.Args["key"] != null) throw Invalid("Supply sheet with key.");
            var bySheet = new JsonObject();
            for (int i = 0; i < workbook.NumberOfSheets; i++)
            {
                var tab = workbook.GetSheetAt(i);
                var fields = Columns(tab, true);
                var rows = Index(tab, fields.Single(c => c.Key), true, ct);
                bySheet[tab.SheetName] = VerifyLanguage(call, fields, rows, null, revision, ct);
            }
            return bySheet;
        }

        string name = call.Required("sheet");
        var sheet = workbook.GetSheet(name) ?? throw new EditorFault("NOT_FOUND", $"Missing {book}/{name}");
        var columns = Columns(sheet, language);
        if (call.Tool == "table.schema")
            return Wire.Node(new { book, sheet = name, revision, columns, firstDataRow = 4 });
        if (columns.Count(c => c.Key) != 1)
            throw Failed($"Expected one _key_ field in {name}. Use table.schema to inspect comments.");
        var primary = columns.Single(c => c.Key);
        var index = Index(sheet, primary, language, ct);
        string? key = call.Args["key"]?.ToString();
        if (key != null && !index.ContainsKey(key)) throw new EditorFault("NOT_FOUND", $"{primary.Name}={key}");
        if (call.Tool == "language.verify") return VerifyLanguage(call, columns, index, key, revision, ct);
        if (call.Tool == "table.verify") return VerifyTable(call, path, sheet.SheetName, index, key, revision, ct);
        if (call.Tool is "table.patch" or "language.import")
        {
            if (call.Args["changes"] is not JsonArray { Count: > 0 } changes) throw Invalid("Expected nonempty changes.");
            PatchSheet(changes, sheet, columns, primary, index, ct);
            using var output = new MemoryStream();
            workbook.Write(output, leaveOpen: true);
            byte[] bytes = output.ToArray();
            // Reopen the actual serialization, including comments, before replacing a source workbook.
            using var check = WorkbookFactory.Create(new MemoryStream(bytes));
            var saved = check.GetSheet(name);
            var savedIndex = Index(saved, primary, language, ct);
            if (!columns.SequenceEqual(Columns(saved, language)) || index.Count != savedIndex.Count ||
                index.Any(pair => !savedIndex.TryGetValue(pair.Key, out var row) || columns.Any(c =>
                    CellText(pair.Value.GetCell(c.Index)) != CellText(row.GetCell(c.Index)))))
                throw Failed($"Workbook round trip failed: {book}/{name}");
            ChangeJournal.WriteAllBytes(call, path, bytes, revision);
            return Wire.Node(new { book, sheet = name, revision = ChangeJournal.Revision(path), changes = changes.Count, rows = index.Count });
        }

        string? text = call.Args["text"]?.GetValue<string>();
        var matches = index.Where(p => (key == null || key == p.Key) && (string.IsNullOrEmpty(text) ||
            columns.Any(c => CellText(p.Value.GetCell(c.Index)).Contains(text, StringComparison.OrdinalIgnoreCase)))).ToArray();
        var results = matches.Skip(Offset(call)).Take(Limit(call)).Select(p => new
        {
            key = p.Key, row = p.Value.RowNum + 1,
            values = columns.ToDictionary(c => c.Name, c => CellText(p.Value.GetCell(c.Index)))
        });
        return Wire.Node(new { book, sheet = name, revision, primaryKey = primary.Name, total = matches.Length, rows = results });
    }

    private static bool IsWorkbook(string path) => Path.GetExtension(path).ToLowerInvariant() is ".xls" or ".xlsx";

    private static void PatchSheet(JsonArray changes, ISheet sheet, Column[] columns, Column primary,
        Dictionary<string, IRow> index, CancellationToken ct)
    {
        foreach (var item in changes)
        {
            ct.ThrowIfCancellationRequested();
            if (item is not JsonObject edit || edit["key"] is not JsonValue value || string.IsNullOrWhiteSpace(value.ToString()))
                throw Invalid("Each change needs a nonempty key.");
            string key = value.ToString();
            string op = edit["op"]?.GetValue<string>() ?? "update";
            bool exists = index.TryGetValue(key, out var row);
            if (op == "insert")
            {
                if (exists) throw Invalid($"Key {key} exists.");
                row = sheet.CreateRow(sheet.LastRowNum + 1);
                Put(row, primary, value);
                if (CellText(row.GetCell(primary.Index)) != key) throw Invalid($"Invalid or lossy key {key}.");
                index.Add(key, row);
            }
            else if (row == null) throw new EditorFault("NOT_FOUND", $"Missing key {key}.");
            else if (op == "delete")
            {
                sheet.RemoveRow(row);
                index.Remove(key);
                continue;
            }
            else if (op != "update") throw Invalid($"Unsupported operation {op}.");
            if (edit["values"] is not JsonObject { Count: > 0 } fields) throw Invalid($"Expected values for {key}.");
            foreach (var field in fields)
            {
                var column = columns.SingleOrDefault(c => c.Name == field.Key) ?? throw Invalid($"Unknown field {field.Key}.");
                if (column.Key) throw Invalid("Changing primary keys in place is not supported.");
                Put(row, column, field.Value);
            }
        }
    }

    private static void Put(IRow row, Column column, JsonNode? value)
    {
        var cell = row.GetCell(column.Index) ?? row.CreateCell(column.Index);
        if (cell.CellType == CellType.Formula) throw Invalid($"Refusing to overwrite formula in {column.Name}.");
        if (value == null) { cell.SetBlank(); return; }
        double Number(string text)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ||
                !double.IsFinite(n) || (column.Type.StartsWith("INT", StringComparison.Ordinal) && n != Math.Truncate(n)))
                throw Invalid($"Invalid {column.Type} in {column.Name}: {text}");
            return n;
        }
        string text = value.ToString();
        switch (column.Type)
        {
            case "NUMBER": case "INT":
                cell.SetCellValue(Number(text));
                break;
            case "NUMBER_ARRAY": case "INT_ARRAY": case "STRING_ARRAY":
                if (value is JsonArray array)
                {
                    if (array.Any(v => v is not JsonValue || v.ToString().Contains(','))) throw Invalid($"Invalid array in {column.Name}.");
                    text = string.Join(",", array.Select(v => v!.ToString()));
                }
                if (column.Type != "STRING_ARRAY" && text.Length > 0)
                    foreach (var part in text.Split(',')) Number(part);
                cell.SetCellValue(text);
                break;
            case "JSON":
                if (text.Length != 0) JsonNode.Parse(text);
                cell.SetCellValue(value is JsonValue ? text : value.ToJsonString());
                break;
            default:
                if (value is not JsonValue) throw Invalid($"Expected scalar in {column.Name}.");
                cell.SetCellValue(text);
                break;
        }
    }

    // Use the exporter's own combine, array, key and localization rules without generating files.
    private sealed class VerificationLoader(string directory, string path) : XLSLoader(new DirectoryInfo(directory), new FileInfo(path))
    {
        public XLSDataRow[] Rows(string sheet)
        {
            var template = template_gen.LoadTemplate("xls-json-code.xml");
            var config = DeepCore.Xml.XmlUtil.XmlToObject<XConfig>(template.DocumentElement!["XCONFIG"]);
            var table = new XLSTable(this, xls_file, Workbook, config);
            table.Combine();
            return table.GetSheet(sheet)?.DataRows ?? throw Failed($"Cannot load {sheet} using project exporter.");
        }
    }

    private static JsonNode? VerifyTable(EditorCall call, string source, string sheet, Dictionary<string, IRow> index,
        string? key, string revision, CancellationToken ct)
    {
        string relative = Path.Combine(Path.GetRelativePath(Source(call, "excel"), source), sheet + ".json");
        var path = Under(call, Path.Combine(call.Root, "templates", "json"), relative);
        if (!File.Exists(path)) throw Failed($"Missing export {relative}.");
        var data = JsonNode.Parse(File.ReadAllText(path))?["Data"] as JsonObject ?? throw Failed($"No Data object in {relative}.");
        if (key == null && data.Count != index.Count) throw Failed($"Expected {index.Count} keys in {relative}, found {data.Count}.");
        using var loader = new VerificationLoader(Source(call, "excel"), source);
        int count = 0;
        foreach (var row in loader.Rows(sheet))
        {
            ct.ThrowIfCancellationRequested();
            string id = row.PrimaryCell.Value;
            if (key != null && id != key) continue;
            if (!index.ContainsKey(id) || data[id] is not JsonObject fields) throw Failed($"Missing or mismatched key {id} in {relative}.");
            foreach (var cell in row.Cells)
            {
                var name = cell.LuaFormatHeadName();
                var expected = JsonNode.Parse(cell.LuaFormatDataCellText(null));
                if (!fields.ContainsKey(name) || !JsonNode.DeepEquals(expected, fields[name]))
                    throw Failed($"Source/export mismatch in {relative}, key {id}, field {name}.");
            }
            count++;
        }
        if (count != (key == null ? index.Count : 1)) throw Failed($"Exporter skipped source rows in {relative}.");
        string binary = path + ".bin";
        if (!File.Exists(binary)) binary = Under(call, Path.Combine(call.Root, "templates", "bin"), relative + ".bin");
        bool compiled = File.Exists(binary) && new FileInfo(binary).Length > 0;
        int? binaryRows = null;
        bool aggregate = call.Args["aggregate"]?.GetValue<bool>() == true;
        if (call.Args["binary"]?.GetValue<bool>() == true || aggregate)
        {
            if (!compiled) throw Failed($"Missing binary for {relative}.");
            binaryRows = VerifyBinary(call, sheet, binary, index.Count, aggregate, ct);
        }
        if (revision != ChangeJournal.Revision(source)) throw new EditorFault("REVISION_CONFLICT", "Workbook changed while verifying.");
        return Wire.Node(new { verified = count, revision, exportRevision = ChangeJournal.Revision(path), binaryPresent = compiled,
            binaryRows, aggregateRows = aggregate ? binaryRows : null, binaryRevision = compiled ? ChangeJournal.Revision(binary) : null });
    }

    // Use the registered row type and the very same binary codec used by
    // SaveToBin. An old binary with a valid file size must not pass verification.
    private static int VerifyBinary(EditorCall call, string sheet, string binary, int count, bool aggregate, CancellationToken ct)
    {
        using var templates = ZoneDataFactory.Factory.CreateEditorTemplates(call.DataRoot, false);
        var center = templates.DataCenter;
        string book = call.Required("book").Replace('\\', '/');
        var table = center.Tables.FirstOrDefault(t => t.FileInfo.XlsFiles.Any(f =>
            string.Equals(f.FileName.Replace('\\', '/'), book, StringComparison.OrdinalIgnoreCase)
            && (f.Sheets == null || f.Sheets.Length == 0 || f.Sheets.Contains(sheet))))
            ?? throw Failed($"No registered row type for {book}/{sheet}.");
        var data = new Dictionary<string, string>(StringComparer.Ordinal);
        center.DataLoader.LoadTemplates(center, center.ToFullPath(book), [sheet], table.DataType, table.KeyFieldName,
            table.KeyType, table.NewData, (_, _, id, row) =>
            {
                string key = table.KeyField == null ? data.Count.ToString(CultureInfo.InvariantCulture) : id.ToString()!;
                data.Add(key, DeepCore.Xml.XmlUtil.ObjectToXmlString(row));
            });
        if (data.Count != count) throw Failed($"Typed table {book}/{sheet} loaded {data.Count} of {count} keys.");
        if (aggregate)
        {
            var path = Under(call, call.DataRoot, Data.ZoneEditor.EditorTemplates.META_SUFFIX.TrimStart('/', '\\'));
            var meta = templates.LoadMeta(File.ReadAllBytes(path));
            if (!meta.BattleDataCenter.Tables.TryGetValue(table.Name, out var stored) ||
                !stored.Files.TryGetValue(book, out var file) || !file.Sheets.TryGetValue(sheet, out var tab) ||
                tab.Datas.Count != count)
                throw Failed($"Missing or incomplete aggregate data for {book}/{sheet}.");
            int i = 0;
            foreach (var entry in tab.Datas)
            {
                ct.ThrowIfCancellationRequested();
                string key = table.GetKey(entry.Value)?.ToString() ?? (i++).ToString(CultureInfo.InvariantCulture);
                if (!data.TryGetValue(key, out var expected) || expected != DeepCore.Xml.XmlUtil.ObjectToXmlString(entry.Value))
                    throw Failed($"Aggregate row mismatch for {book}/{sheet}, key {key}.");
            }
        }
        var loader = new DeepCore.BinaryTemplateLoader(center.Codec, center.DataLoader, false);
        loader.LoadFromBin(table.DataType, binary, data, table.NewData, (rows, i, row) =>
        {
            ct.ThrowIfCancellationRequested();
            string key = table.GetKey(row)?.ToString() ?? i.ToString(CultureInfo.InvariantCulture);
            if (!rows.Remove(key, out string? expected) || expected != DeepCore.Xml.XmlUtil.ObjectToXmlString(row))
                throw Failed($"Binary row mismatch for {book}/{sheet}, key {key}.");
        });
        if (data.Count > 0) throw Failed($"Missing {data.Count} binary rows for {book}/{sheet}.");
        return count;
    }
}
