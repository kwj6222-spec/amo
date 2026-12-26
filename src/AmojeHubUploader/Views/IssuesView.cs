using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>보조 화면 — 검토 필요 항목(미등록 거래처 · 매핑 제외 · 미포함).</summary>
public sealed class IssuesView : SecondaryViewBase
{
    private readonly TossGrid _grid;
    private readonly Label _lblEmpty;

    public IssuesView() : base("검토가 필요한 항목")
    {
        _grid = new TossGrid { CellPaddingX = 6 };
        _grid.AddTextColumn("유형", "유형", 130);
        _grid.AddTextColumn("LT", "LT", 46, center: true);
        _grid.AddTextColumn("입고일", "입고일", 60);
        _grid.AddTextColumn("거래처코드", "거래처코드", 86);
        _grid.AddTextColumn("거래처명", "거래처명(원본)", 110);
        _grid.AddTextColumn("품목명", "품목명", 164);
        _grid.AddTextColumn("사유", "사유", 476);

        _lblEmpty = new Label
        {
            Text = "검토할 항목이 없어요", Font = Theme.SectionTitle, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas,
            AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Visible = false, UseMnemonic = false,
        };
        Body.Controls.AddRange(new Control[] { _grid, _lblEmpty });
    }

    public void Render(ConversionResult? result)
    {
        var issues = result?.Issues ?? new List<IssueRow>();
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.ClearBadges();
        foreach (var issue in issues)
        {
            int idx = _grid.Rows.Add(issue.Type, $"LT{issue.Lt}", issue.ReceiptDate.ToString("MM-dd"),
                issue.CustomerCode, issue.CustomerName, issue.ItemName, issue.Reason);
            _grid.SetBadge(idx, 0, issue.Type, issue.Type == "매핑 제외" ? TossBadgeKind.Danger : TossBadgeKind.Warning);
        }
        _grid.ResumeLayout();
        _grid.ClearSelection();
        _grid.CurrentCell = null;

        bool empty = issues.Count == 0;
        _grid.Visible = !empty;
        _lblEmpty.Visible = empty;

        if (result == null)
        {
            SetSubtitle("");
        }
        else
        {
            int unmapped = issues.Count(i => i.Type == "미등록 거래처");
            int excluded = issues.Count(i => i.Type == "매핑 제외");
            int uncovered = issues.Count(i => i.Type == "미포함");
            SetSubtitle($"미등록 거래처 {unmapped}건 · 매핑 제외 {excluded}건 · 미포함 {uncovered}건 · 원본 {result.SourceOrderCount}건 중 {result.CoveredSourceCount}건 포함");
        }
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_grid is null || _lblEmpty is null || Body.Width <= 0) return;
        _grid.Bounds = new Rectangle(0, 0, Body.Width, Body.Height);
        _lblEmpty.Bounds = new Rectangle(0, 0, Body.Width, Body.Height);
    }
}
