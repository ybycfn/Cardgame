using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace CardGame.EditorTools
{
    internal sealed class BalanceWorkbook : IDisposable
    {
        private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace DocumentRelations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRelations = "http://schemas.openxmlformats.org/package/2006/relationships";
        private readonly ZipArchive _archive;
        private readonly Dictionary<string, string> _sheets;
        private readonly string[] _strings;

        public BalanceWorkbook(string path)
        {
            _archive = ZipFile.OpenRead(path);
            try
            {
                var relations = Load("xl/_rels/workbook.xml.rels").Root.Elements(PackageRelations + "Relationship")
                    .Where(relation => (string)relation.Attribute("TargetMode") != "External")
                    .ToDictionary(relation => (string)relation.Attribute("Id"), relation => (string)relation.Attribute("Target"));
                _sheets = Load("xl/workbook.xml").Root.Element(Spreadsheet + "sheets").Elements(Spreadsheet + "sheet")
                    .Where(sheet => relations.ContainsKey((string)sheet.Attribute(DocumentRelations + "id")))
                    .ToDictionary(sheet => (string)sheet.Attribute("name"),
                        sheet => PartPath(relations[(string)sheet.Attribute(DocumentRelations + "id")]), StringComparer.Ordinal);
                string shared = Load("xl/_rels/workbook.xml.rels").Root.Elements(PackageRelations + "Relationship")
                    .Where(relation => ((string)relation.Attribute("Type"))?.EndsWith("/sharedStrings", StringComparison.Ordinal) == true)
                    .Select(relation => PartPath((string)relation.Attribute("Target"))).FirstOrDefault();
                _strings = shared == null ? Array.Empty<string>()
                    : Load(shared).Root.Elements(Spreadsheet + "si").Select(Text).ToArray();
            }
            catch
            {
                _archive.Dispose();
                throw;
            }
        }

        public IReadOnlyList<BalanceRow> Read(string sheetName, params string[] requiredHeaders)
        {
            if (!_sheets.TryGetValue(sheetName, out string part))
                throw new InvalidDataException($"缺少工作表「{sheetName}」。");
            var xmlRows = Load(part).Root.Element(Spreadsheet + "sheetData").Elements(Spreadsheet + "row").ToArray();
            var header = xmlRows.FirstOrDefault(row => (string)row.Attribute("r") == "1");
            if (header == null) throw new InvalidDataException($"「{sheetName}」第 1 行缺少表头。");

            var columns = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XElement cell in header.Elements(Spreadsheet + "c"))
            {
                string address = (string)cell.Attribute("r");
                string field = Value(cell, sheetName, address).Trim();
                if (field.Length == 0) continue;
                if (columns.ContainsKey(field)) throw new InvalidDataException($"「{sheetName}」{address} 的表头「{field}」重复。");
                columns.Add(field, Column(address));
            }
            foreach (string field in requiredHeaders)
                if (!columns.ContainsKey(field))
                    throw new InvalidDataException($"「{sheetName}」第 1 行缺少「{field}」列。");

            var fieldsByColumn = requiredHeaders.ToDictionary(field => columns[field], StringComparer.Ordinal);
            var result = new List<BalanceRow>();
            foreach (XElement row in xmlRows.Where(row => row != header))
            {
                int number = (int)row.Attribute("r");
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (XElement cell in row.Elements(Spreadsheet + "c"))
                {
                    string address = (string)cell.Attribute("r");
                    if (fieldsByColumn.TryGetValue(Column(address), out string field))
                        values.Add(field, Value(cell, sheetName, address).Trim());
                }
                if (values.Values.Any(value => value.Length > 0))
                    result.Add(new BalanceRow(sheetName, number, columns, values));
            }
            return result;
        }

        public bool HasSheet(string name) => _sheets.ContainsKey(name);

        private string Value(XElement cell, string sheet, string address)
        {
            string type = (string)cell.Attribute("t");
            if (type == "inlineStr") return Text(cell.Element(Spreadsheet + "is"));
            string value = (string)cell.Element(Spreadsheet + "v");
            if (type == "e" || (cell.Element(Spreadsheet + "f") != null && string.IsNullOrEmpty(value)))
                throw new InvalidDataException($"「{sheet}」{address} 没有可用的公式结果，请在 Excel 重新计算后保存。");
            if (type != "s") return value ?? string.Empty;
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                && index < _strings.Length) return _strings[index];
            throw new InvalidDataException($"「{sheet}」{address} 的文本无法读取。");
        }

        private static string Text(XElement element) => element == null ? string.Empty : string.Concat(
            element.Elements(Spreadsheet + "t").Concat(
                element.Elements(Spreadsheet + "r").Elements(Spreadsheet + "t")).Select(text => text.Value));

        private static string Column(string address) => new string(address.TakeWhile(char.IsLetter).ToArray());

        private static string PartPath(string target) => Uri.UnescapeDataString(
            new Uri(new Uri("https://workbook.invalid/xl/workbook.xml"), target).AbsolutePath.TrimStart('/'));

        private XDocument Load(string entry)
        {
            var part = _archive.GetEntry(entry) ?? throw new InvalidDataException("Excel 文件缺少 " + entry + "。");
            using (var data = part.Open()) return XDocument.Load(data, LoadOptions.PreserveWhitespace);
        }

        public void Dispose() => _archive.Dispose();
    }

    internal sealed class BalanceRow
    {
        private readonly string _sheet;
        private readonly int _number;
        private readonly IReadOnlyDictionary<string, string> _columns;
        private readonly IReadOnlyDictionary<string, string> _values;

        public BalanceRow(string sheet, int number, IReadOnlyDictionary<string, string> columns,
            IReadOnlyDictionary<string, string> values)
        {
            _sheet = sheet;
            _number = number;
            _columns = columns;
            _values = values;
        }

        public string Get(string field) => _values.TryGetValue(field, out string value) ? value : string.Empty;
        public string Required(string field) => Get(field) is string value && value.Length > 0
            ? value : throw Error(field, "请填写内容。");

        public int Int(string field, int min, int max = int.MaxValue)
        {
            if (decimal.TryParse(Get(field), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value)
                && value >= min && value <= max && decimal.Truncate(value) == value) return (int)value;
            string range = max == int.MaxValue ? $"大于或等于 {min}" : $"在 {min} 到 {max} 之间";
            throw Error(field, $"请填写{range}的整数。");
        }

        public bool Bool(string field)
        {
            switch (Get(field).ToLowerInvariant())
            {
                case "是": case "1": case "true": return true;
                case "否": case "0": case "false": return false;
                default: throw Error(field, "请填写「是」或「否」。");
            }
        }

        public string[] List(string field) => Get(field).Split(new[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(value => value.Trim()).Where(value => value.Length > 0).ToArray();

        public InvalidDataException Error(string field, string message) =>
            new InvalidDataException($"「{_sheet}」{_columns[field]}{_number}「{field}」 {message}");
    }
}
