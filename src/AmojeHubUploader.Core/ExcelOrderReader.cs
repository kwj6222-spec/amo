using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;

namespace AmojeHubUploader.Core;

public sealed class OrderReadResult
{
    public string FilePath { get; set; } = "";
    public string SheetName { get; set; } = "";
    public int HeaderRowNumber { get; set; }
    public int TotalRowsScanned { get; set; }
    public List<SourceOrder> Orders { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public sealed class ItemListReadResult
{
    public string FilePath { get; set; } = "";
    public string SheetName { get; set; } = "";
    public List<HubItemRow> Items { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// 아모제 주문 엑셀(.xlsx/.xls)과 허브메카 품목리스트 엑셀을 읽는다.
/// - .xlsx 는 ZIP+XML 직접 파싱(RealGrid/UbiReport 내보내기의 끊긴 drawing 관계 등에 영향받지 않음)
/// - .xls  는 NPOI HSSF 로 읽는다.
/// - 엑셀에서 파일을 열어둔 상태에서도 읽을 수 있도록 FileShare.ReadWrite 로 연다.
/// </summary>
public static class ExcelOrderReader
{
    // ============================================================ internal sheet model
    private sealed class CellData
    {
        public string Text = "";
        public double? Number;
        public bool IsNumeric => Number.HasValue;
    }

    private sealed class SheetGrid
    {
        public string Name = "";
        public readonly SortedDictionary<int, SortedDictionary<int, CellData>> Rows = new();

        public int LastRowIndex => Rows.Count == 0 ? -1 : Rows.Keys.Max();

        public void Set(int r, int c, CellData cell)
        {
            if (!Rows.TryGetValue(r, out var row)) Rows[r] = row = new SortedDictionary<int, CellData>();
            row[c] = cell;
        }

        public CellData? Get(int r, int c)
            => Rows.TryGetValue(r, out var row) && row.TryGetValue(c, out var cell) ? cell : null;

        public SortedDictionary<int, CellData>? GetRow(int r)
            => Rows.TryGetValue(r, out var row) ? row : null;
    }

    // ============================================================ loading
    private static List<SheetGrid> LoadSheets(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Span<byte> head = stackalloc byte[8];
        int n = fs.Read(head);
        fs.Position = 0;
        bool isXls = n >= 4 && head[0] == 0xD0 && head[1] == 0xCF && head[2] == 0x11 && head[3] == 0xE0;
        return isXls ? LoadXlsSheets(fs) : LoadXlsxSheets(fs);
    }

    private static List<SheetGrid> LoadXlsSheets(Stream stream)
    {
        var wb = new HSSFWorkbook(stream);
        var list = new List<SheetGrid>();
        for (int s = 0; s < wb.NumberOfSheets; s++)
        {
            var sh = wb.GetSheetAt(s);
            var grid = new SheetGrid { Name = sh.SheetName };
            for (int r = 0; r <= sh.LastRowNum; r++)
            {
                var row = sh.GetRow(r);
                if (row == null) continue;
                for (int c = 0; c < row.LastCellNum; c++)
                {
                    var cell = row.GetCell(c);
                    if (cell == null) continue;
                    var type = cell.CellType == CellType.Formula ? cell.CachedFormulaResultType : cell.CellType;
                    switch (type)
                    {
                        case CellType.String:
                            grid.Set(r, c, new CellData { Text = cell.StringCellValue ?? "" });
                            break;
                        case CellType.Numeric:
                            grid.Set(r, c, new CellData { Number = cell.NumericCellValue });
                            break;
                        case CellType.Boolean:
                            grid.Set(r, c, new CellData { Text = cell.BooleanCellValue ? "TRUE" : "FALSE" });
                            break;
                    }
                }
            }
            list.Add(grid);
        }
        return list;
    }

    private static List<SheetGrid> LoadXlsxSheets(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries) entries[e.FullName.Replace('\\', '/')] = e;

        ZipArchiveEntry? Find(string name) => entries.TryGetValue(name, out var e) ? e : null;

        var wbEntry = Find("xl/workbook.xml") ?? throw new InvalidDataException("xlsx 파일에 xl/workbook.xml 이 없습니다.");
        var wbDoc = LoadXml(wbEntry);
        var rels = new Dictionary<string, string>(StringComparer.Ordinal);
        var relEntry = Find("xl/_rels/workbook.xml.rels");
        if (relEntry != null)
        {
            foreach (var rel in LoadXml(relEntry).Descendants().Where(e => e.Name.LocalName == "Relationship"))
            {
                var id = (string?)rel.Attribute("Id");
                var target = (string?)rel.Attribute("Target");
                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target)) rels[id] = target;
            }
        }

        // shared strings
        var shared = new List<string>();
        var ssEntry = Find("xl/sharedStrings.xml");
        if (ssEntry != null)
        {
            foreach (var si in LoadXml(ssEntry).Descendants().Where(e => e.Name.LocalName == "si"))
            {
                var text = string.Concat(si.Descendants()
                    .Where(e => e.Name.LocalName == "t" && e.Ancestors().All(a => a.Name.LocalName != "rPh"))
                    .Select(e => e.Value));
                shared.Add(text);
            }
        }

        var sheets = new List<SheetGrid>();
        var sheetEls = wbDoc.Descendants().Where(e => e.Name.LocalName == "sheet").ToList();
        int idx = 0;
        foreach (var sEl in sheetEls)
        {
            idx++;
            string name = (string?)sEl.Attribute("name") ?? ("Sheet" + idx);
            string? rid = sEl.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
            string target = "";
            if (rid != null && rels.TryGetValue(rid, out var relTarget)) target = relTarget;
            if (target.Length == 0) target = $"worksheets/sheet{idx}.xml";

            string normalized;
            if (target.StartsWith("/")) normalized = target.TrimStart('/');
            else normalized = new Uri(new Uri("http://x/xl/"), target).AbsolutePath.TrimStart('/');

            var entry = Find(normalized) ?? Find("xl/" + target.TrimStart('/'));
            if (entry == null) { sheets.Add(new SheetGrid { Name = name }); continue; }

            var grid = new SheetGrid { Name = name };
            var doc = LoadXml(entry);
            int rowSeq = 0;
            foreach (var rowEl in doc.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                int r = int.TryParse((string?)rowEl.Attribute("r"), out var rr) ? rr - 1 : rowSeq;
                rowSeq = r + 1;
                foreach (var cEl in rowEl.Elements().Where(e => e.Name.LocalName == "c"))
                {
                    string cellRef = (string?)cEl.Attribute("r") ?? "";
                    int col = ColumnFromRef(cellRef);
                    if (col < 0) continue;

                    string t = (string?)cEl.Attribute("t") ?? "";
                    var vEl = cEl.Elements().FirstOrDefault(e => e.Name.LocalName == "v");
                    string raw = vEl?.Value ?? "";

                    if (t == "s")
                    {
                        if (int.TryParse(raw, out int si) && si >= 0 && si < shared.Count)
                            grid.Set(r, col, new CellData { Text = shared[si] });
                    }
                    else if (t == "inlineStr")
                    {
                        var isEl = cEl.Elements().FirstOrDefault(e => e.Name.LocalName == "is");
                        if (isEl != null)
                            grid.Set(r, col, new CellData { Text = string.Concat(isEl.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value)) });
                    }
                    else if (t == "str")
                    {
                        grid.Set(r, col, new CellData { Text = raw });
                    }
                    else if (t == "b")
                    {
                        grid.Set(r, col, new CellData { Text = raw == "1" ? "TRUE" : "FALSE" });
                    }
                    else if (t == "e")
                    {
                        // 오류값은 빈 값으로 둔다
                    }
                    else
                    {
                        if (raw.Length > 0 && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                            grid.Set(r, col, new CellData { Number = d });
                        else if (raw.Length > 0)
                            grid.Set(r, col, new CellData { Text = raw });
                    }
                }
            }
            sheets.Add(grid);
        }
        return sheets;
    }

    private static XDocument LoadXml(ZipArchiveEntry entry)
    {
        using var s = entry.Open();
        return XDocument.Load(s);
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

    // ============================================================ cell helpers
    private static string CellText(CellData? cell)
    {
        if (cell == null) return "";
        if (cell.Number.HasValue)
        {
            double d = cell.Number.Value;
            if (Math.Abs(d - Math.Round(d)) < 1e-9 && Math.Abs(d) < 1e15)
                return ((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
            return d.ToString("0.###############", CultureInfo.InvariantCulture);
        }
        return (cell.Text ?? "").Trim();
    }

    private static bool TryParseDecimal(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().Replace(",", "").Replace(" ", "").Replace("₩", "").Replace("원", "");
        if (t == "-") return false;
        return decimal.TryParse(t, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseInt(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim();
        if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return true;
        if (decimal.TryParse(t.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var dec))
        {
            value = (int)decimal.Truncate(dec);
            return true;
        }
        return false;
    }

    private static decimal ReadDecimal(CellData? cell, out bool ok)
    {
        ok = true;
        if (cell == null) { ok = false; return 0; }
        if (cell.Number.HasValue)
        {
            double d = cell.Number.Value;
            if (double.IsNaN(d) || double.IsInfinity(d)) { ok = false; return 0; }
            return Math.Round((decimal)d, 6);
        }
        if (TryParseDecimal(cell.Text, out var v)) return v;
        ok = false;
        return 0;
    }

    private static decimal? ReadDecimalOrNull(CellData? cell)
    {
        if (cell == null) return null;
        var v = ReadDecimal(cell, out bool ok);
        return ok ? v : null;
    }

    private static readonly string[] DateFormats =
    {
        "yyyy/M/d", "yyyy-MM-dd", "yyyy.MM.dd", "yyyyMMdd", "yyyy/MM/dd", "yyyy-M-d", "yyyy.M.d",
        "M/d/yyyy", "MM/dd/yyyy", "yyyy/M/d H:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy/M/d HH:mm", "yyyy-MM-dd HH:mm",
    };

    private static DateTime? ReadDate(CellData? cell)
    {
        if (cell == null) return null;
        if (cell.Number.HasValue)
        {
            double d = cell.Number.Value;
            if (d >= 20000 && d <= 80000) return DateTime.FromOADate(d).Date;   // 엑셀 날짜 시리얼
            if (Math.Abs(d - Math.Round(d)) < 1e-9)
            {
                var s = ((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
                if (s.Length == 8 && DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    return dt.Date;
            }
            return null;
        }
        var text = (cell.Text ?? "").Trim();
        if (text.Length == 0) return null;
        if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return exact.Date;
        if (DateTime.TryParse(text, new CultureInfo("ko-KR"), DateTimeStyles.None, out var parsed))
            return parsed.Date;
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            return parsed.Date;
        return null;
    }

    private static string NormHeader(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Trim().TrimStart('\uFEFF').Replace(" ", "").Replace("\t", "").Replace("\n", "").Replace("\r", "").ToUpperInvariant();
    }

    private static Dictionary<string, int> ReadHeader(SortedDictionary<int, CellData> row)
    {
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (c, cell) in row)
        {
            var h = NormHeader(CellText(cell));
            if (h.Length > 0 && !dict.ContainsKey(h)) dict[h] = c;
        }
        return dict;
    }

    private static int FindCol(Dictionary<string, int> headers, params string[] names)
    {
        foreach (var n in names)
        {
            var key = NormHeader(n);
            if (headers.TryGetValue(key, out int idx)) return idx;
        }
        return -1;
    }

    // ============================================================ orders
    /// <summary>아모제 주문 엑셀 읽기 (헤더 자동 탐색, 'Σ' 요약행/빈 행 자동 제외).</summary>
    public static OrderReadResult ReadOrders(string path)
    {
        var result = new OrderReadResult { FilePath = path };
        var sheets = LoadSheets(path);

        SheetGrid? sheet = null;
        int headerRowIdx = -1;
        Dictionary<string, int>? headers = null;

        foreach (var sh in sheets)
        {
            int limit = Math.Min(sh.LastRowIndex, 25);
            for (int r = 0; r <= limit; r++)
            {
                var row = sh.GetRow(r);
                if (row == null) continue;
                var h = ReadHeader(row);
                if (h.ContainsKey(NormHeader("거래처코드")) && h.ContainsKey(NormHeader("공급처품목코드"))
                    && h.ContainsKey(NormHeader("입고일")) && h.ContainsKey(NormHeader("LT")))
                {
                    sheet = sh; headerRowIdx = r; headers = h; break;
                }
            }
            if (sheet != null) break;
        }

        if (sheet == null || headers == null)
            throw new InvalidDataException("아모제 주문 엑셀에서 헤더(거래처코드 / 공급처품목코드 / 입고일 / LT 등)를 찾지 못했습니다.\n아모제 주문내역 엑셀 파일인지 확인해 주세요.");

        result.SheetName = sheet.Name;
        result.HeaderRowNumber = headerRowIdx + 1;

        int cNo = FindCol(headers, "No.", "No", "번호");
        int cOrderNo = FindCol(headers, "주문번호");
        int cOrderDate = FindCol(headers, "주문일자");
        int cOrderType = FindCol(headers, "주문구분");
        int cLt = FindCol(headers, "LT");
        int cReceipt = FindCol(headers, "입고일");
        int cCustCode = FindCol(headers, "거래처코드");
        int cCustName = FindCol(headers, "거래처명");
        int cItemCode = FindCol(headers, "공급처품목코드");
        int cItemName = FindCol(headers, "품목명");
        int cQty = FindCol(headers, "수량");
        int cSpec = FindCol(headers, "규격");
        int cVat = FindCol(headers, "부가세포함여부");
        int cUnit = FindCol(headers, "주문단위");
        int cPrice = FindCol(headers, "단가");
        int cAmount = FindCol(headers, "금액");
        int cTax = FindCol(headers, "세액");
        int cTotal = FindCol(headers, "합계금액");
        int cDeadline = FindCol(headers, "주문마감일시");
        int cNotes = FindCol(headers, "특이사항");

        var missing = new List<string>();
        if (cLt < 0) missing.Add("LT");
        if (cReceipt < 0) missing.Add("입고일");
        if (cCustCode < 0) missing.Add("거래처코드");
        if (cItemCode < 0) missing.Add("공급처품목코드");
        if (cItemName < 0) missing.Add("품목명");
        if (cQty < 0) missing.Add("수량");
        if (cPrice < 0) missing.Add("단가");
        if (missing.Count > 0)
            throw new InvalidDataException("아모제 주문 엑셀에 필요한 컬럼이 없습니다: " + string.Join(", ", missing));

        int lastRow = sheet.LastRowIndex;
        for (int r = headerRowIdx + 1; r <= lastRow; r++)
        {
            var row = sheet.GetRow(r);
            if (row == null) continue;
            result.TotalRowsScanned++;

            CellData? C(int col) => col >= 0 ? row.TryGetValue(col, out var v) ? v : null : null;

            string ltText = CellText(C(cLt));
            string custCode = CellText(C(cCustCode));
            string itemCode = CellText(C(cItemCode));
            var receipt = ReadDate(C(cReceipt));

            bool ltOk = TryParseInt(ltText, out int lt);
            bool looksLikeData = receipt != null || ltOk || itemCode.Length > 0 || custCode.Length > 0;
            if (!looksLikeData) continue;   // 합계(Σ) 행·빈 행

            if (receipt == null || !ltOk)
            {
                bool summaryRow = ltText.Length == 0 && custCode.Length == 0 && itemCode.Length == 0;
                if (!summaryRow)
                    result.Warnings.Add($"{r + 1}행: LT/입고일을 해석할 수 없어 건너뜀 (LT='{ltText}', 입고일='{CellText(C(cReceipt))}')");
                continue;
            }

            decimal qty = ReadDecimal(C(cQty), out bool qtyOk);
            decimal price = ReadDecimal(C(cPrice), out bool priceOk);
            if (!qtyOk) result.Warnings.Add($"{r + 1}행: 수량을 해석할 수 없어 0으로 처리 ('{CellText(C(cQty))}')");
            if (!priceOk) result.Warnings.Add($"{r + 1}행: 단가를 해석할 수 없어 0으로 처리 ('{CellText(C(cPrice))}')");

            result.Orders.Add(new SourceOrder
            {
                ExcelRow = r + 1,
                No = CellText(C(cNo)),
                OrderNo = CellText(C(cOrderNo)),
                OrderDate = ReadDate(C(cOrderDate)),
                OrderType = CellText(C(cOrderType)),
                Lt = lt,
                ReceiptDate = receipt.Value,
                CustomerCode = custCode,
                CustomerName = CellText(C(cCustName)),
                SupplierItemCode = itemCode,
                ItemName = CellText(C(cItemName)),
                Quantity = qty,
                Spec = CellText(C(cSpec)),
                VatIncluded = CellText(C(cVat)),
                OrderUnit = CellText(C(cUnit)),
                UnitPrice = price,
                SupplyAmount = ReadDecimalOrNull(C(cAmount)),
                TaxAmount = ReadDecimalOrNull(C(cTax)),
                TotalAmount = ReadDecimalOrNull(C(cTotal)),
                OrderDeadline = CellText(C(cDeadline)),
                Notes = C(cNotes) != null ? CellText(C(cNotes)) : "",
            });
        }

        return result;
    }

    // ============================================================ hubmeca item list (참고용)
    /// <summary>허브메카 '품목별 주문조회/품목리스트' 엑셀 읽기 (참고·대조용).</summary>
    public static ItemListReadResult ReadItemList(string path)
    {
        var result = new ItemListReadResult { FilePath = path };
        var sheets = LoadSheets(path);

        SheetGrid? sheet = null;
        int headerRowIdx = -1;
        Dictionary<string, int>? headers = null;

        foreach (var sh in sheets)
        {
            int limit = Math.Min(sh.LastRowIndex, 25);
            for (int r = 0; r <= limit; r++)
            {
                var row = sh.GetRow(r);
                if (row == null) continue;
                var h = ReadHeader(row);
                if (h.ContainsKey(NormHeader("품목코드")) && h.ContainsKey(NormHeader("품목명"))
                    && (h.ContainsKey(NormHeader("거래처명")) || h.ContainsKey(NormHeader("매출처명"))))
                {
                    sheet = sh; headerRowIdx = r; headers = h; break;
                }
            }
            if (sheet != null) break;
        }

        if (sheet == null || headers == null)
            throw new InvalidDataException("허브메카 품목리스트에서 헤더(품목코드 / 품목명 / 거래처명)를 찾지 못했습니다.");

        result.SheetName = sheet.Name;

        int cDate = FindCol(headers, "입고일자");
        int cCust = FindCol(headers, "거래처명", "매출처명");
        int cCode = FindCol(headers, "품목코드");
        int cName = FindCol(headers, "품목명");
        int cSpec = FindCol(headers, "규격");
        int cQty = FindCol(headers, "실수량", "발주수량", "수량");
        int cUnit = FindCol(headers, "단위");
        int cTax = FindCol(headers, "매출과세여부", "본사과세여부", "과세여부");
        int cPrice = FindCol(headers, "매출단가", "본사단가", "단가");
        int cSupplierCode = FindCol(headers, "대기업품목코드", "공급처품목코드", "아모제품목코드");
        int cSupplierName = FindCol(headers, "매입처명");
        int cNote = FindCol(headers, "비고");

        int lastRow = sheet.LastRowIndex;
        for (int r = headerRowIdx + 1; r <= lastRow; r++)
        {
            var row = sheet.GetRow(r);
            if (row == null) continue;
            CellData? C(int col) => col >= 0 ? row.TryGetValue(col, out var v) ? v : null : null;

            string code = CellText(C(cCode));
            string name = CellText(C(cName));
            if (code.Length == 0 && name.Length == 0) continue;

            result.Items.Add(new HubItemRow
            {
                ReceiptDate = CellText(C(cDate)),
                CustomerName = CellText(C(cCust)),
                ItemCode = code,
                ItemName = name,
                Spec = CellText(C(cSpec)),
                Quantity = ReadDecimal(C(cQty), out _),
                Unit = CellText(C(cUnit)),
                Taxable = CellText(C(cTax)),
                UnitPrice = ReadDecimal(C(cPrice), out _),
                SupplierItemCode = CellText(C(cSupplierCode)),
                SupplierName = CellText(C(cSupplierName)),
                Note = CellText(C(cNote)),
            });
        }

        return result;
    }
}
