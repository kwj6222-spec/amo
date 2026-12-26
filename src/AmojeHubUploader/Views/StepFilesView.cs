using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>1단계 — 주문 파일 선택, 작업일, 참고 품목리스트(접힌 보조 섹션).</summary>
public sealed class StepFilesView : UserControl
{
    private readonly ToolTip _tip = new() { AutoPopDelay = 9000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
    private readonly Label _lblH1;
    private readonly FileAreaPanel _fileArea;
    private readonly Label _fileTitle;
    private readonly Label _fileName;
    private readonly Label _fileInfo;
    private readonly TossButton _btnFile;
    private readonly Label _lblPath;
    private readonly Label _lblWork;
    private readonly Label _lnkWorkInfo;
    private readonly TossButton _btnWorkDate;
    private readonly TossButton _btnToday;
    private readonly Panel _divider;
    private readonly Label _lblItem;
    private readonly Label _lnkItemInfo;
    private readonly TossButton _btnAddItem;
    private readonly Label _lblItemName;
    private readonly TossButton _btnRemoveItem;

    private bool _inputLoaded;
    private bool _itemLoaded;

    public event Action? PickFileRequested;
    public event Action? WorkDateClicked;
    public event Action? TodayRequested;
    public event Action? PickItemListRequested;
    public event Action? ClearItemListRequested;

    public TossButton WorkDateField => _btnWorkDate;

    public StepFilesView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;
        Dock = DockStyle.Fill;

        _lblH1 = new Label { Text = "주문 파일을 골라 주세요", Font = Theme.H1, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas, AutoSize = false, UseMnemonic = false };

        _fileArea = new FileAreaPanel();
        _fileTitle = new Label { Text = "주문 엑셀 파일", Font = Theme.SectionTitle, ForeColor = Theme.TextPrimary, BackColor = Theme.SurfaceSubtle, AutoSize = true, UseMnemonic = false };
        _fileName = new Label { Font = Theme.FileName, ForeColor = Theme.TextPrimary, BackColor = Theme.SurfaceSubtle, AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Visible = false };
        _fileInfo = new Label { Font = Theme.BodySmall, ForeColor = Theme.TextSecondary, BackColor = Theme.SurfaceSubtle, AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Visible = false };
        _btnFile = new TossButton { Text = "파일 선택", Variant = TossButtonVariant.Weak, Font = Theme.Label, Size = new Size(112, 44), AccessibleName = "주문 파일 선택" };
        _lblPath = new Label { Font = Theme.Caption, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas, AutoSize = false, AutoEllipsis = true, UseMnemonic = false };

        _lblWork = new Label { Text = "작업일", Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = true, UseMnemonic = false };
        _lnkWorkInfo = new Label { Text = "ⓘ", Font = Theme.Label, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas, AutoSize = true, Cursor = Cursors.Help };
        _tip.SetToolTip(_lnkWorkInfo, "입고일을 자동으로 계산할 때 기준이 되는 날짜예요.\n일요일·공휴일을 빼고 작업일 다음 근무일부터 4일까지 계산해요.");
        _btnWorkDate = new TossButton
        {
            Text = "", Variant = TossButtonVariant.Neutral, Font = Theme.BodyBold, TextAlign = ContentAlignment.MiddleLeft,
            Size = new Size(280, 52), AccessibleName = "작업일 선택",
        };
        _btnToday = new TossButton { Text = "오늘", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.PrimaryText, Size = new Size(64, 44) };

        _divider = new Panel { BackColor = Theme.Divider, Height = 1 };

        _lblItem = new Label { Text = "참고 품목리스트 (선택)", Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = true, UseMnemonic = false };
        _lnkItemInfo = new Label { Text = "ⓘ", Font = Theme.Label, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas, AutoSize = true, Cursor = Cursors.Help };
        _tip.SetToolTip(_lnkItemInfo, "허브메카 품목리스트와 대조할 때만 골라요.\n업로드 파일에는 영향을 주지 않아요.");
        _btnAddItem = new TossButton { Text = "품목리스트 추가", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.PrimaryText, Size = new Size(148, 36) };
        _lblItemName = new Label { Font = Theme.LabelRegular, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Visible = false };
        _btnRemoveItem = new TossButton { Text = "빼기", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.TextSecondary, Size = new Size(64, 36), Visible = false };

        Controls.AddRange(new Control[]
        {
            _lblH1, _fileArea, _lblPath, _lblWork, _lnkWorkInfo, _btnWorkDate, _btnToday, _divider,
            _lblItem, _lnkItemInfo, _btnAddItem, _lblItemName, _btnRemoveItem,
        });
        _fileArea.Controls.AddRange(new Control[] { _fileTitle, _fileName, _fileInfo, _btnFile });

        _fileArea.Click += (_, _) => PickFileRequested?.Invoke();
        _fileTitle.Click += (_, _) => PickFileRequested?.Invoke();
        _fileName.Click += (_, _) => PickFileRequested?.Invoke();
        _fileInfo.Click += (_, _) => PickFileRequested?.Invoke();
        _btnFile.Click += (_, _) => PickFileRequested?.Invoke();
        _btnWorkDate.Click += (_, _) => WorkDateClicked?.Invoke();
        _btnToday.Click += (_, _) => TodayRequested?.Invoke();
        _btnAddItem.Click += (_, _) => PickItemListRequested?.Invoke();
        _btnRemoveItem.Click += (_, _) => ClearItemListRequested?.Invoke();
    }

    public void Render(bool inputLoaded, string fileName, string filePath, string infoLine, DateTime workDate, bool itemLoaded, string itemFileName)
    {
        _inputLoaded = inputLoaded;
        _itemLoaded = itemLoaded;

        _fileTitle.Visible = !inputLoaded;
        _fileName.Visible = inputLoaded;
        _fileInfo.Visible = inputLoaded;
        _btnFile.Text = inputLoaded ? "바꾸기" : "파일 선택";
        _btnFile.Variant = inputLoaded ? TossButtonVariant.Text : TossButtonVariant.Weak;
        _btnFile.TextColor = inputLoaded ? Theme.PrimaryText : (Color?)null;
        _btnFile.AccessibleName = inputLoaded ? "주문 파일 바꾸기" : "주문 파일 선택";
        _btnFile.BackColor = Theme.SurfaceSubtle;
        _btnFile.Size = inputLoaded ? new Size(80, 36) : new Size(112, 44);

        _fileName.Text = fileName;
        _fileInfo.Text = infoLine;
        _tip.SetToolTip(_fileName, fileName);
        _tip.SetToolTip(_fileTitle, "");
        _tip.SetToolTip(_fileArea, inputLoaded ? filePath : "아모제 주문 엑셀 파일을 골라요.");
        _tip.SetToolTip(_fileInfo, infoLine);
        _lblPath.Text = inputLoaded ? filePath : "";
        _tip.SetToolTip(_lblPath, inputLoaded ? filePath : "");

        _btnWorkDate.Text = DisplayFormat.DateWeekday(workDate);
        _btnWorkDate.AccessibleName = "작업일 " + DisplayFormat.DateWeekday(workDate);
        _tip.SetToolTip(_btnWorkDate, "클릭하면 달력이 열려요.");

        _btnAddItem.Visible = !itemLoaded;
        _lblItemName.Visible = itemLoaded;
        _btnRemoveItem.Visible = itemLoaded;
        _lblItemName.Text = itemLoaded ? itemFileName : "";
        _tip.SetToolTip(_lblItemName, itemLoaded ? itemFileName : "");
        _tip.SetToolTip(_btnRemoveItem, "참고 품목리스트를 빼요.");

        _fileArea.Invalidate();
        _fileArea.PerformLayout();
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int contentW = Math.Min(Theme.MaxContentWidth, Math.Max(400, Width - Theme.PagePadding * 2));
        int left = (Width - contentW) / 2;
        int y = 4;

        _lblH1.Bounds = new Rectangle(left, y, contentW, 42);
        y += 42 + 10;

        _fileArea.Bounds = new Rectangle(left, y, contentW, 132);
        y += 132 + 6;

        _lblPath.Bounds = new Rectangle(left + 4, y, contentW - 8, 20);
        y += (_inputLoaded ? 28 : 12);

        _lblWork.Location = new Point(left + 2, y + 2);
        _lnkWorkInfo.Location = new Point(_lblWork.Right + 4, y + 1);
        y += 28;
        _btnWorkDate.Bounds = new Rectangle(left, y, 280, 52);
        _btnToday.Bounds = new Rectangle(left + 288, y + 4, 64, 44);
        y += 52 + 20;

        _divider.Bounds = new Rectangle(left, y, contentW, 1);
        y += 16;

        _lblItem.Location = new Point(left + 2, y + 2);
        _lnkItemInfo.Location = new Point(_lblItem.Right + 4, y + 1);
        y += 28;

        _btnAddItem.Bounds = new Rectangle(left, y, 148, 36);
        if (_itemLoaded)
        {
            _lblItemName.Bounds = new Rectangle(left + 2, y + 2, contentW - 80, 32);
            _btnRemoveItem.Bounds = new Rectangle(left + contentW - 64, y, 64, 36);
        }
        LayoutFileAreaChildren();
    }

    private void LayoutFileAreaChildren()
    {
        int w = _fileArea.Width, h = _fileArea.Height;
        if (w <= 0 || h <= 0) return;
        if (!_inputLoaded)
        {
            _fileTitle.Location = new Point(24, (h - _fileTitle.Height) / 2);
            _btnFile.Bounds = new Rectangle(w - 24 - _btnFile.Width, (h - _btnFile.Height) / 2, _btnFile.Width, _btnFile.Height);
        }
        else
        {
            _fileName.Bounds = new Rectangle(24, 26, Math.Max(60, w - 24 - 96 - 24), 30);
            _fileInfo.Bounds = new Rectangle(24, 64, Math.Max(60, w - 24 - 96 - 24), 22);
            _btnFile.Bounds = new Rectangle(w - 24 - _btnFile.Width, (h - _btnFile.Height) / 2, _btnFile.Width, _btnFile.Height);
        }
    }

    private sealed class FileAreaPanel : Panel
    {
        public FileAreaPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Canvas);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, Theme.SurfaceSubtle, rect, Theme.RadiusPanel);
        }
    }
}
