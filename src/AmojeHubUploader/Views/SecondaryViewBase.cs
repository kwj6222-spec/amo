using AmojeHubUploader.App.Controls;

namespace AmojeHubUploader.App.Views;

/// <summary>보조 화면(미리보기·검토·매핑·품목 대조·로그) 공통 껍데기: 좌상단 ← 뒤로 + H1 + 본문.</summary>
public abstract class SecondaryViewBase : UserControl
{
    private readonly TossButton _btnBack;
    private readonly Label _lblTitle;
    private readonly Label _lblSubtitle;
    protected readonly Panel Body;

    public event Action? BackRequested;

    protected SecondaryViewBase(string title)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;
        Dock = DockStyle.Fill;

        _btnBack = new TossButton
        {
            Text = "← 뒤로", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.TextSecondary,
            Size = new Size(88, 36), AccessibleName = "뒤로 가기",
        };
        _btnBack.Click += (_, _) => BackRequested?.Invoke();

        _lblTitle = new Label { Text = title, Font = Theme.H1, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };
        _lblSubtitle = new Label
        {
            Font = Theme.BodySmall, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false,
            AutoEllipsis = true, UseMnemonic = false, Visible = false,
        };
        Body = new Panel { BackColor = Theme.Canvas };

        Controls.AddRange(new Control[] { _btnBack, _lblTitle, _lblSubtitle, Body });
    }

    protected void SetSubtitle(string? text)
    {
        text ??= "";
        if (_lblSubtitle.Text == text && _lblSubtitle.Visible == (text.Length > 0)) return;
        _lblSubtitle.Text = text;
        _lblSubtitle.Visible = text.Length > 0;
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int w = Math.Min(Theme.MaxContentWidth, Math.Max(200, Width - Theme.PagePadding * 2));
        int left = (Width - w) / 2;
        int top = 6;
        _btnBack.Bounds = new Rectangle(left - 8, top, 88, 36);
        _lblTitle.Bounds = new Rectangle(left, top + 38, w, 42);
        int y = top + 38 + 42 + 4;
        if (_lblSubtitle.Visible)
        {
            _lblSubtitle.Bounds = new Rectangle(left, y, w, 24);
            y += 30;
        }
        Body.Bounds = new Rectangle(left, y, w, Math.Max(20, Height - y - 16));
    }
}
