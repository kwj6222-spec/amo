using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App;

public enum TossBadgeKind
{
    Neutral,
    Blue,
    Success,
    Warning,
    Danger,
}

/// <summary>토스 스타일 시맨틱 토큰 (색·타이포·라운드·간격). UI 코드에서는 가급적 이 토큰만 사용한다.</summary>
internal static class Theme
{
    // ---------- color tokens ----------
    public static readonly Color Canvas = Color.White;
    public static readonly Color SurfaceSubtle = Color.FromArgb(0xF9, 0xFA, 0xFB);
    public static readonly Color SurfaceMuted = Color.FromArgb(0xF2, 0xF4, 0xF6);
    public static readonly Color Border = Color.FromArgb(0xE5, 0xE8, 0xEB);
    public static readonly Color Divider = Color.FromArgb(0xF2, 0xF4, 0xF6);

    public static readonly Color TextPrimary = Color.FromArgb(0x19, 0x1F, 0x28);
    public static readonly Color TextSecondary = Color.FromArgb(0x4E, 0x59, 0x68);
    public static readonly Color TextMuted = Color.FromArgb(0x6B, 0x76, 0x84);
    public static readonly Color TextDisabled = Color.FromArgb(0xB0, 0xB8, 0xC1);

    public static readonly Color Primary = Color.FromArgb(0x31, 0x82, 0xF6);
    public static readonly Color PrimaryPressed = Color.FromArgb(0x22, 0x72, 0xEB);
    public static readonly Color PrimaryWeak = Color.FromArgb(0xE8, 0xF3, 0xFF);
    public static readonly Color PrimaryText = Color.FromArgb(0x1B, 0x64, 0xDA);

    public static readonly Color Danger = Color.FromArgb(0xF0, 0x44, 0x52);
    public static readonly Color DangerText = Color.FromArgb(0xD2, 0x20, 0x30);
    public static readonly Color DangerWeak = Color.FromArgb(0xFF, 0xEE, 0xEE);

    public static readonly Color Warning = Color.FromArgb(0xF5, 0x78, 0x00);
    public static readonly Color WarningText = Color.FromArgb(0xB4, 0x53, 0x09);
    public static readonly Color WarningWeak = Color.FromArgb(0xFF, 0xF3, 0xE0);

    public static readonly Color Success = Color.FromArgb(0x03, 0xB2, 0x6C);
    public static readonly Color SuccessText = Color.FromArgb(0x02, 0x76, 0x48);
    public static readonly Color SuccessWeak = Color.FromArgb(0xF0, 0xFA, 0xF6);

    // [0x8B95A1] 계열은 placeholder/비활성/장식 전용
    public static readonly Color Grey300 = Color.FromArgb(0xD1, 0xD6, 0xDC);

    // ---------- spacing / radius ----------
    /// <summary>키보드로 조작 중일 때만 포커스 링을 표시한다 (마우스 클릭 직후에는 숨김).</summary>
    public static bool KeyboardFocusVisible;

    public const int MaxContentWidth = 1120;
    public const int PagePadding = 40;
    public const int RadiusInput = 14;
    public const int RadiusButton = 16;
    public const int RadiusPanel = 20;
    public const int RadiusDialog = 24;
    public const int RadiusRow = 16;

    // ---------- fonts ----------
    public static readonly string FontFamilyName;
    public static readonly Font H1, H2, SectionTitle, Body, BodyBold, BodySmall, BodySmallBold;
    public static readonly Font Label, LabelRegular, LabelSmall, Caption, Micro, MicroBold;
    public static readonly Font DateBig, FileName, CTA, Day, NavGlyph;
    public static readonly Font GridCell, GridCellBold, GridHeader, StepNumber;

    static Theme()
    {
        try
        {
            using var probe = new FontFamily("Pretendard");
            FontFamilyName = "Pretendard";
        }
        catch
        {
            FontFamilyName = "맑은 고딕";
        }

        H1 = F(28, FontStyle.Bold);
        H2 = F(20, FontStyle.Bold);
        SectionTitle = F(17, FontStyle.Bold);
        Body = F(16);
        BodyBold = F(16, FontStyle.Bold);
        BodySmall = F(15);
        BodySmallBold = F(15, FontStyle.Bold);
        Label = F(14, FontStyle.Bold);
        LabelRegular = F(14);
        LabelSmall = F(13, FontStyle.Bold);
        Caption = F(13);
        Micro = F(12);
        MicroBold = F(12, FontStyle.Bold);
        DateBig = F(20, FontStyle.Bold);
        FileName = F(20, FontStyle.Bold);
        CTA = F(17, FontStyle.Bold);
        Day = F(14, FontStyle.Bold);
        NavGlyph = F(16, FontStyle.Bold);
        GridCell = F(13.5f);
        GridCellBold = F(13.5f, FontStyle.Bold);
        GridHeader = F(13, FontStyle.Bold);
        StepNumber = F(13, FontStyle.Bold);
    }

    private static Font F(float px, FontStyle style = FontStyle.Regular)
        => new(FontFamilyName, px * 0.75f, style, GraphicsUnit.Point);

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (int)Math.Round(a.A + (b.A - a.A) * t),
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static (Color Bg, Color Fg, Color Dot) Badge(TossBadgeKind kind) => kind switch
    {
        TossBadgeKind.Blue => (PrimaryWeak, PrimaryText, Primary),
        TossBadgeKind.Success => (SuccessWeak, SuccessText, Success),
        TossBadgeKind.Warning => (WarningWeak, WarningText, Warning),
        TossBadgeKind.Danger => (DangerWeak, DangerText, Danger),
        _ => (SurfaceMuted, TextSecondary, TextMuted),
    };

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) return path;
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
    {
        using var path = RoundRect(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRound(Graphics g, Color color, RectangleF r, float radius, float width = 1f)
    {
        using var path = RoundRect(r, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }
}

/// <summary>키보드/마우스 입력에 따라 포커스 링 표시 여부를 전환하는 메시지 필터.</summary>
internal sealed class FocusVisibilityFilter : IMessageFilter
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg == 0x0100 || m.Msg == 0x0104) // WM_KEYDOWN / WM_SYSKEYDOWN
        {
            if (!Theme.KeyboardFocusVisible)
            {
                Theme.KeyboardFocusVisible = true;
                Control.FromHandle(GetFocus())?.Invalidate();
            }
        }
        else if (m.Msg == 0x0201 || m.Msg == 0x0204) // WM_LBUTTONDOWN / WM_RBUTTONDOWN
        {
            if (Theme.KeyboardFocusVisible)
            {
                Theme.KeyboardFocusVisible = false;
                Control.FromHandle(GetFocus())?.Invalidate();
            }
        }
        return false;
    }
}