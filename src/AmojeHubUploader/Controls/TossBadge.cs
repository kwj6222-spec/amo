using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>상태 배지: 색 점 + 텍스트를 함께 표시하는 pill.</summary>
public sealed class TossBadge : Control
{
    private string _text = "";
    private TossBadgeKind _kind = TossBadgeKind.Neutral;
    private bool _showDot = true;

    public TossBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        Font = Theme.LabelSmall;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
    }

    public string BadgeText
    {
        get => _text;
        set { _text = value ?? ""; UpdateSize(); AccessibleName = _text; Invalidate(); }
    }

    public TossBadgeKind Kind
    {
        get => _kind;
        set { _kind = value; Invalidate(); }
    }

    public bool ShowDot
    {
        get => _showDot;
        set { _showDot = value; UpdateSize(); Invalidate(); }
    }

    public void Set(string text, TossBadgeKind kind)
    {
        _text = text ?? "";
        _kind = kind;
        UpdateSize();
        AccessibleName = _text;
        Invalidate();
    }

    private void UpdateSize()
    {
        var s = Measure(_text, Height <= 0 ? 28 : Height, _showDot, Font);
        Size = new Size(s.Width, Height <= 0 ? 28 : Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_text.Length == 0) return;
        Draw(g, _text, _kind, 0, 0, Height, _showDot, Font);
    }

    public static Size Measure(string? text, int height = 28, bool showDot = true, Font? font = null)
    {
        font ??= Theme.LabelSmall;
        text ??= "";
        var size = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        int w = 10 + (showDot ? 12 : 0) + size.Width + 10;
        return new Size(w, height);
    }

    /// <summary>그래픽에 배지를 그리고 사용한 너비를 반환한다.</summary>
    public static int Draw(Graphics g, string text, TossBadgeKind kind, int x, int y, int height = 28, bool showDot = true, Font? font = null)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        font ??= Theme.LabelSmall;
        var colors = Theme.Badge(kind);
        var size = Measure(text, height, showDot, font);
        var rect = new RectangleF(x, y, size.Width, height);
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.FillRound(g, colors.Bg, rect, height / 2f);
        g.SmoothingMode = old;

        int contentX = x + 10;
        if (showDot)
        {
            float ds = 6f;
            using var dot = new SolidBrush(colors.Dot);
            g.FillEllipse(dot, contentX, y + (height - ds) / 2f, ds, ds);
            contentX += 12;
        }
        TextRenderer.DrawText(g, text, font, new Rectangle(contentX, y, size.Width - (contentX - x) - 6, height), colors.Fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return size.Width;
    }
}
