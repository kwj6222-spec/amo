using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>보조 화면 — 참고 품목리스트 대조(읽기 전용).</summary>
public sealed class ItemCheckView : SecondaryViewBase
{
    private readonly TossGrid _grid;
    private readonly Label _lblCaption;
    private readonly Label _lblEmpty;
    private readonly TossButton _btnPick;

    public event Action? PickItemListRequested;

    public ItemCheckView() : base("품목리스트 대조")
    {
        _grid = new TossGrid { CellPaddingX = 8 };
        _grid.AddTextColumn("상태", "상태", 102, center: true);
        _grid.AddTextColumn("공급처품목코드", "공급처품목코드", 116);
        _grid.AddTextColumn("아모제 품목명", "아모제 품목명", 202);
        _grid.AddTextColumn("건수", "건수", 52, right: true);
        _grid.AddTextColumn("수량", "수량", 60, right: true);
        _grid.AddTextColumn("허브메카 품목코드", "허브메카 품목코드", 134);
        _grid.AddTextColumn("허브메카 품목명", "허브메카 품목명", 200);
        _grid.AddTextColumn("유사도", "유사도", 64, right: true);
        _grid.AddTextColumn("허브메카 매출처(예)", "허브메카 매출처(예)", 144, foreground: Theme.TextMuted);

        _lblCaption = new Label
        {
            Text = "이름 유사는 자동 추정이에요.", Font = Theme.Caption, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas,
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Visible = false, UseMnemonic = false,
        };
        _lblEmpty = new Label
        {
            Text = "불러온 품목리스트가 없어요", Font = Theme.SectionTitle, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas,
            AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Visible = false, UseMnemonic = false,
        };
        _btnPick = new TossButton
        {
            Text = "품목리스트 고르기", Variant = TossButtonVariant.Weak, Font = Theme.Label, Size = new Size(164, 44),
            Visible = false, AccessibleName = "참고 품목리스트 고르기",
        };
        _btnPick.Click += (_, _) => PickItemListRequested?.Invoke();

        Body.Controls.AddRange(new Control[] { _grid, _lblCaption, _lblEmpty, _btnPick });
    }

    public void Render(string itemListPath, IReadOnlyList<HubItemRow> hubItems, IReadOnlyList<ItemComparisonRow> comparison)
    {
        bool has = !string.IsNullOrEmpty(itemListPath) && hubItems.Count > 0;
        _grid.Visible = has;
        _lblCaption.Visible = has && comparison.Count > 0;
        _lblEmpty.Visible = !has;
        _btnPick.Visible = !has;

        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.ClearBadges();
        if (has)
        {
            foreach (var c in comparison)
            {
                int idx = _grid.Rows.Add("", c.SupplierItemCode, c.SourceItemName, c.OrderCount,
                    DisplayFormat.Number(c.TotalQuantity), c.HubItemCode, c.HubItemName,
                    c.Similarity > 0 ? Math.Round(c.Similarity * 100) + "%" : "", c.HubCustomer);
                var (text, kind) = c.Status switch
                {
                    "코드 일치" => ("코드 일치", TossBadgeKind.Success),
                    "이름 일치" => ("이름 일치", TossBadgeKind.Blue),
                    "이름 유사" => ("이름 유사", TossBadgeKind.Warning),
                    _ => ("미확인", TossBadgeKind.Danger),
                };
                _grid.SetBadge(idx, 0, text, kind);
            }
            int code = comparison.Count(c => c.Status == "코드 일치");
            int name = comparison.Count(c => c.Status == "이름 일치");
            int similar = comparison.Count(c => c.Status == "이름 유사");
            int unknown = comparison.Count(c => c.Status == "미확인");
            SetSubtitle($"아모제 주문 품목 {comparison.Count}종 ↔ 허브메카 품목리스트 {hubItems.Count}행 · 코드 일치 {code} · 이름 일치 {name} · 이름 유사 {similar} · 미확인 {unknown}");
        }
        else
        {
            SetSubtitle("");
        }
        _grid.ResumeLayout();
        _grid.ClearSelection();
        _grid.CurrentCell = null;
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_grid is null || _lblCaption is null || _lblEmpty is null || _btnPick is null || Body.Width <= 0) return;
        _grid.Bounds = new Rectangle(0, 0, Body.Width, Math.Max(20, Body.Height - 26));
        _lblCaption.Bounds = new Rectangle(2, Math.Max(0, Body.Height - 22), Body.Width - 4, 20);
        _lblEmpty.Bounds = new Rectangle(0, Math.Max(0, Body.Height / 2 - 70), Body.Width, 30);
        _btnPick.Bounds = new Rectangle(Math.Max(0, (Body.Width - 164) / 2), Math.Max(0, Body.Height / 2 - 28), 164, 44);
    }
}
