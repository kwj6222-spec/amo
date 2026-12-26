using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>보조 화면 — 변환 내역 전체 미리보기. 세그먼티드 필터(전체 / LT1 / LT2 …).</summary>
public sealed class PreviewView : SecondaryViewBase
{
    private sealed class RowData
    {
        public int LtNo;
        public string Lt = "", Date = "", CustCode = "", CustName = "", ItemCode = "", ItemName = "";
        public string Qty = "", Spec = "", Taxable = "", Unit = "", Price = "", Note = "", SourceCustomer = "";
        public string? BadgeText;
        public TossBadgeKind BadgeKind;
    }

    private readonly TossSegmentedControl _seg;
    private readonly Label _lblSummary;
    private readonly TossGrid _grid;
    private readonly List<RowData> _rows = new();
    private int _filterLt;
    private bool _suppress;

    public PreviewView() : base("변환 내역")
    {
        _seg = new TossSegmentedControl { Height = 48, Width = 300, Options = new[] { "전체" } };
        _seg.SelectedIndexChanged += (_, _) =>
        {
            if (_suppress) return;
            var opt = _seg.SelectedOption;
            _filterLt = opt != null && opt.StartsWith("LT") ? int.Parse(opt.Substring(2)) : 0;
            ApplyFilter();
        };
        _lblSummary = new Label
        {
            AutoSize = false, BackColor = Theme.Canvas, Font = Theme.BodySmall, ForeColor = Theme.TextSecondary,
            TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, UseMnemonic = false,
        };
        _grid = new TossGrid { CellPaddingX = 6 };
        _grid.AddTextColumn("LT", "LT", 44, center: true);
        _grid.AddTextColumn("입고일", "입고일", 60, center: true);
        _grid.AddTextColumn("매출처코드", "매출처코드", 86);
        _grid.AddTextColumn("매출처명", "매출처명", 104);
        _grid.AddTextColumn("품목코드", "품목코드", 74);
        _grid.AddTextColumn("품목명", "품목명", 147);
        _grid.AddTextColumn("수량", "수량", 58, right: true);
        _grid.AddTextColumn("규격", "규격", 72);
        _grid.AddTextColumn("과세여부", "과세여부", 74, center: true);
        _grid.AddTextColumn("단위", "단위", 48, center: true);
        _grid.AddTextColumn("단가", "단가", 66, right: true);
        _grid.AddTextColumn("비고", "비고", 48);
        _grid.AddTextColumn("원본 거래처명", "원본 거래처명", 105, foreground: Theme.TextMuted);
        _grid.AddTextColumn("상태", "상태", 90);
        Body.Controls.AddRange(new Control[] { _seg, _lblSummary, _grid });
    }

    public void Render(ConversionResult? result)
    {
        _rows.Clear();
        var ltOptions = new List<int>();
        if (result != null)
        {
            foreach (var sr in result.Slots.Where(s => s.Slot.Enabled).OrderBy(s => s.Slot.Lt))
            {
                ltOptions.Add(sr.Slot.Lt);
                foreach (var r in sr.Rows)
                {
                    _rows.Add(new RowData
                    {
                        LtNo = r.Lt,
                        Lt = $"LT{r.Lt}",
                        Date = r.ReceiptDate.ToString("MM-dd"),
                        CustCode = r.CustomerCode,
                        CustName = r.CustomerName,
                        ItemCode = r.ItemCode,
                        ItemName = r.ItemName,
                        Qty = DisplayFormat.Number(r.Quantity),
                        Spec = r.Spec,
                        Taxable = r.Taxable,
                        Unit = r.Unit,
                        Price = DisplayFormat.Number(r.UnitPrice),
                        Note = r.Note,
                        SourceCustomer = r.SourceCustomerName,
                        BadgeText = r.CustomerStatus == CustomerMapStatus.Unmapped ? "미등록" : "정상",
                        BadgeKind = r.CustomerStatus == CustomerMapStatus.Unmapped ? TossBadgeKind.Warning : TossBadgeKind.Success,
                    });
                }
            }
        }

        var options = new List<string> { "전체" };
        foreach (var lt in ltOptions) options.Add($"LT{lt}");
        if (_filterLt != 0 && !ltOptions.Contains(_filterLt)) _filterLt = 0;
        _suppress = true;
        _seg.Options = options.ToArray();
        _seg.Width = Math.Max(120, Math.Min(420, options.Count * 88));
        _seg.SetSelectedIndexSilent(_filterLt == 0 ? 0 : options.IndexOf($"LT{_filterLt}"));
        _suppress = false;

        _lblSummary.Text = result == null
            ? "주문 파일을 고르면 변환 내역이 보여요."
            : $"총 {result.AllRows.Count}건 · 수량 {DisplayFormat.Number(result.TotalQuantity)} · 미등록 거래처 {result.UnmappedCustomerRowCount}건 · 검토 필요 {result.Issues.Count}건";
        ApplyFilter();
        PerformLayout();
    }

    private void ApplyFilter()
    {
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.ClearBadges();
        foreach (var r in _rows)
        {
            if (_filterLt != 0 && r.LtNo != _filterLt) continue;
            int idx = _grid.Rows.Add(r.Lt, r.Date, r.CustCode, r.CustName, r.ItemCode, r.ItemName, r.Qty, r.Spec,
                r.Taxable, r.Unit, r.Price, r.Note, r.SourceCustomer, "");
            if (r.BadgeText != null) _grid.SetBadge(idx, 13, r.BadgeText, r.BadgeKind);
        }
        _grid.ResumeLayout();
        _grid.ClearSelection();
        _grid.CurrentCell = null;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_seg is null || _grid is null || _lblSummary is null || Body.Width <= 0 || Body.Height <= 0) return;
        _seg.Bounds = new Rectangle(0, 0, _seg.Width, 48);
        int sx = _seg.Right + 16;
        _lblSummary.Bounds = new Rectangle(sx, 0, Math.Max(10, Body.Width - sx), 48);
        _grid.Bounds = new Rectangle(0, 60, Body.Width, Math.Max(20, Body.Height - 60));
    }
}
