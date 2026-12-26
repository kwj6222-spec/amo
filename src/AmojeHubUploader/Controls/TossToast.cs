using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>짧은 비차단 저장 알림 (어두운 grey900 배경, 흰 글자, 2~3초 후 사라짐).</summary>
public static class TossToast
{
    private static ToastPanel? _panel;
    private static System.Windows.Forms.Timer? _timer;
    private static Form? _host;

    public static void Show(Form host, string message, int durationMs = 2200)
    {
        _timer?.Stop();
        _timer?.Dispose();
        if (_panel != null)
        {
            _panel.Parent?.Controls.Remove(_panel);
            _panel.Dispose();
            _panel = null;
        }

        _host = host;
        _panel = new ToastPanel(message);
        host.Controls.Add(_panel);
        _panel.BringToFront();
        Position();

        _timer = new System.Windows.Forms.Timer { Interval = durationMs };
        _timer.Tick += (_, _) =>
        {
            _timer?.Stop();
            if (_panel != null)
            {
                _panel.Parent?.Controls.Remove(_panel);
                _panel.Dispose();
                _panel = null;
            }
        };
        _timer.Start();
        host.Resize += HostOnResize;
    }

    private static void HostOnResize(object? sender, EventArgs e) => Position();

    private static void Position()
    {
        if (_panel == null || _host == null) return;
        int x = Math.Max(12, (_host.ClientSize.Width - _panel.Width) / 2);
        int y = Math.Max(12, _host.ClientSize.Height - _panel.Height - 106);
        _panel.Location = new Point(x, y);
    }

    private sealed class ToastPanel : Panel
    {
        public ToastPanel(string message)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            var text = new Label
            {
                Text = message,
                AutoSize = false,
                BackColor = Theme.TextPrimary,
                ForeColor = Color.White,
                Font = Theme.Label,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 0, 18, 0),
            };
            Controls.Add(text);
            int w = TextRenderer.MeasureText(message, Theme.Label, Size.Empty, TextFormatFlags.NoPadding).Width + 48;
            Size = new Size(Math.Max(140, w), 46);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            using var path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), 12f);
            var old = Region;
            Region = new Region(path);
            old?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(g, Theme.TextPrimary, new RectangleF(0, 0, Width, Height), 12f);
        }
    }
}
