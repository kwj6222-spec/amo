using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>토스 스타일 스위치. 150ms 트랙/썸 전환, 스페이스로 토글.</summary>
public sealed class TossSwitch : Control
{
    private bool _checked;
    private float _progress;
    private readonly System.Windows.Forms.Timer _timer;
    private bool _hover;

    public event EventHandler? CheckedChanged;

    public TossSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;
        Size = new Size(50, 30);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.CheckButton;
        _timer = new System.Windows.Forms.Timer { Interval = 15 };
        _timer.Tick += (_, _) =>
        {
            float target = _checked ? 1f : 0f;
            float step = 15f / 150f;
            if (_progress < target) _progress = Math.Min(target, _progress + step);
            else if (_progress > target) _progress = Math.Max(target, _progress - step);
            if (Math.Abs(_progress - target) < 0.001f) _timer.Stop();
            Invalidate();
        };
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            _timer.Start();
            Invalidate();
        }
    }

    /// <summary>이벤트 없이 상태만 맞춘다 (렌더링용).</summary>
    public void SetCheckedSilent(bool value)
    {
        if (_checked == value) return;
        _checked = value;
        _timer.Stop();
        _progress = value ? 1f : 0f;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (Enabled) { _hover = true; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            Toggle();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled) return;
        if (e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            Toggle();
        }
    }

    private void Toggle()
    {
        Checked = !Checked;
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float h = Math.Min(Height - 4, 30f);
        float w = Math.Min(Width - 2, 50f);
        var track = new RectangleF((Width - w) / 2f, (Height - h) / 2f, w, h);

        Color trackColor;
        if (!Enabled) trackColor = _checked ? Theme.Blend(Theme.Primary, Theme.Canvas, 0.55) : Theme.Border;
        else trackColor = _checked ? Theme.Primary : _hover ? Theme.Blend(Theme.Grey300, Color.Black, 0.08) : Theme.Grey300;
        Theme.FillRound(g, trackColor, track, h / 2f);

        float thumb = h - 6f;
        float travel = w - 6f - thumb;
        float tx = track.X + 3f + travel * _progress;
        float ty = track.Y + 3f;
        using (var shadow = new SolidBrush(Color.FromArgb(26, 0, 0, 0)))
            g.FillEllipse(shadow, tx, ty + 1f, thumb, thumb);
        using (var brush = new SolidBrush(Color.White))
            g.FillEllipse(brush, tx, ty, thumb, thumb);

        if (Focused && Enabled && Theme.KeyboardFocusVisible)
            Theme.DrawRound(g, Theme.Primary, new RectangleF(1f, 1f, Width - 2f, Height - 2f), radius: 10f, width: 2f);
    }
}
