using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>화면 하단에 고정되는 액션 바. 좌측 보조 텍스트 버튼, 요약, 보조 칩, 우측 주 버튼 1개.</summary>
public sealed class TossBottomBar : Panel
{
    private readonly TossButton _btnLeft;
    private readonly Label _lblSummary;
    private readonly TossButton _btnExtra;
    private readonly TossButton _btnPrimary;

    public event Action? LeftClicked;
    public event Action? ExtraClicked;
    public event Action? PrimaryClicked;

    public void FocusPrimary() { if (_btnPrimary.Visible && _btnPrimary.Enabled) _btnPrimary.Focus(); }

    public TossBottomBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;

        _btnLeft = new TossButton
        {
            Text = "이전", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.TextSecondary,
            Size = new Size(88, 44), Visible = false, AccessibleName = "이전 단계로",
        };
        _lblSummary = new Label
        {
            AutoSize = false, BackColor = Theme.Canvas, Font = Theme.BodySmall, ForeColor = Theme.TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false,
        };
        _btnExtra = new TossButton
        {
            Text = "검토 필요", Variant = TossButtonVariant.Weak, Font = Theme.Label, Size = new Size(124, 44), Visible = false,
        };
        _btnPrimary = new TossButton
        {
            Text = "입고일 확인하기", Variant = TossButtonVariant.Primary, Font = Theme.CTA, Size = new Size(220, 54),
            LoadingText = "만드는 중…",
        };

        _btnLeft.Click += (_, _) => LeftClicked?.Invoke();
        _btnExtra.Click += (_, _) => ExtraClicked?.Invoke();
        _btnPrimary.Click += (_, _) => PrimaryClicked?.Invoke();

        Controls.AddRange(new Control[] { _btnLeft, _lblSummary, _btnExtra, _btnPrimary });
        Height = 80;
    }

    public void Configure(bool showLeft, string primaryText, bool primaryEnabled, string summary = "", Color? summaryColor = null,
        string? extraText = null, bool primaryLoading = false)
    {
        _btnLeft.Visible = showLeft;
        _btnExtra.Visible = !string.IsNullOrEmpty(extraText);
        if (_btnExtra.Visible)
        {
            _btnExtra.Text = extraText!;
            _btnExtra.Width = Math.Max(104, TextRenderer.MeasureText(extraText, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 38);
        }
        _lblSummary.Text = summary ?? "";
        _lblSummary.ForeColor = summaryColor ?? Theme.TextSecondary;
        _btnPrimary.Text = primaryText;
        _btnPrimary.Loading = primaryLoading;
        _btnPrimary.Enabled = primaryEnabled && !primaryLoading;
        _btnPrimary.AccessibleName = primaryText;
        int primaryW = Math.Max(200, TextRenderer.MeasureText(primaryText, Theme.CTA, Size.Empty, TextFormatFlags.NoPadding).Width + 56);
        if (_btnPrimary.Width != primaryW) _btnPrimary.Width = primaryW;
        PerformLayout();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Canvas);
        using var pen = new Pen(Theme.Border, 1f);
        g.DrawLine(pen, 0, 0, Width, 0);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_btnPrimary is null || _btnExtra is null || _btnLeft is null || _lblSummary is null) return;
        int contentW = Math.Min(Theme.MaxContentWidth, Math.Max(200, Width - Theme.PagePadding * 2));
        int left = (Width - contentW) / 2;

        int pw = _btnPrimary.Width;
        int ph = _btnPrimary.Height;
        int px = left + contentW - pw;
        int py = (Height - ph) / 2;
        _btnPrimary.Bounds = new Rectangle(px, py, pw, ph);

        int rightBoundary = px;
        if (_btnExtra.Visible)
        {
            int ew = _btnExtra.Width;
            _btnExtra.Bounds = new Rectangle(px - 10 - ew, (Height - 44) / 2, ew, 44);
            rightBoundary = px - 10 - ew;
        }

        int summaryX = left;
        if (_btnLeft.Visible)
        {
            _btnLeft.Bounds = new Rectangle(left, (Height - 44) / 2, 88, 44);
            summaryX = left + 96;
        }
        _lblSummary.Bounds = new Rectangle(summaryX, 1, Math.Max(10, rightBoundary - summaryX - 16), Height - 1);
    }
}
