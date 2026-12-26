using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>세그먼티드 컨트롤 (예: xls | xlsx, 전체 | LT1 | LT2 …).</summary>
public sealed class TossSegmentedControl : Control
{
    private string[] _options = Array.Empty<string>();
    private int _selectedIndex;
    private int _hoverIndex = -1;
    private RectangleF[] _segments = Array.Empty<RectangleF>();

    public event EventHandler? SelectedIndexChanged;

    public TossSegmentedControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        Height = 48;
        TabStop = true;
        Cursor = Cursors.Hand;
        Font = Theme.Label;
        AccessibleRole = AccessibleRole.Grouping;
    }

    public string[] Options
    {
        get => _options;
        set
        {
            _options = value ?? Array.Empty<string>();
            _segments = new RectangleF[_options.Length];
            if (_selectedIndex >= _options.Length) _selectedIndex = 0;
            AccessibleName = _options.Length > 0 ? "선택: " + string.Join(" / ", _options) : "";
            Invalidate();
        }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int v = _options.Length == 0 ? 0 : Math.Clamp(value, 0, _options.Length - 1);
            if (_selectedIndex == v) return;
            _selectedIndex = v;
            Invalidate();
        }
    }

    public void SetSelectedIndexSilent(int value)
    {
        int v = _options.Length == 0 ? 0 : Math.Clamp(value, 0, _options.Length - 1);
        if (_selectedIndex == v) return;
        _selectedIndex = v;
        Invalidate();
    }

    public string? SelectedOption => _options.Length > 0 && _selectedIndex >= 0 && _selectedIndex < _options.Length ? _options[_selectedIndex] : null;

    private void ComputeSegments()
    {
        if (_options.Length == 0) return;
        float pad = 4f;
        float segW = (Width - pad * 2f) / _options.Length;
        for (int i = 0; i < _options.Length; i++)
            _segments[i] = new RectangleF(pad + i * segW, pad, segW, Height - pad * 2f);
    }

    private int HitIndex(Point p)
    {
        for (int i = 0; i < _segments.Length; i++)
            if (_segments[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = HitIndex(e.Location);
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1) { _hoverIndex = -1; Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled) return;
        Focus();
        int idx = HitIndex(e.Location);
        if (idx >= 0 && idx != _selectedIndex)
        {
            _selectedIndex = idx;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled || _options.Length == 0) return;
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
        {
            e.Handled = true;
            int next = Math.Clamp(_selectedIndex + (e.KeyCode == Keys.Left ? -1 : 1), 0, _options.Length - 1);
            if (next != _selectedIndex)
            {
                _selectedIndex = next;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_options.Length == 0) return;
        ComputeSegments();

        Theme.FillRound(g, Theme.SurfaceMuted, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.RadiusInput);
        for (int i = 0; i < _options.Length; i++)
        {
            var seg = _segments[i];
            bool selected = i == _selectedIndex;
            if (selected)
            {
                var inner = RectangleF.Inflate(seg, -0.5f, -0.5f);
                Theme.FillRound(g, Theme.Canvas, inner, 11f);
                Theme.DrawRound(g, Theme.Border, inner, 11f, 1f);
            }
            Color fg = !Enabled ? Theme.TextDisabled : selected ? Theme.TextPrimary : i == _hoverIndex ? Theme.TextSecondary : Theme.TextMuted;
            TextRenderer.DrawText(g, _options[i], Font, Rectangle.Round(seg), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
        if (Focused && Enabled && Theme.KeyboardFocusVisible)
            Theme.DrawRound(g, Theme.Primary, new RectangleF(1f, 1f, Width - 2f, Height - 2f), Theme.RadiusInput, 2f);
    }
}
