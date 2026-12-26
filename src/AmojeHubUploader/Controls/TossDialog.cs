using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

public sealed class TossDialogButton
{
    public string Text { get; set; } = "확인";
    public TossButtonVariant Variant { get; set; } = TossButtonVariant.Primary;
    public bool IsDefault { get; set; }
    public bool IsCancel { get; set; }
}

public sealed class TossDialogOptions
{
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public IReadOnlyList<string> Lines { get; set; } = Array.Empty<string>();
    public string? Footer { get; set; }
    public List<TossDialogButton> Buttons { get; set; } = new();
}

/// <summary>
/// 인-폼 커스텀 다이얼로그(흰 카드 radius 24, 어두운 오버레이, 하단 우측 버튼).
/// MainForm이 ActiveDialog로 두고 키 입력(Esc/Enter/Tab)을 HandleKey로 전달한다.
/// </summary>
public sealed class TossDialogHost : Panel
{
    private const int Pad = 28;
    private const int GapButton = 8;

    private readonly TossDialogOptions _options;
    private readonly Action<string?> _onClose;
    private readonly Bitmap? _backdrop;
    private readonly Label _lblTitle;
    private readonly Label _lblMessage;
    private readonly Label _lblLines;
    private readonly Label _lblFooter;
    private readonly List<TossButton> _buttons = new();
    private readonly List<TossDialogButton> _buttonModels = new();
    private TossButton? _defaultButton;
    private TossButton? _cancelButton;
    private RectangleF _cardRect;
    private RectangleF _linesRect;
    private int _cardWidth;
    private bool _closed;

    public TossDialogHost(Form host, TossDialogOptions options, Action<string?> onClose)
    {
        _options = options;
        _onClose = onClose;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        BackColor = Theme.TextPrimary;
        AccessibleRole = AccessibleRole.Dialog;
        AccessibleName = options.Title;

        try
        {
            if (host.ClientSize.Width > 0 && host.ClientSize.Height > 0)
            {
                // Form.DrawToBitmap은 비클라이언트(타이틀 바)까지 그려 중복되므로,
                // 클라이언트 영역의 자식 컨트롤만 아래→위 순서로 합성해 배경을 만든다.
                using var bmp = new Bitmap(host.ClientSize.Width, host.ClientSize.Height);
                using (var bg = Graphics.FromImage(bmp)) bg.Clear(Theme.Canvas);
                // 배경 캡처에는 포커스 링이 찍히지 않게 잠시 숨긴다.
                bool kbFocus = Theme.KeyboardFocusVisible;
                Theme.KeyboardFocusVisible = false;
                try
                {
                    for (int i = host.Controls.Count - 1; i >= 0; i--)
                    {
                        var child = host.Controls[i];
                        if (!child.Visible || child.Width <= 0 || child.Height <= 0) continue;
                        using var cb = new Bitmap(child.Width, child.Height);
                        child.DrawToBitmap(cb, new Rectangle(0, 0, child.Width, child.Height));
                        using var cg = Graphics.FromImage(bmp);
                        cg.DrawImage(cb, child.Left, child.Top);
                    }
                }
                finally { Theme.KeyboardFocusVisible = kbFocus; }
                _backdrop = Darken(bmp);
            }
        }
        catch { _backdrop = null; }

        _lblTitle = new Label
        {
            Text = options.Title, Font = Theme.H2, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false,
        };
        _lblMessage = new Label
        {
            Text = options.Message, Font = Theme.BodySmall, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false,
        };
        _lblLines = new Label
        {
            Text = string.Join("\n", options.Lines), Font = Theme.LabelRegular, ForeColor = Theme.TextSecondary,
            BackColor = Theme.SurfaceSubtle, AutoSize = false, UseMnemonic = false,
            Padding = new Padding(14, 10, 14, 10),
        };
        _lblFooter = new Label
        {
            Text = options.Footer ?? "", Font = Theme.Caption, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false, AutoEllipsis = true,
        };

        Controls.AddRange(new Control[] { _lblTitle, _lblMessage, _lblLines, _lblFooter });

        var btns = options.Buttons.Count > 0
            ? options.Buttons
            : new List<TossDialogButton> { new() { Text = "확인", Variant = TossButtonVariant.Primary, IsDefault = true, IsCancel = true } };

        foreach (var b in btns)
        {
            var tb = new TossButton
            {
                Text = b.Text, Variant = b.Variant, Font = Theme.Label, Height = 48,
                Width = Math.Max(104, TextRenderer.MeasureText(b.Text, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 44),
                TabStop = true,
            };
            tb.Click += (_, _) => CloseWithButton(tb);
            Controls.Add(tb);
            _buttons.Add(tb);
            _buttonModels.Add(b);
            if (b.IsDefault) _defaultButton = tb;
            if (b.IsCancel) _cancelButton = tb;
        }
        _defaultButton ??= _buttons.LastOrDefault();
        _cancelButton ??= _buttons.FirstOrDefault(b => b != _defaultButton) ?? _buttons.FirstOrDefault();

        MouseDown += (_, e) =>
        {
            if (_closed) return;
            if (!_cardRect.Contains(e.Location)) CloseWithButton(_cancelButton);
        };
    }

    public void FocusDefault()
    {
        BeginInvoke(new Action(() =>
        {
            if (_closed) return;
            (_defaultButton ?? _buttons.FirstOrDefault())?.Focus();
        }));
    }

    public bool HandleKey(Keys keyData)
    {
        if (_closed) return true;
        var key = keyData & Keys.KeyCode;
        if (key == Keys.Escape)
        {
            CloseWithButton(_cancelButton);
            return true;
        }
        if (key == Keys.Enter)
        {
            // Tab 등으로 포커스가 옮겨간 버튼이 있으면 그 버튼을 실행하고, 없으면 기본 버튼을 실행한다.
            var focused = _buttons.FirstOrDefault(b => b.Focused || b.ContainsFocus);
            CloseWithButton(focused ?? _defaultButton);
            return true;
        }
        if (key == Keys.Tab)
        {
            int n = _buttons.Count;
            if (n > 0)
            {
                int idx = _buttons.FindIndex(b => b.Focused || b.ContainsFocus);
                int dir = (keyData & Keys.Shift) == Keys.Shift ? -1 : 1;
                int next = ((idx < 0 ? (dir > 0 ? -1 : 0) : idx) + dir + n) % n;
                _buttons[next].Focus();
            }
            return true;
        }
        return false;
    }

    private void CloseWithButton(TossButton? button)
    {
        if (_closed) return;
        _closed = true;
        int idx = button != null ? _buttons.IndexOf(button) : -1;
        _onClose(idx >= 0 && idx < _buttonModels.Count ? _buttonModels[idx].Text : null);
    }

    private static Bitmap Darken(Bitmap src)
    {
        var dst = new Bitmap(src.Width, src.Height);
        using var g = Graphics.FromImage(dst);
        var cm = new System.Drawing.Imaging.ColorMatrix(new[]
        {
            new float[] { 0.52f, 0, 0, 0, 0 },
            new float[] { 0, 0.52f, 0, 0, 0 },
            new float[] { 0, 0, 0.52f, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 },
            new float[] { 0.02f, 0.02f, 0.02f, 0, 1 },
        });
        using var attrs = new System.Drawing.Imaging.ImageAttributes();
        attrs.SetColorMatrix(cm);
        g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attrs);
        return dst;
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int innerW = _cardWidth - Pad * 2;
        if (innerW <= 0) return;

        int y = (int)_cardRect.Y + Pad;
        // positions computed in LayoutCard(); labels already positioned there.
    }

    private void LayoutCard()
    {
        int maxW = Math.Max(280, ClientSize.Width - 64);
        _cardWidth = Math.Min(_options.Lines.Count > 0 ? 560 : 480, maxW);
        int innerW = _cardWidth - Pad * 2;

        int titleH = string.IsNullOrEmpty(_options.Title) ? 0
            : Math.Max(28, TextRenderer.MeasureText(_options.Title, Theme.H2, new Size(innerW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height);
        int msgH = string.IsNullOrEmpty(_options.Message) ? 0
            : TextRenderer.MeasureText(_options.Message, Theme.BodySmall, new Size(innerW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 4;
        int linesH = 0;
        int linesTextH = 0;
        if (_options.Lines.Count > 0)
        {
            linesTextH = TextRenderer.MeasureText(string.Join("\n", _options.Lines), Theme.LabelRegular, new Size(innerW - 28, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 6;
            linesH = linesTextH + 20;
        }
        int footerH = string.IsNullOrEmpty(_options.Footer) ? 0 : 22;
        int buttonsH = 48;

        int totalH = Pad + titleH
            + (msgH > 0 ? 10 + msgH : 0)
            + (linesH > 0 ? 16 + linesH : 0)
            + (footerH > 0 ? 12 + footerH : 0)
            + 24 + buttonsH + Pad;

        float cx = (ClientSize.Width - _cardWidth) / 2f;
        float cy = Math.Max(16, (ClientSize.Height - totalH) / 2f);
        _cardRect = new RectangleF(cx, cy, _cardWidth, totalH);

        int x = (int)cx + Pad;
        int y = (int)cy + Pad;

        _lblTitle.Visible = titleH > 0;
        if (titleH > 0) { _lblTitle.Bounds = new Rectangle(x, y, innerW, titleH); y += titleH; }

        _lblMessage.Visible = msgH > 0;
        if (msgH > 0) { y += 10; _lblMessage.Bounds = new Rectangle(x, y, innerW, msgH); y += msgH; }

        _lblLines.Visible = linesH > 0;
        if (linesH > 0)
        {
            y += 16;
            _linesRect = new RectangleF(x, y, innerW, linesH);
            _lblLines.Bounds = new Rectangle(x, y, innerW, linesH);
            y += linesH;
        }

        _lblFooter.Visible = footerH > 0;
        if (footerH > 0) { y += 12; _lblFooter.Bounds = new Rectangle(x, y, innerW, footerH); y += footerH; }

        int btnY = (int)_cardRect.Bottom - Pad - buttonsH;
        int bx = (int)_cardRect.Right - Pad;
        for (int i = _buttons.Count - 1; i >= 0; i--)
        {
            var b = _buttons[i];
            bx -= b.Width;
            b.Bounds = new Rectangle(bx, btnY, b.Width, buttonsH);
            bx -= GapButton;
        }
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        LayoutCard();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (_backdrop != null)
            g.DrawImage(_backdrop, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        else
        {
            using var dim = new SolidBrush(Theme.Blend(Theme.TextPrimary, Theme.Canvas, 0.12));
            g.FillRectangle(dim, ClientRectangle);
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_cardRect.Width <= 0) return;

        // soft shadow
        for (int i = 3; i >= 1; i--)
        {
            var sr = RectangleF.Inflate(_cardRect, i * 3f, i * 3f);
            sr.Offset(0, i * 2f);
            Theme.FillRound(g, Color.FromArgb(14, 0, 0, 0), sr, Theme.RadiusDialog + i * 3f);
        }
        Theme.FillRound(g, Theme.Canvas, _cardRect, Theme.RadiusDialog);
        if (_options.Lines.Count > 0)
            Theme.FillRound(g, Theme.SurfaceSubtle, _linesRect, 14f);
    }

    public void LayoutNow()
    {
        LayoutCard();
        Invalidate();
    }
}
