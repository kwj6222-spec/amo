using System.Drawing.Drawing2D;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Controls;

/// <summary>
/// 토스 스타일 월간 달력.
/// - 입고일(LT)은 블루, 공휴일·휴무는 레드, 경매 마감·선마감은 오렌지, 경매 시작은 그린, 나머지는 그레이로 의미 단위 1색씩만 사용한다.
/// - 색 배지를 쌓지 않고 점 + 짧은 라벨로 표시하며, 자리가 부족하면 "+N"으로 접는다.
/// </summary>
public sealed class TossCalendar : Control
{
    private DateTime _displayMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private DateTime? _workDate;
    private List<SlotSelection> _slots = new();
    private HashSet<DateTime> _earlyClosing = new();
    private DateTime _focusDate = DateTime.Today;
    private DateTime _kbDate = DateTime.Today;

    private readonly RectangleF[,] _cells = new RectangleF[6, 7];
    private readonly DateTime[,] _dates = new DateTime[6, 7];
    private RectangleF _prevRect, _nextRect;
    private int _hoverR = -1, _hoverC = -1;
    private bool _hoverPrev, _hoverNext;
    private const int HeaderH = 34;
    private const int WeekdayH = 22;

    public event Action<DateTime>? DateClicked;
    public event Action<DateTime>? MonthChanged;

    public DateTime DisplayMonth => _displayMonth;

    public TossCalendar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        TabStop = true;
        MinimumSize = new Size(320, 320);
        AccessibleRole = AccessibleRole.Table;
        AccessibleName = "입고일 달력";
    }

    public void SetDisplayMonth(DateTime date)
    {
        var m = new DateTime(date.Year, date.Month, 1);
        if (m == _displayMonth) return;
        _displayMonth = m;
        Invalidate();
    }

    public void SetData(DateTime? workDate, IEnumerable<SlotSelection> slots, IEnumerable<DateTime> earlyClosing, DateTime focusDate)
    {
        _workDate = workDate?.Date;
        _slots = slots.Select(s => new SlotSelection { Lt = s.Lt, Enabled = s.Enabled, ReceiptDate = s.ReceiptDate.Date, ManuallySet = s.ManuallySet }).ToList();
        _earlyClosing = new HashSet<DateTime>(earlyClosing.Select(d => d.Date));
        _focusDate = focusDate.Date;
        _kbDate = focusDate.Date;
        Invalidate();
    }

    private static string ShortHolidayName(string name)
    {
        if (name.StartsWith("대체공휴일(") && name.EndsWith(")"))
            return "대체·" + name.Substring(6, name.Length - 7);
        return name switch
        {
            "기독탄신일" => "성탄절",
            "제9회 전국동시지방선거" => "지방선거",
            "제21대 대통령선거" => "대선",
            "국군의 날(임시공휴일)" => "국군의날",
            "제22대 국회의원선거" => "총선",
            _ => name,
        };
    }

    private void DrawNav(Graphics g, RectangleF rect, string glyph, bool hover)
    {
        if (hover) Theme.FillRound(g, Theme.SurfaceMuted, rect, 10f);
        TextRenderer.DrawText(g, glyph, Theme.NavGlyph, Rectangle.Round(rect), hover ? Theme.TextPrimary : Theme.TextSecondary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var clearBrush = new SolidBrush(BackColor)) g.FillRectangle(clearBrush, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        _prevRect = new RectangleF(Width - 88, 0, 36, HeaderH);
        _nextRect = new RectangleF(Width - 44, 0, 36, HeaderH);
        TextRenderer.DrawText(g, $"{_displayMonth:yyyy}년 {_displayMonth.Month}월", Theme.SectionTitle, new Rectangle(0, 0, 200, HeaderH),
            Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        DrawNav(g, _prevRect, "<", _hoverPrev);
        DrawNav(g, _nextRect, ">", _hoverNext);

        string[] weekdays = { "일", "월", "화", "수", "목", "금", "토" };
        float cellW = Width / 7f;
        for (int c = 0; c < 7; c++)
        {
            Color col = c == 0 ? Theme.DangerText : Theme.TextMuted;
            TextRenderer.DrawText(g, weekdays[c], Theme.LabelSmall, new Rectangle((int)(c * cellW), HeaderH, (int)cellW, WeekdayH), col,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        float gridTop = HeaderH + WeekdayH + 2f;
        float gridH = Height - gridTop - 1f;
        float cellH = gridH / 6f;
        var first = _displayMonth;
        int offset = (int)first.DayOfWeek;
        var start = first.AddDays(-offset);

        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                var rect = new RectangleF(c * cellW + 1.2f, gridTop + r * cellH + 1.2f, cellW - 2.4f, cellH - 2.4f);
                var date = start.AddDays(r * 7 + c);
                _cells[r, c] = rect;
                _dates[r, c] = date;
                bool inMonth = date.Year == _displayMonth.Year && date.Month == _displayMonth.Month;
                bool isFocus = date == _focusDate.Date;
                bool isKb = Focused && Theme.KeyboardFocusVisible && date == _kbDate.Date;
                bool isToday = date == DateTime.Today;
                bool isHover = inMonth && r == _hoverR && c == _hoverC;

                if (!inMonth)
                {
                    TextRenderer.DrawText(g, date.Day.ToString(), Theme.Day, new Point((int)rect.X + 8, (int)rect.Y + 1), Theme.TextDisabled,
                        TextFormatFlags.NoPadding);
                    continue;
                }

                Color bg = isFocus ? Theme.PrimaryWeak : isHover ? Theme.SurfaceMuted : BackColor;
                if (bg != BackColor) Theme.FillRound(g, bg, rect, 12f);
                if (isFocus) Theme.DrawRound(g, Theme.Primary, rect, 12f, 1.5f);
                else if (isKb) Theme.DrawRound(g, Theme.Primary, rect, 12f, 1.5f);

                var holiday = KoreanHolidayService.FindHoliday(date);
                bool sunday = date.DayOfWeek == DayOfWeek.Sunday;
                Color dayColor = (sunday || holiday != null) ? Theme.DangerText : isFocus ? Theme.PrimaryText : Theme.TextPrimary;
                TextRenderer.DrawText(g, date.Day.ToString(), Theme.Day, new Point((int)rect.X + 8, (int)rect.Y + 1), dayColor, TextFormatFlags.NoPadding);

                if (isToday)
                {
                    int dayW = TextRenderer.MeasureText(g, date.Day.ToString(), Theme.Day, Size.Empty, TextFormatFlags.NoPadding).Width;
                    using var dot = new SolidBrush(Theme.Primary);
                    g.FillEllipse(dot, rect.X + 8 + dayW + 4, rect.Y + 6.5f, 5f, 5f);
                }

                if (holiday != null)
                {
                    var hr = new Rectangle((int)rect.X + 26, (int)rect.Y + 3, (int)rect.Width - 32, 18);
                    TextRenderer.DrawText(g, ShortHolidayName(holiday.Name), Theme.MicroBold, hr, Theme.DangerText,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                }

                // ---- indicators: 점 + 짧은 라벨 ----
                var gi = GarakMarketService.GetDayInfo(date);
                var items = new List<(Color Dot, Color Text, string Label)>(6);
                var ltLabels = _slots.Where(s => s.Enabled && s.ReceiptDate.Date == date.Date).OrderBy(s => s.Lt).Select(s => $"LT{s.Lt}").ToList();
                if (ltLabels.Count > 0) items.Add((Theme.Primary, Theme.PrimaryText, string.Join("·", ltLabels)));
                if (gi.HasEnd) items.Add((Theme.Warning, Theme.WarningText, "경매마감"));
                if (_earlyClosing.Contains(date.Date)) items.Add((Theme.Warning, Theme.WarningText, "선마감"));
                if (gi.HasStart) items.Add((Theme.Success, Theme.SuccessText, "경매시작"));
                if (gi.IsSunday) items.Add((Theme.Danger, Theme.DangerText, "정기휴무"));
                if (gi.ClosedCategories.Count > 0) items.Add((Theme.Danger, Theme.DangerText, "가락휴무"));
                if (_workDate.HasValue && _workDate.Value.Date == date.Date) items.Add((Theme.TextMuted, Theme.TextMuted, "작업일"));
                if (items.Count == 0) continue;

                float startY = rect.Y + 19f;
                const float lineStep = 13f;
                int maxRows = Math.Max(1, (int)Math.Floor((rect.Bottom - 2f - startY) / lineStep));
                if (maxRows > 3) maxRows = 3;
                int rows = Math.Min(maxRows, items.Count);
                for (int k = 0; k < rows; k++)
                {
                    var (dotColor, textColor, label) = items[k];
                    float y = startY + k * lineStep;
                    using var db = new SolidBrush(dotColor);
                    g.FillEllipse(db, rect.X + 9f, y + 5.5f, 5f, 5f);
                    string text = label;
                    int textW = (int)(rect.Width - 23f);
                    if (k == rows - 1 && items.Count > rows)
                    {
                        // "+N"을 붙이면 라벨이 잘리는 경우엔 라벨만 온전히 보여준다.
                        string withMore = label + $" +{items.Count - rows}";
                        int need = TextRenderer.MeasureText(g, withMore, Theme.Micro, Size.Empty, TextFormatFlags.NoPadding).Width;
                        if (need <= textW) text = withMore;
                    }
                    var tr = new Rectangle((int)(rect.X + 18f), (int)y - 1, textW, 15);
                    TextRenderer.DrawText(g, text, Theme.Micro, tr, textColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                }
            }
        }
    }

    private bool FindCell(Point p, out int r, out int c)
    {
        for (r = 0; r < 6; r++)
            for (c = 0; c < 7; c++)
                if (_cells[r, c].Contains(p)) return true;
        r = c = -1;
        return false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hp = _prevRect.Contains(e.Location), hn = _nextRect.Contains(e.Location);
        int nr = -1, nc = -1;
        if (FindCell(e.Location, out int r, out int c)) { nr = r; nc = c; }
        if (hp != _hoverPrev || hn != _hoverNext || nr != _hoverR || nc != _hoverC)
        {
            _hoverPrev = hp; _hoverNext = hn; _hoverR = nr; _hoverC = nc;
            Cursor = (hp || hn || nr >= 0) ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverPrev || _hoverNext || _hoverR != -1)
        {
            _hoverPrev = _hoverNext = false; _hoverR = _hoverC = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        if (_prevRect.Contains(e.Location)) { ChangeMonth(-1); return; }
        if (_nextRect.Contains(e.Location)) { ChangeMonth(1); return; }
        if (FindCell(e.Location, out int r, out int c))
        {
            var date = _dates[r, c];
            _kbDate = date;
            DateClicked?.Invoke(date);
        }
    }

    private void ChangeMonth(int delta)
    {
        _displayMonth = _displayMonth.AddMonths(delta);
        _hoverR = _hoverC = -1;
        MonthChanged?.Invoke(_displayMonth);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int days = 0, months = 0;
        switch (e.KeyCode)
        {
            case Keys.Left: days = -1; break;
            case Keys.Right: days = 1; break;
            case Keys.Up: days = -7; break;
            case Keys.Down: days = 7; break;
            case Keys.PageUp: months = -1; break;
            case Keys.PageDown: months = 1; break;
            case Keys.Enter:
            case Keys.Space:
                e.Handled = true;
                DateClicked?.Invoke(_kbDate);
                return;
            default:
                return;
        }
        e.Handled = true;
        if (months != 0)
        {
            var target = _kbDate.AddMonths(months);
            _kbDate = new DateTime(target.Year, target.Month, Math.Min(_kbDate.Day, DateTime.DaysInMonth(target.Year, target.Month)));
        }
        else
        {
            _kbDate = _kbDate.AddDays(days);
        }
        var m = new DateTime(_kbDate.Year, _kbDate.Month, 1);
        if (m != _displayMonth)
        {
            _displayMonth = m;
            MonthChanged?.Invoke(_displayMonth);
        }
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); _kbDate = _focusDate; Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

/// <summary>달력 범례: 실제로 쓰는 의미 색만 작게 표시.</summary>
public sealed class TossCalendarLegend : Control
{
    private static readonly (string Text, Color Dot, bool Ring)[] Items =
    {
        ("공휴일·휴무", Theme.Danger, false),
        ("경매마감·선마감", Theme.Warning, false),
        ("경매시작", Theme.Success, false),
        ("입고일", Theme.Primary, false),
        ("작업일", Theme.TextMuted, false),
        ("오늘", Theme.Primary, true),
    };

    public TossCalendarLegend()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        Height = 22;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = "달력 범례";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = 2, y = (Height - 12) / 2f;
        foreach (var (text, color, ring) in Items)
        {
            var dotRect = new RectangleF(x, y + 3f, 6f, 6f);
            if (ring)
            {
                using var pen = new Pen(color, 1.5f);
                g.DrawEllipse(pen, dotRect);
                using var fill = new SolidBrush(color);
                g.FillEllipse(fill, x + 1.8f, y + 4.8f, 2.4f, 2.4f);
            }
            else
            {
                using var b = new SolidBrush(color);
                g.FillEllipse(b, dotRect);
            }
            int tw = TextRenderer.MeasureText(g, text, Theme.Micro, Size.Empty, TextFormatFlags.NoPadding).Width;
            if (x + 10 + tw > Width - 2) break;
            TextRenderer.DrawText(g, text, Theme.Micro, new Point((int)(x + 10), (int)((Height - 15) / 2f)), Theme.TextMuted, TextFormatFlags.NoPadding);
            x += 10 + tw + 12;
        }
    }
}
