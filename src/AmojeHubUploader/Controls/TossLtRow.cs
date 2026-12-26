using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

public sealed class LtRowModel
{
    public int Lt { get; set; }
    public bool Enabled { get; set; }
    public bool Active { get; set; }
    public string DateText { get; set; } = "";
    public string DateTooltip { get; set; } = "";
    public string InfoText { get; set; } = "";
    public bool ShowInfo { get; set; }
    public string StateText { get; set; } = "";
    public TossBadgeKind StateKind { get; set; } = TossBadgeKind.Neutral;
    public bool HasState { get; set; }
    public string RowTooltip { get; set; } = "";
    public string SwitchTooltip { get; set; } = "";
}

/// <summary>2단계 LT 행: [스위치] LTn · 상태 배지 / 큰 날짜 버튼 + 추출 건수·수량.</summary>
public sealed class TossLtRow : Panel
{
    private readonly Label _lblLt;
    private readonly Label _lblInfo;
    private readonly TossBadge _badge;
    private readonly TossButton _btnDate;
    private readonly ToolTip _tip = new() { AutoPopDelay = 9000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
    private bool _suppress;
    private bool _active;
    private bool _enabled = true;
    private bool _showInfo;

    public int Lt { get; }
    public TossSwitch Switch { get; }

    public event Action<int>? DateClicked;
    public event Action<int, bool>? SwitchChanged;

    public TossLtRow(int lt)
    {
        Lt = lt;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;

        Switch = new TossSwitch { Size = new Size(50, 30), AccessibleName = $"LT{lt} 사용" };
        Switch.CheckedChanged += (_, _) =>
        {
            if (_suppress) return;
            SwitchChanged?.Invoke(Lt, Switch.Checked);
        };

        _lblLt = new Label
        {
            Text = $"LT{lt}", Font = Theme.SectionTitle, AutoSize = true, BackColor = Theme.SurfaceSubtle,
            ForeColor = Theme.TextPrimary, UseMnemonic = false,
        };
        _badge = new TossBadge { Visible = false, BackColor = Theme.SurfaceSubtle };
        _btnDate = new TossButton
        {
            Text = "", Variant = TossButtonVariant.Neutral, Font = Theme.DateBig, TextAlign = ContentAlignment.MiddleLeft,
            Height = 48, Size = new Size(232, 48), AccessibleName = $"LT{lt} 입고일",
        };
        _btnDate.Click += (_, _) => DateClicked?.Invoke(Lt);

        _lblInfo = new Label
        {
            AutoSize = false, BackColor = Theme.SurfaceSubtle, Font = Theme.BodySmall, ForeColor = Theme.TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false,
        };

        Controls.AddRange(new Control[] { Switch, _lblLt, _badge, _btnDate, _lblInfo });
        Height = 100;
    }

    public void SetData(LtRowModel m)
    {
        _active = m.Active;
        _enabled = m.Enabled;
        _showInfo = m.ShowInfo && m.InfoText.Length > 0;

        _suppress = true;
        Switch.SetCheckedSilent(m.Enabled);
        _suppress = false;

        _lblLt.Text = $"LT{m.Lt}";
        if (m.HasState && m.StateText.Length > 0)
        {
            _badge.Set(m.StateText, m.StateKind);
            _badge.Visible = true;
        }
        else _badge.Visible = false;

        _btnDate.Text = m.DateText;
        _lblInfo.Text = m.InfoText;
        _lblInfo.Visible = _showInfo;

        _tip.SetToolTip(_btnDate, m.DateTooltip);
        _tip.SetToolTip(Switch, m.SwitchTooltip);
        _tip.SetToolTip(_lblLt, m.RowTooltip);
        _tip.SetToolTip(_lblInfo, m.RowTooltip);

        ApplyColors();
        PerformLayout();
        Invalidate();
    }

    private void ApplyColors()
    {
        Color rowBg = _active ? Theme.PrimaryWeak : Theme.SurfaceSubtle;
        BackColor = Theme.Canvas;
        Switch.BackColor = rowBg;
        _lblLt.BackColor = rowBg;
        _badge.BackColor = rowBg;
        _btnDate.BackColor = rowBg;
        _lblInfo.BackColor = rowBg;

        _lblLt.ForeColor = !_enabled ? Theme.TextMuted : _active ? Theme.PrimaryText : Theme.TextPrimary;
        _btnDate.TextColor = _enabled ? Theme.TextPrimary : Theme.TextSecondary;
        _lblInfo.ForeColor = Theme.TextSecondary;
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_btnDate is null || _lblLt is null || Switch is null || _badge is null || _lblInfo is null) return;
        int w = Width;
        Switch.Bounds = new Rectangle(14, 8, 50, 30);
        _lblLt.Location = new Point(74, 10);

        if (_badge.Visible)
        {
            _badge.Location = new Point(Math.Max(74 + _lblLt.Width + 8, w - 14 - _badge.Width), 9);
        }

        int dateW = _showInfo ? Math.Min(232, Math.Max(150, w - 28 - 150)) : w - 28;
        _btnDate.Bounds = new Rectangle(14, 42, Math.Max(100, dateW), 48);
        if (_showInfo)
        {
            int infoX = _btnDate.Right + 12;
            _lblInfo.Bounds = new Rectangle(infoX, 42, Math.Max(10, w - infoX - 14), 48);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Canvas);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
        Color bg = _active ? Theme.PrimaryWeak : Theme.SurfaceSubtle;
        Theme.FillRound(g, bg, rect, Theme.RadiusRow);
        if (_active) Theme.DrawRound(g, Theme.Primary, rect, Theme.RadiusRow, 1.5f);
    }
}
