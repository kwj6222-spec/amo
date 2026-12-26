using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>상단 흰 헤더(≤64px): 좌측 앱 이름, 우측 텍스트 버튼(거래처 매핑 · 품목 대조 · 작업 로그).</summary>
public sealed class AppHeader : Panel
{
    private readonly Label _lblApp;
    private readonly TossButton _btnMapping;
    private readonly TossButton _btnItems;
    private readonly TossButton _btnLog;
    private readonly TossButton _btnPurchase;

    public event Action? MappingRequested;
    public event Action? ItemsRequested;
    public event Action? LogRequested;
    public event Action? PurchaseRequested;

    public AppHeader()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;

        _lblApp = new Label
        {
            Text = "아모제 주문 변환", Font = Theme.BodyBold, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas,
            AutoSize = true, UseMnemonic = false,
        };
        _btnPurchase = MakeLink("매입 업로드", 100);
        _btnMapping = MakeLink("거래처 매핑", 92);
        _btnItems = MakeLink("품목 대조", 82);
        _btnLog = MakeLink("작업 로그", 82);
        _btnPurchase.Click += (_, _) => PurchaseRequested?.Invoke();
        _btnMapping.Click += (_, _) => MappingRequested?.Invoke();
        _btnItems.Click += (_, _) => ItemsRequested?.Invoke();
        _btnLog.Click += (_, _) => LogRequested?.Invoke();

        Controls.AddRange(new Control[] { _lblApp, _btnPurchase, _btnMapping, _btnItems, _btnLog });
        Height = 56;
    }

    private static TossButton MakeLink(string text, int width) => new()
    {
        Text = text, Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.TextSecondary,
        Size = new Size(Math.Max(width, TextRenderer.MeasureText(text, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 26), 36),
        AccessibleName = text,
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Canvas);
        using var pen = new Pen(Theme.Border, 1f);
        g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_btnLog is null || _btnMapping is null || _btnItems is null || _btnPurchase is null || _lblApp is null) return;
        int contentW = Math.Min(Theme.MaxContentWidth, Math.Max(200, Width - Theme.PagePadding * 2));
        int left = (Width - contentW) / 2;
        _lblApp.Location = new Point(left, (Height - _lblApp.Height) / 2);

        int right = left + contentW;
        int y = (Height - 36) / 2;
        _btnLog.Location = new Point(right - _btnLog.Width, y);
        _btnItems.Location = new Point(_btnLog.Left - 2 - _btnItems.Width, y);
        _btnMapping.Location = new Point(_btnItems.Left - 2 - _btnMapping.Width, y);
        _btnPurchase.Location = new Point(_btnMapping.Left - 2 - _btnPurchase.Width, y);
    }
}
