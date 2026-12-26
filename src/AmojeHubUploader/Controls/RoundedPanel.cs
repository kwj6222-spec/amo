using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>라운드 면 패널. Region으로 둥근 모서리를 자르고 자식 컨트롤을 담는다.</summary>
public class RoundedPanel : Panel
{
    private int _radius = Theme.RadiusPanel;

    public int Radius
    {
        get => _radius;
        set { _radius = value; UpdateRegion(); Invalidate(); }
    }

    public RoundedPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.SurfaceSubtle;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        UpdateRegion();
        Invalidate();
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        if (_radius <= 0)
        {
            Region = null;
            return;
        }
        using var path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), _radius);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var b = new SolidBrush(BackColor);
        g.FillRectangle(b, ClientRectangle);
    }
}
