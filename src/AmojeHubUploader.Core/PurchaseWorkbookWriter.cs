using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;

namespace AmojeHubUploader.Core;

/// <summary>식자재 매입 업로드용 엑셀(.xlsx/.xls)을 사용자 지정 컬럼 순서 그대로 작성한다.</summary>
public static class PurchaseWorkbookWriter
{
    public static void Write(string path, IReadOnlyList<string> headers, IReadOnlyList<PurchasePreviewRow> rows,
        IReadOnlyList<bool> asNumbers, bool xlsx)
    {
        if (headers.Count == 0) throw new InvalidOperationException("출력 컬럼이 없습니다.");
        if (!xlsx && rows.Count + 1 > 65536)
            throw new InvalidOperationException("xls 형식은 65,536행까지 저장할 수 있습니다. 파일 형식을 xlsx로 바꿔 주세요.");

        IWorkbook wb = xlsx ? new XSSFWorkbook() : new HSSFWorkbook();
        ISheet sheet = wb.CreateSheet("Sheet1");

        var headerFont = wb.CreateFont();
        headerFont.FontName = "맑은 고딕";
        headerFont.FontHeightInPoints = 10;
        headerFont.IsBold = true;
        headerFont.Color = IndexedColors.DarkBlue.Index;

        var headerStyle = wb.CreateCellStyle();
        headerStyle.SetFont(headerFont);
        headerStyle.FillForegroundColor = IndexedColors.PaleBlue.Index;
        headerStyle.FillPattern = FillPattern.SolidForeground;
        headerStyle.Alignment = HorizontalAlignment.Center;
        headerStyle.VerticalAlignment = VerticalAlignment.Center;
        headerStyle.BorderTop = BorderStyle.Thin;
        headerStyle.BorderBottom = BorderStyle.Thin;
        headerStyle.BorderLeft = BorderStyle.Thin;
        headerStyle.BorderRight = BorderStyle.Thin;

        var bodyFont = wb.CreateFont();
        bodyFont.FontName = "맑은 고딕";
        bodyFont.FontHeightInPoints = 10;

        var bodyStyle = wb.CreateCellStyle();
        bodyStyle.SetFont(bodyFont);
        bodyStyle.VerticalAlignment = VerticalAlignment.Center;
        bodyStyle.Alignment = HorizontalAlignment.Left;

        var numberStyle = wb.CreateCellStyle();
        numberStyle.SetFont(bodyFont);
        numberStyle.VerticalAlignment = VerticalAlignment.Center;
        numberStyle.Alignment = HorizontalAlignment.Right;

        var headerRow = sheet.CreateRow(0);
        headerRow.HeightInPoints = 22;
        for (int c = 0; c < headers.Count; c++)
        {
            var cell = headerRow.CreateCell(c, CellType.String);
            cell.SetCellValue(headers[c] ?? "");
            cell.CellStyle = headerStyle;
        }

        for (int r = 0; r < rows.Count; r++)
        {
            var src = rows[r].Values;
            var row = sheet.CreateRow(r + 1);
            for (int c = 0; c < headers.Count; c++)
            {
                string header = headers[c] ?? "";
                string value = src.TryGetValue(header, out var v) ? (v ?? "").Trim() : "";
                bool numeric = c < asNumbers.Count && asNumbers[c];
                if (numeric && value.Length > 0 && PurchaseNumber.TryParse(value, out decimal num))
                {
                    var cell = row.CreateCell(c, CellType.Numeric);
                    cell.SetCellValue((double)num);
                    cell.CellStyle = numberStyle;
                }
                else
                {
                    var cell = row.CreateCell(c, CellType.String);
                    cell.SetCellValue(value);
                    cell.CellStyle = bodyStyle;
                }
            }
        }

        for (int c = 0; c < headers.Count; c++)
        {
            int maxWidth = DisplayWidth(headers[c] ?? "");
            int limit = Math.Min(rows.Count, 200);
            for (int r = 0; r < limit; r++)
            {
                string value = rows[r].Values.TryGetValue(headers[c] ?? "", out var v) ? v ?? "" : "";
                maxWidth = Math.Max(maxWidth, DisplayWidth(value));
            }
            int chars = Math.Clamp(maxWidth + 3, 8, 42);
            sheet.SetColumnWidth(c, chars * 256);
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        wb.Write(fs);
    }

    private static int DisplayWidth(string? s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int w = 0;
        foreach (char ch in s)
            w += ch >= 0x2E80 ? 2 : 1; // 한글·한자·전각 문자는 2칸으로 계산
        return w;
    }
}
