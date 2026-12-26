using System.Drawing.Drawing2D;
using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>보조 화면 — 거래처 매핑(인라인 편집, 자동 저장).</summary>
public sealed class MappingView : SecondaryViewBase
{
    private readonly TossGrid _grid;
    private readonly TossButton _btnAdd, _btnDelete, _btnReset, _btnImport, _btnExport;
    private readonly Label _lblRule;
    private readonly TossBadge _badgeSaved;
    private readonly ToolTip _tip = new() { AutoPopDelay = 6000, InitialDelay = 300, ShowAlways = true };
    private bool _suppress;

    /// <summary>(행 인덱스, 새 코드, 새 매출처명, 이전 코드)</summary>
    public event Action<int, string, string, string?>? MappingEdited;
    public event Action<string>? DeleteRequested;
    public event Action? ResetRequested;
    public event Action? ImportRequested;
    public event Action? ExportRequested;

    public MappingView() : base("거래처 매핑")
    {
        _grid = new TossGrid
        {
            ReadOnly = false,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
        };
        _grid.AddTextColumn("거래처코드", "거래처코드", 112, readOnly: false);
        _grid.AddTextColumn("매출처명", "매출처명(허브메카)", 500, readOnly: false);
        _grid.AddTextColumn("상태", "상태", 88, center: true);
        _grid.AddTextColumn("참고", "참고(아모제 사업장)", 300, foreground: Theme.TextMuted);
        _grid.CellValueChanged += GridOnCellValueChanged;
        _grid.EditingControlShowing += (_, e) =>
        {
            if (e.Control is TextBox tb)
            {
                tb.BorderStyle = BorderStyle.None;
                tb.BackColor = Theme.Canvas;
                tb.ForeColor = Theme.TextPrimary;
                tb.Font = Theme.GridCell;
            }
        };
        _grid.DataError += (_, e) => { e.ThrowException = false; };

        _btnAdd = MakeButton("행 추가", TossButtonVariant.Weak, Theme.PrimaryText);
        _btnDelete = MakeButton("선택 삭제", TossButtonVariant.DangerText, Theme.DangerText);
        _btnReset = MakeButton("기본값 복원", TossButtonVariant.Text, Theme.TextSecondary);
        _btnImport = MakeButton("불러오기", TossButtonVariant.Text, Theme.TextSecondary);
        _btnExport = MakeButton("내보내기", TossButtonVariant.Text, Theme.TextSecondary);
        _btnAdd.Click += (_, _) =>
        {
            int idx = _grid.Rows.Add("", "", "", "");
            _grid.ClearSelection();
            _grid.CurrentCell = _grid.Rows[idx].Cells[0];
            _grid.BeginEdit(true);
        };
        _btnDelete.Click += (_, _) =>
        {
            if (_grid.CurrentRow == null) return;
            var row = _grid.CurrentRow;
            string code = (row.Cells[0].Value?.ToString() ?? "").Trim();
            if (code.Length == 0)
            {
                if (!row.IsNewRow) _grid.Rows.Remove(row);
                return;
            }
            DeleteRequested?.Invoke(code);
        };
        _btnReset.Click += (_, _) => ResetRequested?.Invoke();
        _btnImport.Click += (_, _) => ImportRequested?.Invoke();
        _btnExport.Click += (_, _) => ExportRequested?.Invoke();

        _lblRule = new Label
        {
            Text = "매출처명이 '삭제'로 시작하면 업로드에서 빼요.", Font = Theme.Caption, ForeColor = Theme.TextMuted,
            BackColor = Theme.Canvas, AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
        };
        _badgeSaved = new TossBadge { Height = 26, BackColor = Theme.Canvas };
        _badgeSaved.Set("자동 저장됨", TossBadgeKind.Success);
        _tip.SetToolTip(_badgeSaved, "셀을 수정하면 바로 저장돼요.");
        _tip.SetToolTip(_btnAdd, "새 거래처 매핑을 추가해요.");
        _tip.SetToolTip(_btnDelete, "선택한 행의 매핑을 지워요.");
        _tip.SetToolTip(_btnReset, "기본 매핑으로 되돌려요. 수정한 내용은 사라져요.");

        Body.Controls.AddRange(new Control[] { _btnAdd, _btnDelete, _btnReset, _btnImport, _btnExport, _badgeSaved, _lblRule, _grid });
    }

    private static TossButton MakeButton(string text, TossButtonVariant variant, Color color)
    {
        var b = new TossButton { Text = text, Variant = variant, Font = Theme.Label, TextColor = color, Height = 36 };
        b.Width = Math.Max(64, TextRenderer.MeasureText(text, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 26);
        return b;
    }

    public void Reload(CustomerMapping mapping)
    {
        _suppress = true;
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.ClearBadges();
        foreach (var kv in mapping.Map.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            int idx = _grid.Rows.Add(kv.Key, kv.Value, "", mapping.GetReferenceName(kv.Key) ?? "");
            _grid.Rows[idx].Tag = kv.Key;
            _grid.Rows[idx].Cells[0].Style.ForeColor = Theme.TextPrimary;
            UpdateStateBadge(idx, kv.Value);
        }
        _grid.ResumeLayout();
        _grid.ClearSelection();
        _grid.CurrentCell = null;
        _suppress = false;
    }

    private void UpdateStateBadge(int rowIndex, string hubName)
    {
        bool deleted = (hubName ?? "").TrimStart().StartsWith("삭제", StringComparison.Ordinal);
        _grid.SetBadge(rowIndex, 2, deleted ? "제외" : "사용", deleted ? TossBadgeKind.Danger : TossBadgeKind.Success);
    }

    private void GridOnCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (_suppress || e.RowIndex < 0 || e.RowIndex >= _grid.RowCount || e.ColumnIndex < 0 || e.ColumnIndex > 1) return;
        var row = _grid.Rows[e.RowIndex];
        string code = (row.Cells[0].Value?.ToString() ?? "").Trim();
        string hub = (row.Cells[1].Value?.ToString() ?? "").Trim();
        string? oldCode = row.Tag as string;
        if (oldCode == null && code.Length == 0 && hub.Length == 0) return;

        MappingEdited?.Invoke(e.RowIndex, code, hub, oldCode);
        row.Tag = code.Length > 0 ? code : null;
        UpdateStateBadge(e.RowIndex, hub);
    }

    public void MarkSaved()
    {
        // 조용한 상태 표시: 자동 저장 배지가 이미 있다. (깜빡임 없이 상태만 유지)
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_grid is null || _btnAdd is null || _btnDelete is null || _btnReset is null || _btnImport is null || _btnExport is null || _badgeSaved is null || _lblRule is null || Body.Width <= 0) return;
        int x = 0;
        const int y = 0, h = 36;
        _btnAdd.Bounds = new Rectangle(x, y, _btnAdd.Width, h); x = _btnAdd.Right + 6;
        _btnDelete.Bounds = new Rectangle(x, y, _btnDelete.Width, h); x = _btnDelete.Right + 10;
        _btnReset.Bounds = new Rectangle(x, y, _btnReset.Width, h); x = _btnReset.Right + 2;
        _btnImport.Bounds = new Rectangle(x, y, _btnImport.Width, h); x = _btnImport.Right + 2;
        _btnExport.Bounds = new Rectangle(x, y, _btnExport.Width, h);
        _badgeSaved.Location = new Point(Math.Max(0, Body.Width - _badgeSaved.Width), 5);
        _lblRule.Bounds = new Rectangle(2, 44, Body.Width - 4, 20);
        _grid.Bounds = new Rectangle(0, 72, Body.Width, Math.Max(20, Body.Height - 72));
    }
}
