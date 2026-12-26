using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>
/// 토스 스타일 데이터 그리드.
/// 헤더 grey50, 세로선 없음, 1px 가로 구분선만, 줄무늬 없음, 호버 grey50, 선택 행 blue50.
/// 상태 셀은 SetBadge로 pill 배지를 그린다.
/// </summary>
public sealed class TossGrid : DataGridView
{
    private int _hoverRow = -1;
    private readonly Dictionary<(int Row, int Col), (string Text, TossBadgeKind Kind)> _badges = new();

    public TossGrid()
    {
        DoubleBuffered = true;
        BorderStyle = BorderStyle.None;
        BackgroundColor = Theme.Canvas;
        EnableHeadersVisualStyles = false;
        GridColor = Theme.Divider;
        CellBorderStyle = DataGridViewCellBorderStyle.None;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        RowHeadersVisible = false;
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        AllowUserToOrderColumns = false;
        MultiSelect = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        ReadOnly = true;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight = 42;
        RowTemplate.Height = 46;
        ScrollBars = ScrollBars.Both;
        ShowCellToolTips = true;
        ShowCellErrors = false;
        ShowRowErrors = false;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

        ColumnHeadersDefaultCellStyle.BackColor = Theme.SurfaceSubtle;
        ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextMuted;
        ColumnHeadersDefaultCellStyle.Font = Theme.GridHeader;
        ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 12, 0);
        ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.SurfaceSubtle;
        ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.TextMuted;

        DefaultCellStyle.BackColor = Theme.Canvas;
        DefaultCellStyle.ForeColor = Theme.TextPrimary;
        DefaultCellStyle.Font = Theme.GridCell;
        DefaultCellStyle.SelectionBackColor = Theme.PrimaryWeak;
        DefaultCellStyle.SelectionForeColor = Theme.TextPrimary;
        DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        DefaultCellStyle.Padding = new Padding(12, 0, 12, 0);
        AlternatingRowsDefaultCellStyle.BackColor = Theme.Canvas;
        AlternatingRowsDefaultCellStyle.SelectionBackColor = Theme.PrimaryWeak;
    }

    public void ClearBadges() => _badges.Clear();

    /// <summary>헤더·셀 텍스트 좌우 여백. 열이 많은 표에서는 8로 줄여 쓴다.</summary>
    public int CellPaddingX { get; set; } = 12;

    public void SetBadge(int rowIndex, int columnIndex, string text, TossBadgeKind kind)
    {
        if (rowIndex < 0 || columnIndex < 0) return;
        _badges[(rowIndex, columnIndex)] = (text ?? "", kind);
    }

    public DataGridViewTextBoxColumn AddTextColumn(string name, string header, int width,
        bool right = false, bool center = false, bool readOnly = true, Color? foreground = null, Font? font = null)
    {
        var col = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = header,
            Width = width,
            MinimumWidth = Math.Min(width, 44),
            ReadOnly = readOnly,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
        };
        col.DefaultCellStyle.Alignment = right ? DataGridViewContentAlignment.MiddleRight
            : center ? DataGridViewContentAlignment.MiddleCenter
            : DataGridViewContentAlignment.MiddleLeft;
        if (foreground.HasValue) col.DefaultCellStyle.ForeColor = foreground.Value;
        if (font != null) col.DefaultCellStyle.Font = font;
        Columns.Add(col);
        return col;
    }

    protected override void OnCellMouseEnter(DataGridViewCellEventArgs e)
    {
        base.OnCellMouseEnter(e);
        if (e.RowIndex >= 0 && e.RowIndex != _hoverRow)
        {
            int old = _hoverRow;
            _hoverRow = e.RowIndex;
            if (old >= 0 && old < RowCount) InvalidateRow(old);
            InvalidateRow(_hoverRow);
        }
    }

    protected override void OnCellMouseLeave(DataGridViewCellEventArgs e)
    {
        base.OnCellMouseLeave(e);
        if (_hoverRow >= 0)
        {
            int old = _hoverRow;
            _hoverRow = -1;
            if (old >= 0 && old < RowCount) InvalidateRow(old);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverRow >= 0)
        {
            int old = _hoverRow;
            _hoverRow = -1;
            if (old >= 0 && old < RowCount) InvalidateRow(old);
        }
    }

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        if (e.Graphics == null || e.ColumnIndex < 0)
        {
            base.OnCellPainting(e);
            return;
        }
        var g = e.Graphics;
        var bounds = e.CellBounds;

        // ---------- header ----------
        if (e.RowIndex == -1)
        {
            using (var bg = new SolidBrush(Theme.SurfaceSubtle)) g.FillRectangle(bg, bounds);
            using (var line = new Pen(Theme.Divider, 1f)) g.DrawLine(line, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
            var col = Columns[e.ColumnIndex];
            string text = col.HeaderText ?? "";
            var align = col.HeaderCell.Style.Alignment;
            if (align == DataGridViewContentAlignment.NotSet) align = ColumnHeadersDefaultCellStyle.Alignment;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            flags |= align == DataGridViewContentAlignment.MiddleRight ? TextFormatFlags.Right
                : align == DataGridViewContentAlignment.MiddleCenter ? TextFormatFlags.HorizontalCenter
                : TextFormatFlags.Left;
            int padX = CellPaddingX;
            var tr = new Rectangle(bounds.X + padX, bounds.Y, Math.Max(0, bounds.Width - padX * 2), bounds.Height);
            TextRenderer.DrawText(g, text, Theme.GridHeader, tr, Theme.TextMuted, flags);
            e.Handled = true;
            return;
        }

        if (e.RowIndex < 0 || e.RowIndex >= RowCount)
        {
            base.OnCellPainting(e);
            return;
        }

        bool isEditingCurrent = IsCurrentCellInEditMode && CurrentCellAddress.X == e.ColumnIndex && CurrentCellAddress.Y == e.RowIndex;
        if (isEditingCurrent)
        {
            base.OnCellPainting(e);
            return;
        }

        var row = Rows[e.RowIndex];
        bool selected = row.Selected;
        Color bgColor = selected ? Theme.PrimaryWeak : e.RowIndex == _hoverRow ? Theme.SurfaceSubtle : Theme.Canvas;
        using (var b = new SolidBrush(bgColor)) g.FillRectangle(b, bounds);
        using (var line = new Pen(Theme.Divider, 1f)) g.DrawLine(line, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);

        if (Focused && Theme.KeyboardFocusVisible && CurrentCellAddress.X == e.ColumnIndex && CurrentCellAddress.Y == e.RowIndex)
        {
            using var fp = new Pen(Theme.Primary, 1.5f);
            g.DrawRectangle(fp, bounds.X + 1, bounds.Y + 1, bounds.Width - 3, bounds.Height - 3);
        }

        if (_badges.TryGetValue((e.RowIndex, e.ColumnIndex), out var badge) && badge.Text.Length > 0)
        {
            var align = Columns[e.ColumnIndex].DefaultCellStyle.Alignment;
            int w = TossBadge.Measure(badge.Text, 26, true, Theme.LabelSmall).Width;
            int bx = align == DataGridViewContentAlignment.MiddleCenter ? bounds.X + (bounds.Width - w) / 2 : bounds.X + CellPaddingX;
            TossBadge.Draw(g, badge.Text, badge.Kind, bx, bounds.Y + (bounds.Height - 26) / 2, 26, true, Theme.LabelSmall);
            e.Handled = true;
            return;
        }

        string val = row.Cells[e.ColumnIndex].Value?.ToString()?.Trim() ?? "";
        if (val.Length > 0)
        {
            var col = Columns[e.ColumnIndex];
            var align = col.DefaultCellStyle.Alignment;
            if (align == DataGridViewContentAlignment.NotSet) align = DataGridViewContentAlignment.MiddleLeft;
            Color fg = col.DefaultCellStyle.ForeColor.IsEmpty ? Theme.TextPrimary : col.DefaultCellStyle.ForeColor;
            Font font = col.DefaultCellStyle.Font ?? Theme.GridCell;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            flags |= align == DataGridViewContentAlignment.MiddleRight ? TextFormatFlags.Right
                : align == DataGridViewContentAlignment.MiddleCenter ? TextFormatFlags.HorizontalCenter
                : TextFormatFlags.Left;
            int padX = CellPaddingX;
            var tr = new Rectangle(bounds.X + padX, bounds.Y, Math.Max(0, bounds.Width - padX * 2), bounds.Height);
            TextRenderer.DrawText(g, val, font, tr, fg, flags);
        }
        e.Handled = true;
    }
}
