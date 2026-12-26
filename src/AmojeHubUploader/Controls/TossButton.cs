using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

public enum TossButtonVariant
{
    Primary,
    Weak,
    Neutral,
    Text,
    Danger,
    DangerText,
}

/// <summary>토스 스타일 버튼. 색·라운드·호버/누름/포커스/로딩 상태를 직접 그린다.</summary>
public sealed class TossButton : Control
{
    private TossButtonVariant _variant = TossButtonVariant.Weak;
    private bool _hover, _pressed, _loading;
    private Color? _textColor;
    private ContentAlignment _textAlign = ContentAlignment.MiddleCenter;

    public TossButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        Font = Theme.Label;
        ForeColor = Theme.TextSecondary;
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        Size = new Size(120, 48);
    }

    public TossButtonVariant Variant
    {
        get => _variant;
        set { _variant = value; Invalidate(); }
    }

    public string? LoadingText { get; set; } = "만드는 중…";

    public bool Loading
    {
        get => _loading;
        set { _loading = value; Invalidate(); }
    }

    public Color? TextColor
    {
        get => _textColor;
        set { _textColor = value; Invalidate(); }
    }

    public ContentAlignment TextAlign
    {
        get => _textAlign;
        set { _textAlign = value; Invalidate(); }
    }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => base.Text;
        set
        {
            base.Text = value ?? "";
            AccessibleName = base.Text;
            Invalidate();
        }
    }

    private bool Interactive => Enabled && !_loading;

    public void PerformClick()
    {
        if (Interactive) OnClick(EventArgs.Empty);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new TossButtonAccessibleObject(this);

    private sealed class TossButtonAccessibleObject : ControlAccessibleObject
    {
        private readonly TossButton _owner;
        public TossButtonAccessibleObject(TossButton owner) : base(owner) { _owner = owner; }
        public override AccessibleRole Role => AccessibleRole.PushButton;
        public override string? DefaultAction => "클릭";
        public override void DoDefaultAction() => _owner.PerformClick();
        public override AccessibleStates State
        {
            get
            {
                var s = base.State;
                if (!_owner.Enabled) s |= AccessibleStates.Unavailable;
                if (_owner.Focused) s |= AccessibleStates.Focused;
                return s;
            }
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled) { _hover = false; _pressed = false; }
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (Interactive) { _hover = true; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false; _pressed = false; Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Interactive) { _pressed = true; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressed = false; Invalidate();
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _pressed = false; _hover = false; Invalidate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Interactive) return;
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color bg, fg;
        bool hasBg = true;
        Color? customBorder = null;

        if (!Enabled)
        {
            if (_variant is TossButtonVariant.Text or TossButtonVariant.DangerText) { bg = Color.Empty; fg = Theme.TextDisabled; hasBg = false; }
            else { bg = Theme.SurfaceMuted; fg = Theme.TextDisabled; }
        }
        else
        {
            switch (_variant)
            {
                case TossButtonVariant.Primary:
                    bg = _pressed ? Theme.PrimaryPressed : _hover ? Theme.Blend(Theme.Primary, Color.Black, 0.06) : Theme.Primary;
                    fg = Color.White;
                    break;
                case TossButtonVariant.Weak:
                    bg = _pressed ? Theme.Blend(Theme.PrimaryWeak, Theme.Primary, 0.16) : _hover ? Theme.Blend(Theme.PrimaryWeak, Theme.Primary, 0.07) : Theme.PrimaryWeak;
                    fg = Theme.PrimaryText;
                    break;
                case TossButtonVariant.Neutral:
                    bg = _pressed ? Theme.Border : _hover ? Theme.Blend(Theme.SurfaceMuted, Color.Black, 0.05) : Theme.SurfaceMuted;
                    fg = _textColor ?? Theme.TextPrimary;
                    break;
                case TossButtonVariant.Danger:
                    bg = _pressed ? Theme.Blend(Theme.Danger, Color.Black, 0.14) : _hover ? Theme.Blend(Theme.Danger, Color.Black, 0.06) : Theme.Danger;
                    fg = Color.White;
                    break;
                case TossButtonVariant.DangerText:
                    bg = _pressed ? Theme.DangerWeak : _hover ? Theme.Blend(Theme.DangerWeak, Theme.Danger, 0.06) : Color.Empty;
                    fg = Theme.DangerText;
                    hasBg = !_pressed && !_hover ? false : true;
                    break;
                default: // Text
                    bg = _pressed ? Theme.Border : _hover ? Theme.SurfaceMuted : Color.Empty;
                    fg = _textColor ?? Theme.TextSecondary;
                    hasBg = _pressed || _hover;
                    break;
            }
        }

        bool focused = Focused && Enabled && Theme.KeyboardFocusVisible;
        var body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        if (focused) body = RectangleF.Inflate(body, -3f, -3f);

        float radius = _variant switch
        {
            TossButtonVariant.Text or TossButtonVariant.DangerText => 10f,
            TossButtonVariant.Neutral => Theme.RadiusInput,
            _ => Theme.RadiusButton,
        };

        if (hasBg) Theme.FillRound(g, bg, body, radius);
        if (customBorder.HasValue) Theme.DrawRound(g, customBorder.Value, body, radius, 1f);
        if (focused) Theme.DrawRound(g, Theme.Primary, new RectangleF(1f, 1f, Width - 2f, Height - 2f), radius + 2f, 2f);

        string text = _loading && !string.IsNullOrEmpty(LoadingText) ? LoadingText! : Text;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        Rectangle textRect;
        if (_textAlign == ContentAlignment.MiddleLeft)
        {
            flags |= TextFormatFlags.Left;
            textRect = new Rectangle((int)body.X + 16, (int)body.Y, (int)body.Width - 24, (int)body.Height);
        }
        else
        {
            flags |= TextFormatFlags.HorizontalCenter;
            textRect = new Rectangle((int)body.X + 4, (int)body.Y, (int)body.Width - 8, (int)body.Height);
        }
        TextRenderer.DrawText(g, text, Font, textRect, fg, flags);
    }
}
