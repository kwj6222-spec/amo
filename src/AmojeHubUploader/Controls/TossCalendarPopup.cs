using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>작업일 필드 아래에 뜨는 인-폼 달력 팝오버 (별도 Form을 만들지 않는다).</summary>
public sealed class TossCalendarPopup : Panel
{
    public TossCalendar Calendar { get; }

    public TossCalendarPopup()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;
        // 달력 셀에 "정기휴무" 같은 짧은 라벨이 잘리지 않도록 본문 달력과 같은 너비(592)를 확보한다.
        Size = new Size(620, 470);
        Padding = new Padding(14);

        Calendar = new TossCalendar { Dock = DockStyle.Fill };
        Controls.Add(Calendar);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (Width <= 0 || Height <= 0) return;
        using var path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), 18f);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.DrawRound(g, Theme.Border, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 18f, 1f);
    }
}
