using System.Text;

namespace AmojeHubUploader.Core;

public sealed class ExportFileResult
{
    public int Lt { get; init; }
    public DateTime ReceiptDate { get; init; }
    public string Path { get; init; } = "";
    public string FileName { get; init; } = "";
    public int RowCount { get; init; }
    public decimal TotalQuantity { get; init; }
}

public sealed class ExportOutcome
{
    public string OutputFolder { get; init; } = "";
    public List<ExportFileResult> Files { get; init; } = new();
    public List<string> Messages { get; init; } = new();
}

/// <summary>선택된 LT 슬롯별로 허브메카 업로드용 엑셀 파일을 생성한다.</summary>
public static class ExportService
{
    public static string SanitizePrefix(string? prefix)
    {
        var p = (prefix ?? "").Trim();
        if (p.Length == 0) p = "아모제";
        foreach (var ch in Path.GetInvalidFileNameChars()) p = p.Replace(ch, '_');
        return p;
    }

    /// <summary>예: 아모제_261228_d1.xls (접두어_입고일YYMMDD_dLT.확장자)</summary>
    public static string BuildFileName(string? prefix, int lt, DateTime receiptDate, bool xlsx)
    {
        var p = SanitizePrefix(prefix);
        return $"{p}_{receiptDate:yyMMdd}_d{lt}.{(xlsx ? "xlsx" : "xls")}";
    }

    public static ExportOutcome Export(ConversionResult result, string outputFolder, string? prefix, bool xlsx)
    {
        var outcome = new ExportOutcome { OutputFolder = outputFolder };
        if (string.IsNullOrWhiteSpace(outputFolder))
            throw new ArgumentException("출력 폴더가 지정되지 않았습니다.", nameof(outputFolder));

        Directory.CreateDirectory(outputFolder);
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var slot in result.Slots.Where(s => s.Slot.Enabled).OrderBy(s => s.Slot.Lt))
        {
            if (slot.Rows.Count == 0)
            {
                outcome.Messages.Add($"LT{slot.Slot.Lt} ({DisplayFormat.Date(slot.Slot.ReceiptDate)}): 추출된 주문이 없어 파일을 만들지 않았습니다.");
                continue;
            }

            string fileName = BuildFileName(prefix, slot.Slot.Lt, slot.Slot.ReceiptDate, xlsx);
            string baseName = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            int seq = 2;
            while (!usedNames.Add(fileName))
                fileName = $"{baseName}_{seq++}{ext}";

            string path = Path.Combine(outputFolder, fileName);
            UploadWorkbookWriter.Write(path, slot.Rows, xlsx);

            var fi = new FileInfo(path);
            outcome.Files.Add(new ExportFileResult
            {
                Lt = slot.Slot.Lt,
                ReceiptDate = slot.Slot.ReceiptDate,
                Path = fi.FullName,
                FileName = fi.Name,
                RowCount = slot.Rows.Count,
                TotalQuantity = slot.Rows.Sum(r => r.Quantity),
            });
            outcome.Messages.Add($"생성: {fileName} — {slot.Rows.Count}건 / 수량 {DisplayFormat.Number(slot.Rows.Sum(r => r.Quantity))}");
        }

        return outcome;
    }
}
