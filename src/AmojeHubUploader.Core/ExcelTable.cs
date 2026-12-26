using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;

namespace AmojeHubUploader.Core;

/// <summary>
/// 엑셀 시트 하나를 "헤더 이름 → 값" 표로 읽은 결과.
/// 식자재 매입 업로드처럼 컬럼 구성을 사용자가 바꿀 수 있는 기능에서 임의의 컬럼을 이름으로 찾기 위해 사용한다.
/// </summary>
public sealed class ExcelTable
{
    public string FilePath { get; init; } = "";
    public string SheetName { get; init; } = "";
    public List<string> Columns { get; init; } = new();
    public List<Dictionary<string, string>> Rows { get; init; } = new();

    public static string NormalizeHeader(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        string s = name.Normalize(NormalizationForm.FormKC);
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s)
            if (!char.IsWhiteSpace(ch) && ch != '\uFEFF') sb.Append(ch);
        return sb.ToString();
    }

    /// <summary>헤더 이름을 공백/대소문자 차이를 무시하고 실제 컬럼명으로 찾는다. 없으면 null.</summary>
    public string? FindColumn(string? name)
    {
        string key = NormalizeHeader(name);
        if (key.Length == 0) return null;
        foreach (var c in Columns)
            if (string.Equals(NormalizeHeader(c), key, StringComparison.OrdinalIgnoreCase)) return c;
        return null;
    }

    /// <summary>행에서 컬럼 값을 꺼낸다. 컬럼이 없으면 빈 문자열.</summary>
    public string Get(IReadOnlyDictionary<string, string> row, string? column)
    {
        string? actual = FindColumn(column);
        if (actual == null) return "";
        return row.TryGetValue(actual, out var v) ? v ?? "" : "";
    }
}

/// <summary>
/// .xlsx(ZIP+XML 직접 파싱)와 .xls(NPOI)를 모두 읽는 범용 표 로더.
/// - 엑셀에서 파일을 열어 둔 상태에서도 읽을 수 있도록 FileShare.ReadWrite 로 연다.
/// - 지정한 필수 헤더가 모두 있는 첫 시트/행을 헤더 행으로 자동 인식한다.
/// - 날짜 서식이 적용된 숫자 셀은 yyyy-MM-dd 문자열로 변환한다.
/// </summary>
public static class ExcelTableReader
{
    private sealed class RawSheet
    {
        public string Name = "";
        public SortedDictionary<int, SortedDictionary<int, string>> Rows = new();
    }

    public static ExcelTable Read(string path, IReadOnlyList<string> requiredHeaders, string tableLabel)
    {
        if (!File.Exists(path)) throw new FileNotFoundException($"{tableLabel} 파일을 찾을 수 없습니다.", path);
        var sheets = LoadSheets(path);
        string[] requiredNorm = requiredHeaders.Select(ExcelTable.NormalizeHeader).ToArray();

        foreach (var sh in sheets)
        {
            // 헤더 후보 행: 앞쪽 25행 안에서 필수 헤더를 모두 가진 행
            var candidateRowIndexes = sh.Rows.Keys.Take(25).ToList();
            foreach (int r in candidateRowIndexes)
            {
                var cells = sh.Rows[r];
                var headerByNorm = new Dictionary<string, (string Name, int Col)>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in cells.OrderBy(k => k.Key))
                {
                    string name = CleanHeader(kv.Value);
                    string norm = ExcelTable.NormalizeHeader(name);
                    if (norm.Length == 0 || headerByNorm.ContainsKey(norm)) continue;
                    headerByNorm[norm] = (name, kv.Key);
                }
                if (!requiredNorm.All(n => headerByNorm.ContainsKey(n))) continue;

                var columns = new List<string>();
                var cols = new List<(string Name, int Col)>();
                foreach (var kv in cells.OrderBy(k => k.Key))
                {
                    string name = CleanHeader(kv.Value);
                    if (name.Length == 0) continue;
                    if (cols.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
                    cols.Add((name, kv.Key));
                    columns.Add(name);
                }

                var table = new ExcelTable { FilePath = Path.GetFullPath(path), SheetName = sh.Name, Columns = columns };
                foreach (var (rowIndex, rowCells) in sh.Rows)
                {
                    if (rowIndex <= r) continue;
                    var dict = new Dictionary<string, string>(StringComparer.Ordinal);
                    bool any = false;
                    foreach (var (name, col) in cols)
                    {
                        string v = rowCells.TryGetValue(col, out var raw) ? raw : "";
                        dict[name] = v;
                        if (v.Trim().Length > 0) any = true;
                    }
                    if (any) table.Rows.Add(dict);
                }
                return table;
            }
        }

        throw new InvalidDataException(
            $"{tableLabel}에서 필요한 헤더({string.Join(", ", requiredHeaders)})를 찾지 못했습니다. 파일 형식을 확인해 주세요.");
    }

    private static string CleanHeader(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s.Trim())
            sb.Append(ch == '\r' || ch == '\n' || ch == '\t' ? ' ' : ch);
        string result = sb.ToString().Trim();
        while (result.Contains("  ")) result = result.Replace("  ", " ");
        return result.Trim('\uFEFF');
    }

    private static List<RawSheet> LoadSheets(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Span<byte> head = stackalloc byte[8];
        int n = fs.Read(head);
        fs.Position = 0;
        bool isXls = n >= 4 && head[0] == 0xD0 && head[1] == 0xCF && head[2] == 0x11 && head[3] == 0xE0;
        return isXls ? LoadXls(fs) : LoadXlsx(fs);
    }

    private static string FormatNumber(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d)) return "";
        return d.ToString("0.###############", CultureInfo.InvariantCulture);
    }

    // ============================================================ .xls (NPOI)
    private static List<RawSheet> LoadXls(Stream stream)
    {
        var wb = new HSSFWorkbook(stream);
        var list = new List<RawSheet>();
        for (int s = 0; s < wb.NumberOfSheets; s++)
        {
            var sh = wb.GetSheetAt(s);
            var raw = new RawSheet { Name = sh.SheetName };
            for (int r = 0; r <= sh.LastRowNum; r++)
            {
                var row = sh.GetRow(r);
                if (row == null) continue;
                var cells = new SortedDictionary<int, string>();
                for (int c = 0; c < row.LastCellNum; c++)
                {
                    var cell = row.GetCell(c);
                    if (cell == null) continue;
                    var type = cell.CellType == CellType.Formula ? cell.CachedFormulaResultType : cell.CellType;
                    string text;
                    switch (type)
                    {
                        case CellType.String:
                            text = cell.StringCellValue ?? "";
                            break;
                        case CellType.Numeric:
                            if (DateUtil.IsCellDateFormatted(cell) && cell.NumericCellValue >= 1 && cell.NumericCellValue <= 2958465)
                            {
                                var dt = cell.DateCellValue ?? DateTime.FromOADate(cell.NumericCellValue);
                                text = dt.TimeOfDay.TotalSeconds > 0 ? dt.ToString("yyyy-MM-dd HH:mm") : dt.ToString("yyyy-MM-dd");
                            }
                            else text = FormatNumber(cell.NumericCellValue);
                            break;
                        case CellType.Boolean:
                            text = cell.BooleanCellValue ? "TRUE" : "FALSE";
                            break;
                        default:
                            text = "";
                            break;
                    }
                    if (text.Length > 0) cells[c] = text;
                }
                if (cells.Count > 0) raw.Rows[r] = cells;
            }
            list.Add(raw);
        }
        return list;
    }

    // ============================================================ .xlsx (ZIP + XML)
    private static List<RawSheet> LoadXlsx(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries) entries[e.FullName.Replace('\\', '/')] = e;
        ZipArchiveEntry? Find(string name) => entries.TryGetValue(name, out var e) ? e : null;
        XDocument LoadXml(ZipArchiveEntry entry)
        {
            using var s = entry.Open();
            return XDocument.Load(s);
        }

        var wbEntry = Find("xl/workbook.xml") ?? throw new InvalidDataException("xlsx 파일에 xl/workbook.xml 이 없습니다.");
        var wbDoc = LoadXml(wbEntry);
        var rels = new Dictionary<string, string>(StringComparer.Ordinal);
        var relEntry = Find("xl/_rels/workbook.xml.rels");
        if (relEntry != null)
        {
            foreach (var rel in LoadXml(relEntry).Descendants().Where(e => e.Name.LocalName == "Relationship"))
            {
                string? id = (string?)rel.Attribute("Id");
                string? target = (string?)rel.Attribute("Target");
                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target)) rels[id] = target!;
            }
        }

        var shared = new List<string>();
        var ssEntry = Find("xl/sharedStrings.xml");
        if (ssEntry != null)
        {
            foreach (var si in LoadXml(ssEntry).Descendants().Where(e => e.Name.LocalName == "si"))
            {
                shared.Add(string.Concat(si.Descendants()
                    .Where(e => e.Name.LocalName == "t" && e.Ancestors().All(a => a.Name.LocalName != "rPh"))
                    .Select(e => e.Value)));
            }
        }

        var dateStyles = LoadDateStyles(Find("xl/styles.xml"));

        var sheets = new List<RawSheet>();
        int idx = 0;
        foreach (var sEl in wbDoc.Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            idx++;
            string name = (string?)sEl.Attribute("name") ?? ("Sheet" + idx);
            string? rid = sEl.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
            string target = rid != null && rels.TryGetValue(rid, out var relTarget) ? relTarget : $"worksheets/sheet{idx}.xml";
            string normalized = target.StartsWith("/")
                ? target.TrimStart('/')
                : new Uri(new Uri("http://x/xl/"), target).AbsolutePath.TrimStart('/');
            var entry = Find(normalized) ?? Find("xl/" + target.TrimStart('/'));
            var raw = new RawSheet { Name = name };
            sheets.Add(raw);
            if (entry == null) continue;

            var doc = LoadXml(entry);
            int rowSeq = 0;
            foreach (var rowEl in doc.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                int r = int.TryParse((string?)rowEl.Attribute("r"), out var rr) ? rr - 1 : rowSeq;
                rowSeq = r + 1;
                var cells = new SortedDictionary<int, string>();
                foreach (var cEl in rowEl.Elements().Where(e => e.Name.LocalName == "c"))
                {
                    string cellRef = (string?)cEl.Attribute("r") ?? "";
                    int col = ColumnFromRef(cellRef);
                    if (col < 0) continue;
                    string t = (string?)cEl.Attribute("t") ?? "";
                    string rawVal = cEl.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? "";
                    string text;
                    if (t == "s")
                    {
                        text = int.TryParse(rawVal, out int si) && si >= 0 && si < shared.Count ? shared[si] : "";
                    }
                    else if (t == "inlineStr")
                    {
                        var isEl = cEl.Elements().FirstOrDefault(e => e.Name.LocalName == "is");
                        text = isEl == null ? "" : string.Concat(isEl.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value));
                    }
                    else if (t == "str") text = rawVal;
                    else if (t == "b") text = rawVal == "1" ? "TRUE" : "FALSE";
                    else if (t == "e") text = "";
                    else
                    {
                        if (rawVal.Length > 0 && double.TryParse(rawVal, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                        {
                            int styleIndex = int.TryParse((string?)cEl.Attribute("s"), out var ss) ? ss : 0;
                            if (styleIndex >= 0 && styleIndex < dateStyles.Count && dateStyles[styleIndex] && d >= 1 && d <= 2958465)
                            {
                                var dt = DateTime.FromOADate(d);
                                text = dt.TimeOfDay.TotalSeconds > 0 ? dt.ToString("yyyy-MM-dd HH:mm") : dt.ToString("yyyy-MM-dd");
                            }
                            else text = FormatNumber(d);
                        }
                        else text = rawVal;
                    }
                    if (text.Length > 0) cells[col] = text;
                }
                if (cells.Count > 0) raw.Rows[r] = cells;
            }
        }
        return sheets;
    }

    private static List<bool> LoadDateStyles(ZipArchiveEntry? stylesEntry)
    {
        var result = new List<bool>();
        if (stylesEntry == null) return result;
        try
        {
            using var s = stylesEntry.Open();
            var doc = XDocument.Load(s);
            var customFormats = new Dictionary<int, string>();
            foreach (var nf in doc.Descendants().Where(e => e.Name.LocalName == "numFmt"))
            {
                if (int.TryParse((string?)nf.Attribute("numFmtId"), out int id))
                    customFormats[id] = (string?)nf.Attribute("formatCode") ?? "";
            }
            var cellXfs = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "cellXfs");
            if (cellXfs == null) return result;
            foreach (var xf in cellXfs.Elements().Where(e => e.Name.LocalName == "xf"))
            {
                int numFmtId = int.TryParse((string?)xf.Attribute("numFmtId"), out int id) ? id : 0;
                bool isDate;
                if (customFormats.TryGetValue(numFmtId, out var code)) isDate = LooksLikeDateFormat(code);
                else isDate = (numFmtId >= 14 && numFmtId <= 22) || (numFmtId >= 27 && numFmtId <= 36)
                              || (numFmtId >= 45 && numFmtId <= 47) || (numFmtId >= 50 && numFmtId <= 58);
                result.Add(isDate);
            }
        }
        catch
        {
            // 스타일을 읽지 못하면 날짜 서식 변환 없이 원본 숫자로 읽는다.
        }
        return result;
    }

    private static bool LooksLikeDateFormat(string code)
    {
        if (string.IsNullOrEmpty(code)) return false;
        var sb = new StringBuilder();
        bool inQuote = false;
        for (int i = 0; i < code.Length; i++)
        {
            char ch = code[i];
            if (ch == '"') { inQuote = !inQuote; continue; }
            if (inQuote) continue;
            if (ch == '\\') { i++; continue; }
            if (ch == '[')
            {
                int end = code.IndexOf(']', i + 1);
                if (end > i) { i = end; continue; }
            }
            if (ch == ';') break;
            sb.Append(char.ToLowerInvariant(ch));
        }
        string fmt = sb.ToString();
        return fmt.Contains('y') || fmt.Contains('d');
    }

    private static int ColumnFromRef(string cellRef)
    {
        int col = 0, letters = 0;
        foreach (char ch in cellRef)
        {
            if (ch >= 'A' && ch <= 'Z') { col = col * 26 + (ch - 'A' + 1); letters++; }
            else if (ch >= 'a' && ch <= 'z') { col = col * 26 + (ch - 'a' + 1); letters++; }
            else break;
        }
        return letters == 0 ? -1 : col - 1;
    }
}
