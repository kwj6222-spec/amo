using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>
/// 2단계 — 입고일 확인. 좌측 달력은 항상 "현재 활성 LT의 입고일"을 바꾸고, 우측 LT 목록에서 활성 LT를 고른다.
/// </summary>
public sealed class StepReceiptDatesView : UserControl
{
    private readonly ToolTip _tip = new() { AutoPopDelay = 10000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
    private readonly Panel _scroll;
    private readonly Panel _canvas;
    private readonly Label _lblH1;
    private readonly RoundedPanel _calPanel;
    private readonly Label _dot;
    private readonly Label _lblActive;
    private readonly TossButton _btnEarlyClose;
    private readonly TossCalendar _calendar;
    private readonly TossCalendarLegend _legend;
    private readonly RoundedPanel _infoStrip;
    private readonly Label _lblDetail1;
    private readonly Label _lblDetail2;
    private readonly Panel _ltPanel;
    private readonly TossButton _btnAuto;
    private readonly TossButton _btnFit;
    private readonly TossLtRow[] _rows = new TossLtRow[4];

    private bool _inLayout;
    private bool _stacked;
    private int _lastHostW = -1, _lastHostH = -1;

    public event Action<int>? LtDateClicked;
    public event Action<int, bool>? LtSwitchChanged;
    public event Action<DateTime>? CalendarDateClicked;
    public event Action<DateTime>? CalendarMonthChanged;
    public event Action? AutoCalcRequested;
    public event Action? FitDataRequested;
    public event Action? EarlyCloseToggleRequested;

    public TossCalendar Calendar => _calendar;
    public DateTime CalendarMonth => _calendar.DisplayMonth;

    public StepReceiptDatesView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;
        Dock = DockStyle.Fill;

        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Canvas };
        _canvas = new Panel { Location = new Point(0, 0), BackColor = Theme.Canvas };
        _canvas.Controls.Add(_lblH1 = new Label { Text = "입고일을 확인해 주세요", Font = Theme.H1, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false });

        _calPanel = new RoundedPanel { BackColor = Theme.SurfaceSubtle, Radius = Theme.RadiusPanel };
        _dot = new Label { Text = "●", Font = Theme.Micro, ForeColor = Theme.Primary, BackColor = Theme.SurfaceSubtle, AutoSize = true, UseMnemonic = false };
        _lblActive = new Label { Font = Theme.Label, ForeColor = Theme.PrimaryText, BackColor = Theme.SurfaceSubtle, AutoSize = true, UseMnemonic = false };
        _btnEarlyClose = new TossButton
        {
            Text = "선마감 지정", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.PrimaryText,
            Height = 32, Width = 100, BackColor = Theme.SurfaceSubtle,
        };
        _calendar = new TossCalendar { BackColor = Theme.SurfaceSubtle };
        _legend = new TossCalendarLegend { BackColor = Theme.SurfaceSubtle };
        _infoStrip = new RoundedPanel { BackColor = Theme.Canvas, Radius = 12 };
        _lblDetail1 = new Label { Font = Theme.Label, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas, AutoSize = false, AutoEllipsis = true, UseMnemonic = false };
        _lblDetail2 = new Label { Font = Theme.Caption, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false, AutoEllipsis = true, UseMnemonic = false };
        _infoStrip.Controls.Add(_lblDetail1);
        _infoStrip.Controls.Add(_lblDetail2);

        _calPanel.Controls.AddRange(new Control[] { _dot, _lblActive, _btnEarlyClose, _calendar, _legend, _infoStrip });

        _ltPanel = new Panel { BackColor = Theme.Canvas };
        _btnAuto = new TossButton
        {
            Text = "자동 계산으로 되돌리기", Variant = TossButtonVariant.Text, Font = Theme.Label,
            TextColor = Theme.TextSecondary, Height = 34,
        };
        _btnAuto.Width = TextRenderer.MeasureText(_btnAuto.Text, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 24;
        _btnFit = new TossButton
        {
            Text = "데이터 입고일에 맞추기", Variant = TossButtonVariant.Text, Font = Theme.Label,
            TextColor = Theme.TextSecondary, Height = 34,
        };
        _btnFit.Width = TextRenderer.MeasureText(_btnFit.Text, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 24;
        _tip.SetToolTip(_btnAuto, "작업일 기준 자동 계산일(D-1~D-4)로 되돌려요.\n일요일·공휴일만 빼고 계산해요.");
        _tip.SetToolTip(_btnFit, "실제 주문 데이터가 있는 입고일로 맞춰요.");

        _ltPanel.Controls.Add(_btnAuto);
        _ltPanel.Controls.Add(_btnFit);
        for (int i = 0; i < 4; i++)
        {
            int lt = i + 1;
            var row = new TossLtRow(lt);
            row.DateClicked += l => LtDateClicked?.Invoke(l);
            row.SwitchChanged += (l, on) => LtSwitchChanged?.Invoke(l, on);
            _rows[i] = row;
            _ltPanel.Controls.Add(row);
        }

        _canvas.Controls.Add(_calPanel);
        _canvas.Controls.Add(_ltPanel);
        _scroll.Controls.Add(_canvas);
        Controls.Add(_scroll);

        _btnEarlyClose.Click += (_, _) => EarlyCloseToggleRequested?.Invoke();
        _btnAuto.Click += (_, _) => AutoCalcRequested?.Invoke();
        _btnFit.Click += (_, _) => FitDataRequested?.Invoke();
        _calendar.DateClicked += d => CalendarDateClicked?.Invoke(d);
        _calendar.MonthChanged += m => CalendarMonthChanged?.Invoke(m);
        _scroll.ClientSizeChanged += (_, _) =>
        {
            if (_scroll.ClientSize.Width != _lastHostW || _scroll.ClientSize.Height != _lastHostH)
                UpdateLayout();
        };
    }

    public void ShowCalendarMonth(DateTime date) => _calendar.SetDisplayMonth(date);

    public void Render(IReadOnlyList<LtRowModel> rows, bool focusDateIsEarlyClose, DateTime? workDate,
        IReadOnlyList<SlotSelection> slots, IEnumerable<DateTime> earlyClosing, DateTime focusDate,
        string activeText, string detail1, string detail2, string detailTip)
    {
        for (int i = 0; i < 4; i++)
        {
            if (i < rows.Count) { _rows[i].SetData(rows[i]); _rows[i].Visible = true; }
            else _rows[i].Visible = false;
        }
        _lblActive.Text = activeText;
        _btnEarlyClose.Text = focusDateIsEarlyClose ? "선마감 해제" : "선마감 지정";
        _btnEarlyClose.TextColor = focusDateIsEarlyClose ? Theme.DangerText : Theme.PrimaryText;
        _btnEarlyClose.Width = TextRenderer.MeasureText(_btnEarlyClose.Text, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 28;
        _tip.SetToolTip(_btnEarlyClose, focusDateIsEarlyClose
            ? "이 날짜의 선마감 지정을 해제해요."
            : "이 날짜를 사용자 지정 선마감일로 표시해요.");
        _calendar.SetData(workDate, slots, earlyClosing, focusDate);
        _lblDetail1.Text = detail1;
        _lblDetail2.Text = detail2;
        _tip.SetToolTip(_lblDetail1, detailTip);
        _tip.SetToolTip(_lblDetail2, detailTip);
        _tip.SetToolTip(_infoStrip, detailTip);
        UpdateLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        UpdateLayout();
    }

    private void UpdateLayout()
    {
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            int hostW = _scroll.ClientSize.Width, hostH = _scroll.ClientSize.Height;
            if (hostW <= 0 || hostH <= 0) return;
            _lastHostW = hostW; _lastHostH = hostH;

            int top = 4, h1H = 40, gap = 6, bodyMinH = 464;
            bool stacked = hostW - 80 < 980;
            int desiredH = stacked
                ? top + h1H + gap + 520 + 16 + 464 + 8
                : top + h1H + gap + Math.Max(bodyMinH, hostH - top - h1H - gap - 6) + 6;
            bool needScroll = desiredH > hostH;
            int canvasW = hostW - (needScroll ? SystemInformation.VerticalScrollBarWidth : 0);
            int contentW = Math.Min(Theme.MaxContentWidth, Math.Max(600, canvasW - Theme.PagePadding * 2));
            int left = (canvasW - contentW) / 2;
            stacked = contentW < 980;
            desiredH = stacked
                ? top + h1H + gap + 520 + 16 + 464 + 8
                : top + h1H + gap + Math.Max(bodyMinH, hostH - top - h1H - gap - 6) + 6;
            _stacked = stacked;

            _canvas.SuspendLayout();
            _canvas.Size = new Size(canvasW, Math.Max(desiredH, hostH));
            _scroll.AutoScrollMinSize = new Size(0, desiredH);
            _lblH1.Bounds = new Rectangle(left, top, contentW, h1H);
            int bodyTop = top + h1H + gap;

            if (!stacked)
            {
                int bodyH = Math.Max(bodyMinH, hostH - bodyTop - 6);
                int leftW = (int)((contentW - 24) * 0.57f);
                int rightW = contentW - leftW - 24;
                _calPanel.Bounds = new Rectangle(left, bodyTop, leftW, bodyH);
                _ltPanel.Bounds = new Rectangle(left + leftW + 24, bodyTop, rightW, bodyH);
            }
            else
            {
                _calPanel.Bounds = new Rectangle(left, bodyTop, contentW, 520);
                _ltPanel.Bounds = new Rectangle(left, bodyTop + 520 + 16, contentW, 464);
            }
            LayoutCalendarPanel();
            LayoutLtPanel();
            _canvas.ResumeLayout();
        }
        finally { _inLayout = false; }
    }

    private void LayoutCalendarPanel()
    {
        int w = _calPanel.Width, h = _calPanel.Height;
        if (w <= 0 || h <= 0) return;
        const int pad = 16;
        int innerX = pad, innerW = w - pad * 2;

        _dot.Location = new Point(innerX + 2, 14);
        _lblActive.Location = new Point(_dot.Right + 5, 10);
        _btnEarlyClose.Bounds = new Rectangle(w - pad - _btnEarlyClose.Width, 7, _btnEarlyClose.Width, 32);

        int calY = 38;
        int infoH = 48, legendH = 18, bottomPad = 12;
        int infoY = h - bottomPad - infoH;
        int legendY = infoY - 2 - legendH;
        int calH = Math.Max(180, legendY - 2 - calY);
        _calendar.Bounds = new Rectangle(innerX, calY, innerW, calH);
        _legend.Bounds = new Rectangle(innerX, legendY, innerW, legendH);
        _infoStrip.Bounds = new Rectangle(innerX, infoY, innerW, infoH);
        _lblDetail1.Bounds = new Rectangle(14, 6, innerW - 28, 20);
        _lblDetail2.Bounds = new Rectangle(14, 25, innerW - 28, 18);
    }

    private void LayoutLtPanel()
    {
        int w = _ltPanel.Width;
        if (w <= 0) return;
        _btnAuto.Location = new Point(0, 2);
        _btnFit.Location = new Point(_btnAuto.Right + 6, 2);
        int y = 40;
        for (int i = 0; i < _rows.Length; i++)
        {
            if (!_rows[i].Visible) continue;
            _rows[i].Bounds = new Rectangle(0, y, w, 100);
            y += 100 + 8;
        }
    }
}
