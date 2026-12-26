using System.Drawing.Drawing2D;
using AmojeHubUploader.App.Controls;

namespace AmojeHubUploader.App.Views;

/// <summary>3단계 — 만들 파일 목록 + 출력 설정. 성공/오류/덮어쓰기 안내는 MainForm의 커스텀 다이얼로그가 담당한다.</summary>
public sealed class StepBuildFilesView : UserControl
{
    private readonly ToolTip _tip = new() { AutoPopDelay = 9000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
    private readonly Panel _scroll;
    private readonly Panel _canvas;
    private readonly Label _lblH1;
    private readonly FilesPanel _filesPanel;
    private readonly TossButton _btnPreview;
    private readonly Label _lblSettings;
    private readonly Label _lblOut;
    private readonly TossTextField _txtOut;
    private readonly TossButton _btnFolder;
    private readonly Label _lblPrefix;
    private readonly TossTextField _txtPrefix;
    private readonly Label _lblFormat;
    private readonly TossBadge _badgeDefault;
    private readonly TossSegmentedControl _segFormat;

    private bool _inLayout;
    private bool _suppress;
    private int _filesCount;
    private int _lastHostW = -1, _lastHostH = -1;

    public event Action? PreviewRequested;
    public event Action? FolderChangeRequested;
    public event Action? EmptyGoDatesRequested;
    public event Action<string>? PrefixChanged;
    public event Action<int>? FormatChanged;

    public StepBuildFilesView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;
        Dock = DockStyle.Fill;

        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Canvas };
        _canvas = new Panel { Location = new Point(0, 0), BackColor = Theme.Canvas };

        _lblH1 = new Label { Text = "만들 파일을 확인해 주세요", Font = Theme.H1, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };

        _filesPanel = new FilesPanel();
        _filesPanel.EmptyClicked += () => EmptyGoDatesRequested?.Invoke();

        _btnPreview = new TossButton
        {
            Text = "변환 내역 보기", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.PrimaryText,
            Size = new Size(150, 36), Visible = false,
        };
        _btnPreview.Click += (_, _) => PreviewRequested?.Invoke();

        _lblSettings = new Label { Text = "출력 설정", Font = Theme.SectionTitle, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };

        _lblOut = new Label { Text = "출력 폴더", Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };
        _txtOut = new TossTextField { ReadOnly = true };
        _btnFolder = new TossButton { Text = "폴더 변경", Variant = TossButtonVariant.Weak, Font = Theme.Label, Size = new Size(112, 52) };
        _btnFolder.Click += (_, _) => FolderChangeRequested?.Invoke();

        _lblPrefix = new Label { Text = "파일 접두어", Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };
        _txtPrefix = new TossTextField { MaxLength = 40 };
        _txtPrefix.InputTextChanged += (_, _) => { if (!_suppress) PrefixChanged?.Invoke(_txtPrefix.Value); };
        _tip.SetToolTip(_txtPrefix, "만들 파일 이름 앞에 붙는 이름이에요. (기본: 아모제)");

        _lblFormat = new Label { Text = "파일 형식", Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };
        _badgeDefault = new TossBadge { Height = 24 };
        _badgeDefault.Set("기본 xls", TossBadgeKind.Neutral);
        _segFormat = new TossSegmentedControl { Options = new[] { "xls", "xlsx" }, Font = Theme.Label, TabStop = true };
        _segFormat.SelectedIndexChanged += (_, _) => { if (!_suppress) FormatChanged?.Invoke(_segFormat.SelectedIndex); };
        _tip.SetToolTip(_segFormat, "허브메카 업로드에는 xls(Excel 97-2003) 형식을 사용해요.");

        _canvas.Controls.AddRange(new Control[]
        {
            _lblH1, _filesPanel, _btnPreview, _lblSettings, _lblOut, _txtOut, _btnFolder,
            _lblPrefix, _txtPrefix, _lblFormat, _badgeDefault, _segFormat,
        });
        _scroll.Controls.Add(_canvas);
        Controls.Add(_scroll);

        _scroll.ClientSizeChanged += (_, _) =>
        {
            if (_scroll.ClientSize.Width != _lastHostW || _scroll.ClientSize.Height != _lastHostH)
                UpdateLayout();
        };
    }

    public void Render(IReadOnlyList<(string Name, string Sub)> files, string outputFolder, string prefix, bool useXlsx)
    {
        _filesCount = files.Count;
        _filesPanel.SetFiles(files);
        _btnPreview.Visible = files.Count > 0;

        _txtOut.Value = outputFolder ?? "";
        _tip.SetToolTip(_txtOut, outputFolder ?? "");
        _tip.SetToolTip(_lblOut, outputFolder ?? "");

        if (_txtPrefix.Value != prefix && !_txtPrefix.Input.Focused) _txtPrefix.Value = prefix;
        _suppress = true;
        _segFormat.SetSelectedIndexSilent(useXlsx ? 1 : 0);
        _suppress = false;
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

            const int top = 4, h1H = 40, gap = 12;
            int filesH = _filesCount > 0 ? _filesCount * 64 + (_filesCount - 1) * 8 : 148;
            int previewH = _filesCount > 0 ? 40 : 0;
            int desiredH = top + h1H + gap + filesH + previewH + 16 + 26 + 8 + 22 + 2 + 52 + 16 + 22 + 2 + 52 + 16;
            bool needScroll = desiredH > hostH;
            int canvasW = hostW - (needScroll ? SystemInformation.VerticalScrollBarWidth : 0);
            int contentW = Math.Min(Theme.MaxContentWidth, Math.Max(600, canvasW - Theme.PagePadding * 2));
            int left = (canvasW - contentW) / 2;

            _canvas.SuspendLayout();
            _canvas.Size = new Size(canvasW, Math.Max(desiredH, hostH));
            _scroll.AutoScrollMinSize = new Size(0, desiredH);

            _lblH1.Bounds = new Rectangle(left, top, contentW, h1H);
            int y = top + h1H + gap;

            _filesPanel.Bounds = new Rectangle(left, y, contentW, filesH);
            y += filesH + 4;

            _btnPreview.Bounds = new Rectangle(left, y, 150, 36);
            y += previewH + 16;

            _lblSettings.Bounds = new Rectangle(left, y, contentW, 26);
            y += 26 + 8;

            _lblOut.Bounds = new Rectangle(left, y, contentW, 22);
            y += 24;
            const int btnW = 112;
            _txtOut.Bounds = new Rectangle(left, y, contentW - btnW - 8, 52);
            _btnFolder.Bounds = new Rectangle(left + contentW - btnW, y, btnW, 52);
            y += 52 + 16;

            int colW = (contentW - 24) / 2;
            int col2X = left + colW + 24;
            _lblPrefix.Bounds = new Rectangle(left, y, colW, 22);
            _lblFormat.Bounds = new Rectangle(col2X, y, 80, 22);
            _badgeDefault.Location = new Point(col2X + 80, y - 1);
            _txtPrefix.Bounds = new Rectangle(left, y + 24, colW, 52);
            _segFormat.Bounds = new Rectangle(col2X, y + 24, 204, 52);

            _canvas.ResumeLayout();
        }
        finally { _inLayout = false; }
    }

    private sealed class FilesPanel : Panel
    {
        private List<(string Name, string Sub)> _files = new();
        private readonly TossButton _btnEmpty;

        public event Action? EmptyClicked;

        public FilesPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Canvas;
            _btnEmpty = new TossButton
            {
                Text = "입고일 다시 고르기", Variant = TossButtonVariant.Weak, Font = Theme.Label,
                Size = new Size(172, 40), BackColor = Theme.SurfaceSubtle, Visible = false,
            };
            _btnEmpty.Click += (_, _) => EmptyClicked?.Invoke();
            Controls.Add(_btnEmpty);
        }

        public void SetFiles(IReadOnlyList<(string Name, string Sub)> files)
        {
            _files = files.ToList();
            _btnEmpty.Visible = _files.Count == 0;
            PerformLayout();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_btnEmpty.Visible)
                _btnEmpty.Location = new Point((Width - _btnEmpty.Width) / 2, 82);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Canvas);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_files.Count == 0)
            {
                Theme.FillRound(g, Theme.SurfaceSubtle, new RectangleF(0, 0, Width, Height), Theme.RadiusPanel);
                TextRenderer.DrawText(g, "만들 파일이 없어요", Theme.SectionTitle, new Rectangle(0, 34, Width, 28), Theme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                return;
            }

            int y = 0;
            foreach (var f in _files)
            {
                var rect = new RectangleF(0, y, Width, 64);
                Theme.FillRound(g, Theme.SurfaceSubtle, rect, Theme.RadiusRow);
                var nameRect = new Rectangle(20, y + 8, Math.Max(10, Width - 40), 24);
                TextRenderer.DrawText(g, f.Name, Theme.SectionTitle, nameRect, Theme.TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                var subRect = new Rectangle(20, y + 33, Math.Max(10, Width - 40), 22);
                TextRenderer.DrawText(g, f.Sub, Theme.LabelRegular, subRect, Theme.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                y += 64 + 8;
            }
        }
    }
}
