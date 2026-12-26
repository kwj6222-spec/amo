using AmojeHubUploader.App.Controls;

namespace AmojeHubUploader.App.Views;

/// <summary>보조 화면 — 작업 로그.</summary>
public sealed class LogView : SecondaryViewBase
{
    private readonly RoundedPanel _box;
    private readonly RichTextBox _rtb;

    public LogView() : base("작업 로그")
    {
        _box = new RoundedPanel { BackColor = Theme.SurfaceSubtle, Radius = Theme.RadiusRow, Padding = new Padding(16, 12, 12, 12) };
        _rtb = new RichTextBox
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true, BackColor = Theme.SurfaceSubtle,
            ForeColor = Theme.TextPrimary, Font = Theme.LabelRegular, DetectUrls = false, TabStop = false,
            ScrollBars = RichTextBoxScrollBars.Vertical,
        };
        _box.Controls.Add(_rtb);
        Body.Controls.Add(_box);
    }

    public void Render(IReadOnlyList<(DateTime Time, string Message)> entries)
    {
        _rtb.SuspendLayout();
        _rtb.Clear();
        foreach (var (time, message) in entries)
        {
            Append(time.ToString("HH:mm:ss") + "    ", Theme.TextMuted);
            Append(message + "\n", Theme.TextPrimary);
        }
        _rtb.ResumeLayout();
        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.ScrollToCaret();
    }

    private void Append(string text, Color color)
    {
        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.SelectionLength = 0;
        _rtb.SelectionColor = color;
        _rtb.SelectionFont = Theme.LabelRegular;
        _rtb.AppendText(text);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_box is null || Body.Width <= 0) return;
        _box.Bounds = new Rectangle(0, 0, Body.Width, Body.Height);
    }
}
