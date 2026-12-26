using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>상단 단계 표시기: 파일 → 입고일 → 만들기. 완료 단계/조건 충족 단계는 클릭해 이동할 수 있다.</summary>
public sealed class TossStepper : Control
{
    private string[] _steps = { "파일", "입고일", "만들기" };
    private int _currentStep;
    private int _maxReachableStep;
    private int _hoverIndex = -1;
    private int _focusIndex;
    private readonly RectangleF[] _hit = new RectangleF[3];

    public event Action<int>? StepClicked;

    public TossStepper()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        Height = 44;
        TabStop = true;
        Cursor = Cursors.Default;
        AccessibleRole = AccessibleRole.Grouping;
        AccessibleName = "진행 단계";
    }

    public int CurrentStep
    {
        get => _currentStep;
        set
        {
            _currentStep = Math.Clamp(value, 0, _steps.Length - 1);
            _focusIndex = _currentStep;
            Invalidate();
        }
    }

    public int MaxReachableStep
    {
        get => _maxReachableStep;
        set { _maxReachableStep = Math.Clamp(value, 0, _steps.Length - 1); Invalidate(); }
    }

    private bool IsClickable(int i) => i <= _maxReachableStep && i != _currentStep;

    private void ComputeLayout()
    {
        using var g = CreateGraphics();
        float total = 0;
        var widths = new float[_steps.Length];
        var labelWidths = new float[_steps.Length];
        for (int i = 0; i < _steps.Length; i++)
        {
            labelWidths[i] = TextRenderer.MeasureText(g, _steps[i], Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width;
            widths[i] = 26 + 8 + labelWidths[i];
            total += widths[i];
        }
        total += (_steps.Length - 1) * 52f;
        int contentW = Math.Min(Theme.MaxContentWidth, Math.Max(200, Width - Theme.PagePadding * 2));
        int left = (Width - contentW) / 2;
        float x = Math.Max(Theme.PagePadding, left);
        float cy = Height / 2f;
        for (int i = 0; i < _steps.Length; i++)
        {
            _hit[i] = new RectangleF(x - 4, cy - 18, widths[i] + 8, 36);
            x += widths[i] + 52f;
        }
    }

    private int HitIndex(Point p)
    {
        for (int i = 0; i < _hit.Length; i++)
            if (_hit[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        ComputeLayout();
        int idx = HitIndex(e.Location);
        int hover = idx >= 0 && IsClickable(idx) ? idx : -1;
        if (hover != _hoverIndex) { _hoverIndex = hover; Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1) { _hoverIndex = -1; Cursor = Cursors.Default; Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        ComputeLayout();
        int idx = HitIndex(e.Location);
        if (idx >= 0 && IsClickable(idx)) StepClicked?.Invoke(idx);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
        {
            e.Handled = true;
            int next = _focusIndex;
            for (int k = 0; k < _steps.Length; k++)
            {
                next = Math.Clamp(next + (e.KeyCode == Keys.Left ? -1 : 1), 0, _maxReachableStep);
                if (next >= 0) break;
            }
            if (next != _focusIndex) { _focusIndex = next; Invalidate(); }
        }
        else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            if (IsClickable(_focusIndex)) StepClicked?.Invoke(_focusIndex);
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); _focusIndex = _currentStep; Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); _hoverIndex = -1; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        ComputeLayout();

        float cy = Height / 2f;
        for (int i = 0; i < _steps.Length; i++)
        {
            var hit = _hit[i];
            float cx = hit.X + 4 + 13;
            bool done = i < _currentStep;
            bool current = i == _currentStep;
            bool clickable = IsClickable(i);
            bool hover = i == _hoverIndex;

            // connector
            if (i < _steps.Length - 1)
            {
                float x1 = cx + 13 + 10;
                float x2 = _hit[i + 1].X + 4 - 10;
                using var line = new Pen(i < _currentStep ? Theme.Primary : Theme.Border, 2f);
                g.DrawLine(line, x1, cy, x2, cy);
            }

            var circle = new RectangleF(cx - 13, cy - 13, 26, 26);
            Color circleBg, fg, labelColor;
            if (done)
            {
                circleBg = Theme.Primary;
                fg = Color.White;
                labelColor = hover ? Theme.PrimaryText : Theme.PrimaryText;
            }
            else if (current)
            {
                circleBg = Theme.Primary;
                fg = Color.White;
                labelColor = Theme.TextPrimary;
            }
            else
            {
                circleBg = Theme.SurfaceMuted;
                fg = Theme.TextDisabled;
                labelColor = Theme.TextDisabled;
            }
            Theme.FillRound(g, circleBg, circle, 13f);

            if (done)
            {
                using var pen = new Pen(fg, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 5.5f, cy + 0.5f),
                    new PointF(cx - 1.5f, cy + 4.5f),
                    new PointF(cx + 6f, cy - 4.5f),
                });
            }
            else
            {
                TextRenderer.DrawText(g, (i + 1).ToString(), Theme.StepNumber, Rectangle.Round(circle), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            var labelRect = new RectangleF(cx + 13 + 8, cy - 12, hit.Right - (cx + 13 + 8) - 4, 24);
            TextRenderer.DrawText(g, _steps[i], Theme.Label, Rectangle.Round(labelRect), labelColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            if (Focused && Theme.KeyboardFocusVisible && !current && i == _focusIndex && clickable)
                Theme.DrawRound(g, Theme.Primary, new RectangleF(hit.X, hit.Y, hit.Width, hit.Height), 10f, 2f);
        }
    }
}
