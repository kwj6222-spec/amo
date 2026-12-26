using System.Drawing.Drawing2D;

namespace AmojeHubUploader.App.Controls;

/// <summary>
/// 라벨이 없는 입력 필드(높이 52, grey100 면, radius 14). 네이티브 TextBox를 안에 두어 한글 IME 입력을 유지한다.
/// 라벨은 화면에서 필드 위에 별도로 배치한다.
/// </summary>
public sealed class TossTextField : Panel
{
    private bool _readOnly;

    public TextBox Input { get; }

    public event EventHandler? InputTextChanged;

    public TossTextField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Canvas;

        Input = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = Theme.Body,
            ForeColor = Theme.TextPrimary,
            BackColor = Theme.SurfaceMuted,
            AutoSize = false,
            TabStop = true,
        };
        Input.TextChanged += (_, e) => InputTextChanged?.Invoke(this, e);
        Input.Enter += (_, _) => { UpdateInputColors(); Invalidate(); };
        Input.Leave += (_, _) => { UpdateInputColors(); Invalidate(); };
        Input.GotFocus += (_, _) => Invalidate();
        Input.LostFocus += (_, _) => Invalidate();
        Controls.Add(Input);
        Height = 52;
    }

    public string Value
    {
        get => Input.Text;
        set { if (Input.Text != value) Input.Text = value ?? ""; }
    }

    public bool ReadOnly
    {
        get => _readOnly;
        set
        {
            _readOnly = value;
            Input.ReadOnly = value;
            Input.TabStop = !value;
            Cursor = value ? Cursors.Default : Cursors.IBeam;
            UpdateInputColors();
            Invalidate();
        }
    }

    public int MaxLength
    {
        get => Input.MaxLength;
        set => Input.MaxLength = value;
    }

    public void FocusInput()
    {
        if (!_readOnly && Enabled) Input.Focus();
    }

    public void SelectAll() => Input.SelectAll();

    private Color FieldColor()
    {
        if (!Enabled) return Theme.SurfaceSubtle;
        if (_readOnly) return Theme.SurfaceMuted;
        return Input.Focused ? Theme.Canvas : Theme.SurfaceMuted;
    }

    private void UpdateInputColors()
    {
        Input.BackColor = FieldColor();
        Input.ForeColor = !Enabled ? Theme.TextDisabled : _readOnly ? Theme.TextSecondary : Theme.TextPrimary;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Input.Enabled = Enabled;
        UpdateInputColors();
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        LayoutInput();
    }

    private void LayoutInput()
    {
        if (Input is null) return;
        int h = 28;
        int y = Math.Max(0, (Height - h) / 2);
        Input.SetBounds(16, y, Math.Max(10, Width - 32), h);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        FocusInput();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Input is null) return;
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        Color bg = FieldColor();
        Theme.FillRound(g, bg, rect, Theme.RadiusInput);
        if (!_readOnly && Enabled && Input.Focused)
            Theme.DrawRound(g, Theme.Primary, rect, Theme.RadiusInput, 2f);
        // 자식 TextBox가 필드 위에 그려지므로 필드 배경과 같은 색을 유지한다.
    }
}
