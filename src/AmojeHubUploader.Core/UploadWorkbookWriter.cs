using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;

namespace AmojeHubUploader.Core;

/// <summary>허브메카 업로드 양식(10개 컬럼)으로 엑셀 파일을 생성한다. (.xls = Excel 97-2003 / .xlsx)</summary>
public static class UploadWorkbookWriter
{
    public static readonly string[] Headers =
    {
        "매출처코드", "매출처명", "품목코드", "품목명", "수량", "규격", "과세여부", "단위", "단가", "비고",
    };

    private static readonly int[] ColumnWidthChars = { 12, 30, 16, 46, 9, 22, 10, 8, 12, 28 };

    public static void Write(string path, IReadOnlyList<UploadRow> rows, bool xlsx)
    {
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
        headerStyle.WrapText = true;

        var bodyFont = wb.CreateFont();
        bodyFont.FontName = "맑은 고딕";
        bodyFont.FontHeightInPoints = 10;

        var bodyStyle = wb.CreateCellStyle();
        bodyStyle.SetFont(bodyFont);
        bodyStyle.VerticalAlignment = VerticalAlignment.Center;

        var numberFont = wb.CreateFont();
        numberFont.FontName = "맑은 고딕";
        numberFont.FontHeightInPoints = 10;
        var numberStyle = wb.CreateCellStyle();
        numberStyle.SetFont(numberFont);
        numberStyle.VerticalAlignment = VerticalAlignment.Center;
        numberStyle.Alignment = HorizontalAlignment.Right;
        // 숫자 서식은 General(기본)을 사용한다. (예: "#,##0.##" 은 정수 1을 "1." 로 표시하므로 사용하지 않음)

        var headerRow = sheet.CreateRow(0);
        headerRow.HeightInPoints = 22;
        for (int c = 0; c < Headers.Length; c++)
        {
            var cell = headerRow.CreateCell(c, CellType.String);
            cell.SetCellValue(Headers[c]);
            cell.CellStyle = headerStyle;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var u = rows[i];
            var row = sheet.CreateRow(i + 1);
            row.CreateCell(0, CellType.String).SetCellValue(u.CustomerCode);
            row.CreateCell(1, CellType.String).SetCellValue(u.CustomerName);
            row.CreateCell(2, CellType.String).SetCellValue(u.ItemCode);
            row.CreateCell(3, CellType.String).SetCellValue(u.ItemName);
            var qtyCell = row.CreateCell(4, CellType.Numeric);
            qtyCell.SetCellValue((double)u.Quantity);
            qtyCell.CellStyle = numberStyle;
            row.CreateCell(5, CellType.String).SetCellValue(u.Spec);
            row.CreateCell(6, CellType.String).SetCellValue(u.Taxable);
            row.CreateCell(7, CellType.String).SetCellValue(u.Unit);
            var priceCell = row.CreateCell(8, CellType.Numeric);
            priceCell.SetCellValue((double)u.UnitPrice);
            priceCell.CellStyle = numberStyle;
            row.CreateCell(9, CellType.String).SetCellValue(u.Note ?? "");

            for (int c = 0; c < Headers.Length; c++)
            {
                var cell = row.GetCell(c);
                if (cell != null && c != 4 && c != 8) cell.CellStyle = bodyStyle;
            }
        }

        for (int c = 0; c < Headers.Length; c++)
            sheet.SetColumnWidth(c, ColumnWidthChars[c] * 256);

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        wb.Write(fs);
    }
}
