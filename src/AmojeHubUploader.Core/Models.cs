namespace AmojeHubUploader.Core;

/// <summary>아모제(RealGrid) 주문 엑셀에서 읽어온 원본 주문 1건.</summary>
public sealed class SourceOrder
{
    public int ExcelRow { get; init; }
    public string No { get; init; } = "";
    public string OrderNo { get; init; } = "";
    public DateTime? OrderDate { get; init; }
    public string OrderType { get; init; } = "";
    public int Lt { get; init; }
    public DateTime ReceiptDate { get; init; }
    public string CustomerCode { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public string SupplierItemCode { get; init; } = "";
    public string ItemName { get; init; } = "";
    public decimal Quantity { get; init; }
    public string Spec { get; init; } = "";
    public string VatIncluded { get; init; } = "";
    public string OrderUnit { get; init; } = "";
    public decimal UnitPrice { get; init; }
    public decimal? TaxAmount { get; init; }
    public decimal? SupplyAmount { get; init; }
    public decimal? TotalAmount { get; init; }
    public string Notes { get; init; } = "";
    public string OrderDeadline { get; init; } = "";
}

/// <summary>허브메카 업로드 파일의 한 줄(변환 결과).</summary>
public sealed class UploadRow
{
    public int Lt { get; init; }
    public DateTime ReceiptDate { get; init; }

    // 허브메카 업로드 10개 컬럼
    public string CustomerCode { get; init; } = "";   // 매출처코드
    public string CustomerName { get; init; } = "";   // 매출처명
    public string ItemCode { get; init; } = "";       // 품목코드
    public string ItemName { get; init; } = "";       // 품목명
    public decimal Quantity { get; init; }            // 수량
    public string Spec { get; init; } = "";           // 규격
    public string Taxable { get; init; } = "";        // 과세여부
    public string Unit { get; init; } = "";           // 단위
    public decimal UnitPrice { get; init; }           // 단가
    public string Note { get; init; } = "";           // 비고

    // 화면 표시/검증용(업로드 파일에는 포함되지 않음)
    public int SourceRow { get; init; }
    public string SourceCustomerName { get; init; } = "";
    public CustomerMapStatus CustomerStatus { get; init; }
    public string OrderNo { get; init; } = "";
}

public enum CustomerMapStatus
{
    Mapped,
    Deleted,
    Unmapped,
}

public sealed class CustomerResolution
{
    public string Code { get; init; } = "";
    public string HubName { get; init; } = "";
    public string SourceName { get; init; } = "";
    public CustomerMapStatus Status { get; init; }
}

/// <summary>리드타임(LT) 슬롯 하나의 입고일 선택 상태.</summary>
public sealed class SlotSelection
{
    public int Lt { get; set; }
    public bool Enabled { get; set; }
    public DateTime ReceiptDate { get; set; }
    public bool ManuallySet { get; set; }
}

public sealed class SlotResult
{
    public SlotSelection Slot { get; init; } = new();
    public List<UploadRow> Rows { get; init; } = new();
    public int ExcludedCount { get; init; }
    public int UnmappedCustomerRows { get; init; }
    public decimal TotalQuantity => Rows.Sum(r => r.Quantity);
    public int RowCount => Rows.Count;
}

public sealed class IssueRow
{
    public string Type { get; init; } = "";       // 미등록 거래처 / 매핑 제외 / 미포함
    public int Lt { get; init; }
    public DateTime ReceiptDate { get; init; }
    public string CustomerCode { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public string ItemName { get; init; } = "";
    public string Reason { get; init; } = "";
}

public sealed class ConversionResult
{
    public DateTime WorkDate { get; init; }
    public List<SlotResult> Slots { get; init; } = new();
    public List<UploadRow> AllRows { get; init; } = new();
    public List<IssueRow> Issues { get; init; } = new();
    public int SourceOrderCount { get; init; }
    public int CoveredSourceCount { get; init; }
    public int UncoveredSourceCount { get; init; }
    public int ExcludedSourceCount { get; init; }
    public int UnmappedCustomerRowCount { get; init; }
    public int ExportableFileCount => Slots.Count(s => s.Slot.Enabled && s.Rows.Count > 0);
    public decimal TotalQuantity => AllRows.Sum(r => r.Quantity);
}

/// <summary>허브메카 '품목별 주문조회 / 품목리스트' 내역 1건 (참고/대조용).</summary>
public sealed class HubItemRow
{
    public string ReceiptDate { get; init; } = "";      // 입고일자 (YYYYMMDD 등 원문)
    public string CustomerName { get; init; } = "";     // 허브메카 매출처명
    public string ItemCode { get; init; } = "";         // 허브메카 품목코드
    public string ItemName { get; init; } = "";         // 허브메카 품목명
    public string Spec { get; init; } = "";
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = "";
    public string Taxable { get; init; } = "";
    public decimal UnitPrice { get; init; }
    public string SupplierItemCode { get; init; } = ""; // 대기업품목코드 (아모제 공급처품목코드)
    public string SupplierName { get; init; } = "";     // 매입처명
    public string Note { get; init; } = "";
}

public static class DisplayFormat
{
    public static string Date(DateTime d) => d.ToString("yyyy-MM-dd");
    public static string DateWeekday(DateTime d)
    {
        string[] w = { "일", "월", "화", "수", "목", "금", "토" };
        return $"{d:yyyy-MM-dd} ({w[(int)d.DayOfWeek]})";
    }

    public static string Number(decimal v)
    {
        return v == decimal.Truncate(v)
            ? decimal.Truncate(v).ToString("0")
            : v.ToString("0.##");
    }
}
