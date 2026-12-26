using System.Diagnostics;
using AmojeHubUploader.App.Controls;
using AmojeHubUploader.App.Views;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App;

/// <summary>
/// 셸(흰 헤더 · 스테퍼 · 단계 호스트 · 하단 액션 바)과 상태를 조정한다.
/// 각 단계/보조 화면은 View가 표시만 담당하고, 계산·검증·저장 흐름은 여기서 처리한다.
/// </summary>
public sealed class MainForm : Form
{
    private readonly CustomerMapping _mapping;
    private readonly AppSettings _settings;

    // ---- data state ----
    private List<SourceOrder> _orders = new();
    private string _inputPath = "";
    private string _itemListPath = "";
    private List<HubItemRow> _hubItems = new();
    private List<ItemComparisonRow> _itemComparison = new();
    private ConversionService? _service;
    private List<SlotSelection> _slots = new();
    private ConversionResult? _result;
    private readonly HashSet<DateTime> _earlyClosingDates = new();
    private readonly List<(DateTime Time, string Message)> _logEntries = new();
    private DateTime _workDate = DateTime.Today;
    private DateTime _calMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private int _activeLt = 1;
    private int _step;
    private bool _exporting;

    // ---- 식자재 매입 업로드 state ----
    private PurchaseUploadConfig _purchaseConfig = null!;
    private ExcelTable? _purchaseSource;
    private ExcelTable? _purchaseDealers;
    private PurchaseUploadResult? _purchaseResult;
    private bool _purchaseExporting;
    private bool _purchaseConfigOpen;

    // ---- shell ----
    private TableLayoutPanel _root = null!;
    private AppHeader _header = null!;
    private TossStepper _stepper = null!;
    private Panel _contentHost = null!;
    private TossBottomBar _bottomBar = null!;

    // ---- views ----
    private StepFilesView _filesView = null!;
    private StepReceiptDatesView _datesView = null!;
    private StepBuildFilesView _buildView = null!;
    private PreviewView _previewView = null!;
    private IssuesView _issuesView = null!;
    private MappingView _mappingView = null!;
    private ItemCheckView _itemView = null!;
    private LogView _logView = null!;
    private PurchaseUploadView _purchaseView = null!;
    private PurchaseConfigView _purchaseConfigView = null!;

    private Control? _currentView;
    private SecondaryViewBase? _secondaryView;
    private TossDialogHost? _activeDialog;
    private TossCalendarPopup? _datePopup;
    private PopupDismissFilter? _popupFilter;

    // ---- derived settings ----
    private string OutputFolder => (_settings.OutputFolder ?? "").Trim();
    private string PrefixText => _settings.Prefix ?? "";
    private bool UseXlsx => _settings.UseXlsx;
    private string PurchaseOutputFolder => (_settings.PurchaseOutputFolder ?? "").Trim();

    public MainForm()
    {
        _settings = AppSettingsStore.Load();
        _mapping = CustomerMapping.CreateDefault();
        try
        {
            if (File.Exists(AppSettingsStore.CustomerMapPath))
                _mapping.LoadJson(AppSettingsStore.CustomerMapPath, replace: false);
        }
        catch { /* 매핑 파일이 손상되면 기본값 사용 */ }
        foreach (var s in _settings.EarlyClosingDates)
            if (DateTime.TryParse(s, out var d)) _earlyClosingDates.Add(d.Date);

        _purchaseConfig = PurchaseUploadConfigStore.Load(AppSettingsStore.PurchaseConfigPath);

        AutoScaleMode = AutoScaleMode.None;
        Text = "아모제 주문 변환";
        BackColor = Theme.Canvas;
        Font = Theme.Body;
        DoubleBuffered = true;
        KeyPreview = true;
        MinimumSize = new Size(1180, 760);

        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        int w = Math.Min(1360, Math.Max(1180, wa.Width - 24));
        int h = Math.Min(880, Math.Max(760, wa.Height - 16));
        w = Math.Min(w, wa.Width);
        h = Math.Min(h, wa.Height);
        Size = new Size(w, h);
        StartPosition = FormStartPosition.CenterScreen;

        Application.AddMessageFilter(new FocusVisibilityFilter());
        BuildShell();
        WireEvents();
        Log("아모제 주문 변환을 시작했어요");
        RefreshAll();
        ShowView(_filesView, false);
        _currentView = _filesView;
        _stepper.CurrentStep = 0;
        UpdateBottomBar();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        BeginInvoke(new Action(() =>
        {
            var lastItems = _settings.LastItemListPath;
            var lastInput = _settings.LastInputPath;
            if (!string.IsNullOrWhiteSpace(lastItems) && File.Exists(lastItems))
                LoadItemsFile(lastItems, userInitiated: false);
            if (!string.IsNullOrWhiteSpace(lastInput) && File.Exists(lastInput))
                LoadInputFile(lastInput, userInitiated: false, setOutputDefault: string.IsNullOrWhiteSpace(_settings.OutputFolder));
            RefreshAll();
        }));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        CloseDatePopup();
        SaveSettingsQuiet();
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_activeDialog != null)
        {
            _activeDialog.HandleKey(keyData);
            return true;
        }
        if (_datePopup != null && (keyData & Keys.KeyCode) == Keys.Escape)
        {
            CloseDatePopup();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ============================================================ shell
    private void BuildShell()
    {
        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.Canvas,
            Margin = Padding.Empty, Padding = Padding.Empty,
        };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        Controls.Add(_root);

        _header = new AppHeader { Dock = DockStyle.Fill };
        _stepper = new TossStepper { Dock = DockStyle.Fill };
        _contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas, Margin = Padding.Empty };
        _bottomBar = new TossBottomBar { Dock = DockStyle.Fill };
        _root.Controls.Add(_header, 0, 0);
        _root.Controls.Add(_stepper, 0, 1);
        _root.Controls.Add(_contentHost, 0, 2);
        _root.Controls.Add(_bottomBar, 0, 3);

        _filesView = new StepFilesView();
        _datesView = new StepReceiptDatesView();
        _buildView = new StepBuildFilesView();
        _previewView = new PreviewView();
        _issuesView = new IssuesView();
        _mappingView = new MappingView();
        _itemView = new ItemCheckView();
        _logView = new LogView();
        _purchaseView = new PurchaseUploadView();
        _purchaseConfigView = new PurchaseConfigView();
    }

    private void WireEvents()
    {
        _header.MappingRequested += OpenMappingView;
        _header.ItemsRequested += OpenItemCheckView;
        _header.LogRequested += OpenLogView;
        _header.PurchaseRequested += OpenPurchaseView;
        _stepper.StepClicked += step => { if (CanGoToStep(step)) GoToStep(step); };
        _bottomBar.LeftClicked += () => { if (_step > 0) GoToStep(_step - 1, animate: false); };
        _bottomBar.ExtraClicked += OpenIssuesView;
        _bottomBar.PrimaryClicked += OnPrimaryClicked;

        _filesView.PickFileRequested += BrowseInput;
        _filesView.WorkDateClicked += ToggleWorkDatePopup;
        _filesView.TodayRequested += () => { CloseDatePopup(); SetWorkDate(DateTime.Today); };
        _filesView.PickItemListRequested += BrowseItems;
        _filesView.ClearItemListRequested += ClearItems;

        _datesView.LtDateClicked += lt => ActivateLt(lt, enable: true);
        _datesView.LtSwitchChanged += OnLtSwitchChanged;
        _datesView.CalendarDateClicked += OnCalendarDateClicked;
        _datesView.CalendarMonthChanged += m => _calMonth = new DateTime(m.Year, m.Month, 1);
        _datesView.AutoCalcRequested += OnAutoCalcRequested;
        _datesView.FitDataRequested += OnFitDataRequested;
        _datesView.EarlyCloseToggleRequested += OnEarlyCloseToggleRequested;

        _buildView.PreviewRequested += OpenPreviewView;
        _buildView.FolderChangeRequested += BrowseOutputFolder;
        _buildView.PrefixChanged += text =>
        {
            if ((_settings.Prefix ?? "") == text) return;
            _settings.Prefix = text;
            SaveSettingsQuiet();
            RefreshBuildView();
        };
        _buildView.FormatChanged += index =>
        {
            bool xlsx = index == 1;
            if (_settings.UseXlsx == xlsx) return;
            _settings.UseXlsx = xlsx;
            SaveSettingsQuiet();
            RefreshBuildView();
        };
        _buildView.EmptyGoDatesRequested += () => GoToStep(1);

        _previewView.BackRequested += CloseSecondary;
        _issuesView.BackRequested += CloseSecondary;
        _mappingView.BackRequested += CloseSecondary;
        _itemView.BackRequested += CloseSecondary;
        _logView.BackRequested += CloseSecondary;
        _purchaseView.BackRequested += CloseSecondary;
        _purchaseView.PickSourceRequested += BrowsePurchaseSource;
        _purchaseView.PickDealerRequested += BrowseDealerFile;
        _purchaseView.EditVendorsRequested += OpenPurchaseConfigView;
        _purchaseView.FolderChangeRequested += BrowsePurchaseOutputFolder;
        _purchaseView.BuildRequested += DoPurchaseExport;
        _purchaseView.VendorToggled += OnPurchaseVendorToggled;
        _purchaseConfigView.SaveRequested += OnPurchaseConfigSaved;
        _purchaseConfigView.BackRequested += OnPurchaseConfigBack;

        _mappingView.MappingEdited += OnMappingEdited;
        _mappingView.DeleteRequested += OnMappingDeleteRequested;
        _mappingView.ResetRequested += OnMappingResetRequested;
        _mappingView.ImportRequested += ImportCustomerMap;
        _mappingView.ExportRequested += ExportCustomerMap;
        _itemView.PickItemListRequested += BrowseItems;

        Resize += (_, _) => CloseDatePopup();
        Move += (_, _) => CloseDatePopup();
    }

    // ============================================================ step / secondary navigation
    private bool CanGoToStep(int step) => step == 0 || _service != null;

    private void OnPrimaryClicked()
    {
        switch (_step)
        {
            case 0: GoToStep(1); break;
            case 1: GoToStep(2); break;
            case 2: DoExport(); break;
        }
    }

    private void GoToStep(int step, bool animate = true)
    {
        if (_activeDialog != null || step < 0 || step > 2) return;
        if (step > 0 && _service == null) return;
        CloseDatePopup();
        _secondaryView = null;
        _step = step;
        _stepper.Visible = true;
        _bottomBar.Visible = true;
        _root.RowStyles[1].Height = 44;
        _root.RowStyles[3].Height = 80;
        _stepper.MaxReachableStep = _service == null ? 0 : 2;
        _stepper.CurrentStep = _step;

        Control view = _step switch { 0 => _filesView, 1 => _datesView, _ => _buildView };
        if (_step == 0) RefreshFilesView();
        else if (_step == 1) RefreshDatesView();
        else RefreshBuildView();
        ShowView(view, animate && !ReferenceEquals(_currentView, view));
        _currentView = view;
        UpdateBottomBar();
        if (Theme.KeyboardFocusVisible) _bottomBar.FocusPrimary();
    }

    private void OpenSecondary(SecondaryViewBase view, bool animate = true)
    {
        if (_activeDialog != null) return;
        CloseDatePopup();
        _purchaseConfigOpen = false;
        _secondaryView = view;
        _stepper.Visible = false;
        _bottomBar.Visible = false;
        _root.RowStyles[1].Height = 0;
        _root.RowStyles[3].Height = 0;
        ShowView(view, animate && !ReferenceEquals(_currentView, view));
        _currentView = view;
    }

    private void CloseSecondary()
    {
        if (_secondaryView == null) return;
        _secondaryView = null;
        _purchaseConfigOpen = false;
        _stepper.Visible = true;
        _bottomBar.Visible = true;
        _root.RowStyles[1].Height = 44;
        _root.RowStyles[3].Height = 80;
        _stepper.MaxReachableStep = _service == null ? 0 : 2;
        _stepper.CurrentStep = _step;
        Control view = _step switch { 0 => _filesView, 1 => _datesView, _ => _buildView };
        if (_step == 0) RefreshFilesView();
        else if (_step == 1) RefreshDatesView();
        else RefreshBuildView();
        ShowView(view, !ReferenceEquals(_currentView, view));
        _currentView = view;
        UpdateBottomBar();
        if (Theme.KeyboardFocusVisible) _bottomBar.FocusPrimary();
    }

    private void ShowView(Control view, bool animate)
    {
        if (ReferenceEquals(_currentView, view) && ReferenceEquals(view.Parent, _contentHost)) return;
        _contentHost.SuspendLayout();
        _contentHost.Controls.Clear();
        view.Dock = DockStyle.None;
        view.Bounds = new Rectangle(0, animate ? 10 : 0, Math.Max(10, _contentHost.ClientSize.Width), Math.Max(10, _contentHost.ClientSize.Height));
        _contentHost.Controls.Add(view);
        _contentHost.ResumeLayout();

        if (!animate)
        {
            view.Dock = DockStyle.Fill;
            view.BringToFront();
            return;
        }
        var timer = new System.Windows.Forms.Timer { Interval = 15 };
        int elapsed = 0;
        timer.Tick += (_, _) =>
        {
            elapsed += 15;
            float p = Math.Min(1f, elapsed / 180f);
            float ease = 1f - (1f - p) * (1f - p);
            int y = (int)Math.Round(10 * (1 - ease));
            if (view.Parent != _contentHost) { timer.Stop(); timer.Dispose(); return; }
            view.Bounds = new Rectangle(0, y, _contentHost.ClientSize.Width, _contentHost.ClientSize.Height);
            if (p >= 1f)
            {
                timer.Stop();
                timer.Dispose();
                if (view.Parent == _contentHost) { view.Dock = DockStyle.Fill; view.BringToFront(); }
            }
        };
        timer.Start();
    }

    private void OpenPreviewView()
    {
        // 화면에 붙인 뒤에 채워야 그리드가 첫 행을 자동 선택한 채로 남지 않는다.
        OpenSecondary(_previewView);
        RefreshPreviewView();
    }

    private void OpenIssuesView()
    {
        OpenSecondary(_issuesView);
        RefreshIssuesView();
    }

    private void OpenMappingView()
    {
        OpenSecondary(_mappingView);
        _mappingView.Reload(_mapping);
    }

    private void OpenItemCheckView()
    {
        OpenSecondary(_itemView);
        RefreshItemCheckView();
    }

    private void OpenLogView()
    {
        OpenSecondary(_logView);
        RefreshLogView();
    }

    // ============================================================ refresh
    private void RefreshAll()
    {
        if (_service == null) _result = null;
        else
        {
            _service.WorkDate = _workDate;
            _result = _service.Evaluate(_slots);
        }
        _stepper.MaxReachableStep = _service == null ? 0 : 2;
        _stepper.CurrentStep = _step;
        RefreshFilesView();
        RefreshDatesView();
        RefreshBuildView();
        UpdateBottomBar();
        if (ReferenceEquals(_currentView, _previewView)) RefreshPreviewView();
        if (ReferenceEquals(_currentView, _issuesView)) RefreshIssuesView();
        if (ReferenceEquals(_currentView, _itemView)) RefreshItemCheckView();
        if (ReferenceEquals(_currentView, _logView)) RefreshLogView();
    }

    private void RefreshFilesView()
    {
        bool loaded = _service != null && _inputPath.Length > 0;
        string info = "";
        if (loaded)
        {
            int c1 = _orders.Count(o => o.Lt == 1), c2 = _orders.Count(o => o.Lt == 2), c3 = _orders.Count(o => o.Lt == 3), c4 = _orders.Count(o => o.Lt == 4);
            info = $"주문 {_orders.Count}건 · LT1 {c1} / LT2 {c2} / LT3 {c3}" + (c4 > 0 ? $" / LT4 {c4}" : "");
        }
        _filesView.Render(loaded, loaded ? Path.GetFileName(_inputPath) : "", loaded ? _inputPath : "", info, _workDate,
            !string.IsNullOrEmpty(_itemListPath), Path.GetFileName(_itemListPath));
    }

    private void RefreshDatesView()
    {
        var models = new List<LtRowModel>();
        DateTime focusDate = _workDate;
        var activeSlot = _slots.FirstOrDefault(s => s.Lt == _activeLt) ?? _slots.FirstOrDefault();

        foreach (var slot in _slots.OrderBy(s => s.Lt))
        {
            var sr = _result?.Slots.FirstOrDefault(x => x.Slot.Lt == slot.Lt);
            int rowCount = sr?.RowCount ?? 0;
            decimal qty = sr?.TotalQuantity ?? 0;
            DateTime auto = _service?.GetAutoDate(slot.Lt) ?? slot.ReceiptDate;
            var dataDates = _service != null ? _service.GetDataDates(slot.Lt) : new List<(DateTime Date, int Count, decimal Quantity)>();

            string stateText;
            TossBadgeKind stateKind;
            if (!slot.Enabled) { stateText = "미사용"; stateKind = TossBadgeKind.Neutral; }
            else if (rowCount > 0)
            {
                if (slot.ManuallySet) { stateText = "수동 지정"; stateKind = TossBadgeKind.Blue; }
                else if (slot.ReceiptDate.Date != auto) { stateText = "데이터 기준"; stateKind = TossBadgeKind.Blue; }
                else { stateText = "정상"; stateKind = TossBadgeKind.Success; }
            }
            else if (dataDates.Count > 0) { stateText = "입고일 불일치"; stateKind = TossBadgeKind.Warning; }
            else { stateText = "데이터 없음"; stateKind = TossBadgeKind.Neutral; }

            string dataTip = dataDates.Count > 0
                ? "데이터 입고일 " + string.Join(", ", dataDates.Select(d => $"{d.Date:MM-dd}({d.Count}건)"))
                : "데이터 없음";
            string rowTip = $"자동 계산일 {auto:MM-dd}\n{dataTip}" + (slot.ManuallySet ? "\n수동 지정됨" : "");
            string dateTip = $"클릭하면 달력에서 LT{slot.Lt} 입고일을 바꿔요.\n자동 계산일 {auto:MM-dd}\n{dataTip}";

            models.Add(new LtRowModel
            {
                Lt = slot.Lt,
                Enabled = slot.Enabled,
                Active = slot.Lt == _activeLt,
                DateText = FormatDateKr(slot.ReceiptDate),
                DateTooltip = dateTip,
                InfoText = rowCount > 0 ? $"추출 {rowCount}건 · 수량 {DisplayFormat.Number(qty)}" : "",
                ShowInfo = rowCount > 0,
                StateText = stateText,
                StateKind = stateKind,
                HasState = true,
                RowTooltip = rowTip,
                SwitchTooltip = slot.Enabled ? "끄면 이 LT의 입고일로 주문을 추출하지 않아요." : "켜면 이 LT의 입고일로 주문을 추출해요.",
            });
        }

        string detail1 = "", detail2 = "", detailTip = "";
        if (activeSlot != null)
        {
            var d = activeSlot.ReceiptDate.Date;
            focusDate = d;
            var hol = KoreanHolidayService.FindHoliday(d);
            bool early = _earlyClosingDates.Contains(d);
            detail1 = FormatDateKr(d) + (hol != null ? $" · {hol.Name}" : " · 공휴일 없음") + (early ? " · 선마감" : "");

            var gi = GarakMarketService.GetDayInfo(d);
            var parts = new List<string>();
            if (gi.IsSunday) parts.Add("일요일 정기 휴무");
            if (gi.ClosedCategories.Count > 0) parts.Add("가락시장 휴무");
            if (gi.HasEnd) parts.Add("경매 마감");
            if (gi.HasStart) parts.Add("경매 시작");
            var dayOrders = _orders.Where(o => o.ReceiptDate.Date == d).ToList();
            string orderText = dayOrders.Count > 0 ? $"입고 주문 {dayOrders.Count}건" : "입고 주문 없음";
            var assigned = _slots.Where(s => s.Enabled && s.ReceiptDate.Date == d).OrderBy(s => s.Lt).Select(s => $"LT{s.Lt}").ToList();
            detail2 = (parts.Count > 0 ? string.Join(" · ", parts) : "가락시장 특이 일정 없음") + $" · {orderText}"
                + (assigned.Count > 0 ? $" · {string.Join(", ", assigned)} 입고일" : "");

            var lines = new List<string> { FormatDateKr(d) };
            if (hol != null) lines.Add($"공휴일: {hol.Name}");
            if (early) lines.Add("선마감: 사용자 지정일");
            lines.AddRange(gi.Details);
            lines.Add(orderText + (dayOrders.Count > 0 ? $" / 수량 {DisplayFormat.Number(dayOrders.Sum(o => o.Quantity))}" : ""));
            if (assigned.Count > 0) lines.Add(string.Join(", ", assigned) + " 입고일로 지정됨");
            detailTip = string.Join("\n", lines);
        }

        _datesView.Render(models, activeSlot != null && _earlyClosingDates.Contains(focusDate), _service != null ? _workDate : (DateTime?)null,
            _slots, _earlyClosingDates, focusDate,
            _slots.Count > 0 ? $"LT{_activeLt} 입고일 선택 중" : "입고일 달력",
            detail1, detail2, detailTip);
        _datesView.ShowCalendarMonth(_calMonth);
    }

    private void RefreshBuildView()
    {
        var files = new List<(string Name, string Sub)>();
        if (_result != null)
        {
            foreach (var sr in _result.Slots.Where(s => s.Slot.Enabled && s.Rows.Count > 0).OrderBy(s => s.Slot.Lt))
            {
                files.Add((
                    ExportService.BuildFileName(PrefixText, sr.Slot.Lt, sr.Slot.ReceiptDate, UseXlsx),
                    $"LT{sr.Slot.Lt} · {FormatDateKr(sr.Slot.ReceiptDate)} · {sr.Rows.Count}건 / 수량 {DisplayFormat.Number(sr.TotalQuantity)}"));
            }
        }
        _buildView.Render(files, OutputFolder, PrefixText, UseXlsx);
    }

    private void RefreshPreviewView() => _previewView.Render(_result);
    private void RefreshIssuesView() => _issuesView.Render(_result);
    private void RefreshItemCheckView() => _itemView.Render(_itemListPath, _hubItems, _itemComparison);
    private void RefreshLogView() => _logView.Render(_logEntries);

    private void UpdateBottomBar()
    {
        int enabledSlots = _slots.Count(s => s.Enabled);
        int rows = _result?.AllRows.Count ?? 0;
        int files = _result?.Slots.Count(s => s.Slot.Enabled && s.Rows.Count > 0) ?? 0;
        int issues = _result?.Issues.Count ?? 0;

        switch (_step)
        {
            case 0:
                _bottomBar.Configure(showLeft: false, primaryText: "입고일 확인하기", primaryEnabled: _service != null,
                    summary: _service == null ? "주문 파일을 먼저 골라 주세요" : "", summaryColor: Theme.TextMuted);
                break;
            case 1:
                _bottomBar.Configure(showLeft: true, primaryText: "만들 파일 확인하기", primaryEnabled: _service != null,
                    summary: _service == null ? "" : $"입고일 {enabledSlots}개 · {rows}건", summaryColor: Theme.TextSecondary,
                    extraText: issues > 0 ? $"검토 필요 {issues}" : null);
                break;
            case 2:
                _bottomBar.Configure(showLeft: true, primaryText: "업로드 파일 만들기", primaryEnabled: files > 0 && !_exporting,
                    summary: _exporting ? "파일을 만들고 있어요" : files > 0 ? $"파일 {files}개 · {rows}건" : "만들 파일이 없어요",
                    summaryColor: files > 0 && !_exporting ? Theme.TextSecondary : Theme.TextMuted,
                    extraText: null, primaryLoading: _exporting);
                break;
        }
    }

    // ============================================================ files / items loading
    private void BrowseInput()
    {
        if (_activeDialog != null) return;
        CloseDatePopup();
        using var dlg = new OpenFileDialog
        {
            Title = "주문 엑셀 파일 고르기",
            Filter = "Excel 통합 문서 (*.xlsx;*.xls)|*.xlsx;*.xls|모든 파일 (*.*)|*.*",
            InitialDirectory = Directory.Exists(_settings.LastInputDir) ? _settings.LastInputDir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.LastInputDir = Path.GetDirectoryName(dlg.FileName);
        LoadInputFile(dlg.FileName, userInitiated: true, setOutputDefault: true);
    }

    private void LoadInputFile(string path, bool userInitiated, bool setOutputDefault)
    {
        try
        {
            var read = ExcelOrderReader.ReadOrders(path);
            _inputPath = Path.GetFullPath(path);
            _orders = read.Orders;
            _service = new ConversionService(_orders, _mapping, _workDate);
            _slots = _service.CreateDefaultSlots();
            _activeLt = _slots.FirstOrDefault(s => s.Enabled)?.Lt ?? 1;
            var activeSlot = _slots.FirstOrDefault(s => s.Lt == _activeLt);
            _calMonth = activeSlot != null
                ? new DateTime(activeSlot.ReceiptDate.Year, activeSlot.ReceiptDate.Month, 1)
                : new DateTime(_workDate.Year, _workDate.Month, 1);

            if (setOutputDefault || string.IsNullOrWhiteSpace(_settings.OutputFolder))
                _settings.OutputFolder = Path.Combine(Path.GetDirectoryName(_inputPath) ?? "", "output");
            _settings.LastInputDir = Path.GetDirectoryName(_inputPath);
            _settings.LastInputPath = _inputPath;

            Log($"주문 파일을 불러왔어요: {Path.GetFileName(_inputPath)} (주문 {_orders.Count}건)");
            foreach (var w in read.Warnings.Take(8)) Log("  " + w);
            if (read.Warnings.Count > 8) Log($"  외 {read.Warnings.Count - 8}건 경고");

            RecomputeItemComparison();
            RefreshAll();
            SaveSettingsQuiet();

            if (_orders.Count == 0)
                ShowInfoDialog("주문 데이터를 찾지 못했어요", "엑셀 파일 내용을 확인해 주세요.");
        }
        catch (Exception ex)
        {
            Log("주문 파일을 읽지 못했어요: " + ex.Message);
            if (userInitiated) ShowInfoDialog("파일을 읽지 못했어요", ex.Message);
        }
    }

    private void BrowseItems()
    {
        if (_activeDialog != null) return;
        using var dlg = new OpenFileDialog
        {
            Title = "참고 품목리스트 고르기",
            Filter = "Excel 통합 문서 (*.xlsx;*.xls)|*.xlsx;*.xls|모든 파일 (*.*)|*.*",
            InitialDirectory = Directory.Exists(_settings.LastInputDir) ? _settings.LastInputDir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        LoadItemsFile(dlg.FileName, userInitiated: true);
    }

    private void LoadItemsFile(string path, bool userInitiated)
    {
        try
        {
            var read = ExcelOrderReader.ReadItemList(path);
            _itemListPath = Path.GetFullPath(path);
            _hubItems = read.Items;
            _settings.LastItemListPath = _itemListPath;
            Log($"참고 품목리스트를 불러왔어요: {Path.GetFileName(_itemListPath)} ({_hubItems.Count}행)");
            RecomputeItemComparison();
            RefreshAll();
            SaveSettingsQuiet();
        }
        catch (Exception ex)
        {
            Log("품목리스트를 읽지 못했어요: " + ex.Message);
            if (userInitiated) ShowInfoDialog("품목리스트를 읽지 못했어요", ex.Message);
        }
    }

    private void ClearItems()
    {
        _itemListPath = "";
        _hubItems = new List<HubItemRow>();
        _itemComparison = new List<ItemComparisonRow>();
        _settings.LastItemListPath = null;
        Log("참고 품목리스트를 뺐어요");
        RefreshAll();
        SaveSettingsQuiet();
    }

    private void RecomputeItemComparison()
    {
        _itemComparison = _hubItems.Count > 0 && _orders.Count > 0
            ? ItemListMatcher.Compare(_orders, _hubItems)
            : new List<ItemComparisonRow>();
    }

    private void BrowseOutputFolder()
    {
        if (_activeDialog != null) return;
        using var dlg = new FolderBrowserDialog
        {
            Description = "업로드 파일을 저장할 폴더를 고르세요.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        if (Directory.Exists(OutputFolder)) dlg.SelectedPath = OutputFolder;
        else if (Directory.Exists(_settings.LastInputDir)) dlg.SelectedPath = _settings.LastInputDir;
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.OutputFolder = dlg.SelectedPath;
        SaveSettingsQuiet();
        Log("출력 폴더를 바꿨어요: " + dlg.SelectedPath);
        RefreshBuildView();
    }

    // ============================================================ work date / calendar popup
    private static DateTime ClampDate(DateTime d)
    {
        if (d.Year < 2000) return new DateTime(2000, 1, 1);
        if (d.Year > 2099) return new DateTime(2099, 12, 31);
        return d.Date;
    }

    private string FormatDateKr(DateTime date)
    {
        string[] wd = { "일", "월", "화", "수", "목", "금", "토" };
        string s = $"{date.Month}월 {date.Day}일 ({wd[(int)date.DayOfWeek]})";
        return date.Year == _workDate.Year ? s : $"{date.Year}년 {s}";
    }

    private void SetWorkDate(DateTime date)
    {
        date = ClampDate(date);
        _workDate = date;
        if (_service != null)
        {
            _service.WorkDate = date;
            _service.ResetSlotsToAuto(_slots);
            Log($"작업일을 {DisplayFormat.DateWeekday(date)}(으)로 바꿨어요");
            var active = _slots.FirstOrDefault(s => s.Lt == _activeLt);
            if (active != null) _calMonth = new DateTime(active.ReceiptDate.Year, active.ReceiptDate.Month, 1);
        }
        RefreshAll();
    }

    private void ToggleWorkDatePopup()
    {
        if (_datePopup != null) { CloseDatePopup(); return; }
        if (_activeDialog != null) return;
        var popup = new TossCalendarPopup();
        popup.Calendar.SetData(_workDate, _slots, _earlyClosingDates, _workDate);
        popup.Calendar.SetDisplayMonth(_workDate);
        popup.Calendar.DateClicked += date =>
        {
            CloseDatePopup();
            SetWorkDate(date);
        };
        popup.Calendar.MonthChanged += m => { if (_service != null && _slots.Count > 0) { /* 팝오버 내부 이동만 반영 */ } };

        // 작업일 필드 아래에 공간이 있으면 아래에, 없으면 '오늘' 버튼 오른쪽 빈 영역에 띄운다.
        // (달력 라벨이 잘리지 않는 크기라 세로로는 필드 아래에 다 들어가지 않는다.)
        Point fieldTopLeft = PointToClient(_filesView.WorkDateField.PointToScreen(Point.Empty));
        var fieldRect = new Rectangle(fieldTopLeft, _filesView.WorkDateField.Size);
        int gap = 8;
        int maxX = Math.Max(12, ClientSize.Width - popup.Width - 12);
        int maxY = Math.Max(12, ClientSize.Height - popup.Height - 12);
        int x, y;
        if (fieldRect.Bottom + gap + popup.Height <= ClientSize.Height - 12)
        {
            x = Math.Clamp(fieldRect.Left, 12, maxX);
            y = fieldRect.Bottom + gap;
        }
        else if (fieldRect.Right + 96 + popup.Width <= ClientSize.Width - 12)
        {
            x = fieldRect.Right + 96; // '오늘' 버튼(64) + 여백
            y = Math.Clamp(fieldRect.Top, 12, maxY);
        }
        else
        {
            x = Math.Clamp(fieldRect.Left, 12, maxX);
            y = Math.Clamp(fieldRect.Top - popup.Height - gap, 12, maxY);
        }
        popup.Location = new Point(x, y);
        _datePopup = popup;
        Controls.Add(popup);
        popup.BringToFront();
        _popupFilter = new PopupDismissFilter(this, popup);
        Application.AddMessageFilter(_popupFilter);
        popup.Calendar.Focus();
    }

    private void CloseDatePopup()
    {
        if (_datePopup == null) return;
        if (_popupFilter != null)
        {
            Application.RemoveMessageFilter(_popupFilter);
            _popupFilter = null;
        }
        Controls.Remove(_datePopup);
        _datePopup.Dispose();
        _datePopup = null;
    }

    // ============================================================ step 2 events
    private void ActivateLt(int lt, bool enable)
    {
        var slot = _slots.FirstOrDefault(s => s.Lt == lt);
        if (slot == null) return;
        if (enable && !slot.Enabled)
        {
            slot.Enabled = true;
            Log($"LT{lt} 사용");
        }
        _activeLt = lt;
        _calMonth = new DateTime(slot.ReceiptDate.Year, slot.ReceiptDate.Month, 1);
        RefreshAll();
    }

    private void OnLtSwitchChanged(int lt, bool on)
    {
        var slot = _slots.FirstOrDefault(s => s.Lt == lt);
        if (slot == null) return;
        slot.Enabled = on;
        Log($"LT{lt} {(on ? "사용" : "미사용")}");
        if (on)
        {
            _activeLt = lt;
            _calMonth = new DateTime(slot.ReceiptDate.Year, slot.ReceiptDate.Month, 1);
        }
        else if (_activeLt == lt)
        {
            var next = _slots.Where(s => s.Enabled).OrderBy(s => s.Lt).FirstOrDefault();
            if (next != null)
            {
                _activeLt = next.Lt;
                _calMonth = new DateTime(next.ReceiptDate.Year, next.ReceiptDate.Month, 1);
            }
        }
        RefreshAll();
    }

    private void OnCalendarDateClicked(DateTime date)
    {
        var slot = _slots.FirstOrDefault(s => s.Lt == _activeLt);
        if (slot == null) return;
        if (!slot.Enabled)
        {
            slot.Enabled = true;
            Log($"LT{slot.Lt} 사용");
        }
        if (slot.ReceiptDate.Date != date.Date)
        {
            slot.ReceiptDate = date.Date;
            slot.ManuallySet = true;
            Log($"LT{slot.Lt} 입고일을 {DisplayFormat.DateWeekday(date)}(으)로 바꿨어요");
        }
        _calMonth = new DateTime(date.Year, date.Month, 1);
        RefreshAll();
    }

    private void OnAutoCalcRequested()
    {
        if (_service == null) return;
        _service.ResetSlotsToAuto(_slots);
        var active = _slots.FirstOrDefault(s => s.Lt == _activeLt);
        if (active != null) _calMonth = new DateTime(active.ReceiptDate.Year, active.ReceiptDate.Month, 1);
        Log("입고일을 자동 계산일로 되돌렸어요");
        RefreshAll();
    }

    private void OnFitDataRequested()
    {
        if (_service == null) return;
        _service.FitSlotsToData(_slots);
        var active = _slots.FirstOrDefault(s => s.Lt == _activeLt);
        if (active != null) _calMonth = new DateTime(active.ReceiptDate.Year, active.ReceiptDate.Month, 1);
        Log("입고일을 데이터 입고일에 맞췄어요");
        RefreshAll();
    }

    private void OnEarlyCloseToggleRequested()
    {
        var slot = _slots.FirstOrDefault(s => s.Lt == _activeLt);
        var d = (slot?.ReceiptDate.Date ?? _workDate.Date);
        bool mark = !_earlyClosingDates.Contains(d);
        if (mark) _earlyClosingDates.Add(d); else _earlyClosingDates.Remove(d);
        SaveSettingsQuiet();
        Log($"선마감일 {(mark ? "지정" : "해제")}: {DisplayFormat.DateWeekday(d)}");
        RefreshAll();
    }

    // ============================================================ export
    private void DoExport()
    {
        if (_exporting || _activeDialog != null || _result == null) return;
        var exportable = _result.Slots.Where(s => s.Slot.Enabled && s.Rows.Count > 0).OrderBy(s => s.Slot.Lt).ToList();
        if (exportable.Count == 0)
        {
            ShowInfoDialog("만들 파일이 없어요", "입고일을 다시 골라 주세요.", () => GoToStep(1));
            return;
        }
        string dir = OutputFolder;
        if (dir.Length == 0)
        {
            ShowInfoDialog("출력 폴더가 없어요", "폴더 변경으로 저장 위치를 먼저 정해 주세요.");
            return;
        }
        bool xlsx = UseXlsx;
        var existing = exportable
            .Select(s => Path.Combine(dir, ExportService.BuildFileName(PrefixText, s.Slot.Lt, s.Slot.ReceiptDate, xlsx)))
            .Where(File.Exists).Select(Path.GetFileName).Where(n => n != null).Select(n => n!).ToList();
        if (existing.Count > 0)
        {
            ShowConfirmDialog("같은 이름의 파일이 있어요", "새 파일로 덮어쓸까요?", "덮어쓰기",
                () => StartExport(exportable, dir, xlsx), danger: false, lines: existing);
            return;
        }
        StartExport(exportable, dir, xlsx);
    }

    private async void StartExport(List<SlotResult> exportable, string dir, bool xlsx)
    {
        if (_exporting) return;
        _exporting = true;
        UpdateBottomBar();

        var snapshotSlots = exportable.Select(s => new SlotResult
        {
            Slot = new SlotSelection { Lt = s.Slot.Lt, Enabled = true, ReceiptDate = s.Slot.ReceiptDate, ManuallySet = s.Slot.ManuallySet },
            Rows = s.Rows.ToList(),
            ExcludedCount = s.ExcludedCount,
            UnmappedCustomerRows = s.UnmappedCustomerRows,
        }).ToList();
        var snapshot = new ConversionResult
        {
            WorkDate = _result?.WorkDate ?? _workDate,
            Slots = snapshotSlots,
            AllRows = snapshotSlots.SelectMany(s => s.Rows).ToList(),
            Issues = _result?.Issues.ToList() ?? new List<IssueRow>(),
            SourceOrderCount = _result?.SourceOrderCount ?? _orders.Count,
            CoveredSourceCount = _result?.CoveredSourceCount ?? 0,
            UncoveredSourceCount = _result?.UncoveredSourceCount ?? 0,
            ExcludedSourceCount = _result?.ExcludedSourceCount ?? 0,
            UnmappedCustomerRowCount = _result?.UnmappedCustomerRowCount ?? 0,
        };
        string prefix = PrefixText;

        try
        {
            var outcome = await Task.Run(() => ExportService.Export(snapshot, dir, prefix, xlsx));
            _exporting = false;
            foreach (var m in outcome.Messages) Log("  " + m);
            Log($"업로드 파일 {outcome.Files.Count}개를 만들었어요 → {outcome.OutputFolder}");
            RefreshAll();
            ShowExportSuccess(outcome);
        }
        catch (Exception ex)
        {
            _exporting = false;
            Log("파일을 만들지 못했어요: " + ex.Message);
            RefreshAll();
            ShowInfoDialog("파일을 만들지 못했어요", ex.Message + "\n출력 폴더를 확인한 뒤 다시 시도해 주세요.");
        }
    }

    private void ShowExportSuccess(ExportOutcome outcome)
    {
        var opts = new TossDialogOptions
        {
            Title = $"{outcome.Files.Count}개 파일을 만들었어요",
            Lines = outcome.Files.Select(f => $"{f.FileName}  ·  {f.RowCount}건 / 수량 {DisplayFormat.Number(f.TotalQuantity)}").ToList(),
            Footer = "저장 위치  " + outcome.OutputFolder,
        };
        opts.Buttons.Add(new TossDialogButton { Text = "닫기", Variant = TossButtonVariant.Neutral, IsCancel = true });
        opts.Buttons.Add(new TossDialogButton { Text = "폴더 열기", Variant = TossButtonVariant.Primary, IsDefault = true });
        ShowDialog(opts, result =>
        {
            if (result == "폴더 열기") OpenFolder(outcome.OutputFolder);
        });
    }

    private void OpenFolder(string dir)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log("폴더를 열지 못했어요: " + ex.Message);
        }
    }

    // ============================================================ mapping events
    private void OnMappingEdited(int rowIndex, string code, string hub, string? oldCode)
    {
        if (oldCode != null && !oldCode.Equals(code, StringComparison.OrdinalIgnoreCase)) _mapping.Remove(oldCode);
        if (code.Length > 0)
        {
            if (hub.Length > 0) _mapping.Set(code, hub);
            else _mapping.Remove(code);
        }
        SaveMappingQuiet();
        if (_service != null) RefreshAll();
        Log($"거래처 매핑을 바꿨어요: {(code.Length > 0 ? code : "(빈 코드)")} → {(hub.Length > 0 ? hub : "(없음)")}");
        _mappingView.MarkSaved();
    }

    private void OnMappingDeleteRequested(string code)
    {
        string hub = _mapping.Map.TryGetValue(code, out var v) ? v : "";
        ShowConfirmDialog("거래처 매핑을 삭제할까요?", $"{code} · {hub}", "삭제", () =>
        {
            _mapping.Remove(code);
            SaveMappingQuiet();
            _mappingView.Reload(_mapping);
            if (_service != null) RefreshAll();
            Log($"거래처 매핑을 삭제했어요: {code}");
        }, danger: true);
    }

    private void OnMappingResetRequested()
    {
        ShowConfirmDialog("기본값으로 되돌릴까요?", "수정하거나 추가한 매핑은 사라져요.", "되돌리기", () =>
        {
            _mapping.ResetToDefaults();
            SaveMappingQuiet();
            _mappingView.Reload(_mapping);
            if (_service != null) RefreshAll();
            Log("거래처 매핑을 기본값으로 되돌렸어요");
            TossToast.Show(this, "기본값으로 되돌렸어요");
        }, danger: true);
    }

    private void ImportCustomerMap()
    {
        if (_activeDialog != null) return;
        using var dlg = new OpenFileDialog
        {
            Title = "거래처 매핑 불러오기",
            Filter = "매핑 파일 (*.csv;*.json)|*.csv;*.json|모든 파일 (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (dlg.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) _mapping.LoadJson(dlg.FileName, replace: true);
            else _mapping.LoadCsv(dlg.FileName, replace: true);
            SaveMappingQuiet();
            _mappingView.Reload(_mapping);
            if (_service != null) RefreshAll();
            Log($"거래처 매핑을 불러왔어요: {Path.GetFileName(dlg.FileName)} ({_mapping.Map.Count}건)");
            TossToast.Show(this, "매핑을 불러왔어요");
        }
        catch (Exception ex)
        {
            Log("매핑 파일을 읽지 못했어요: " + ex.Message);
            ShowInfoDialog("매핑 파일을 읽지 못했어요", ex.Message);
        }
    }

    private void ExportCustomerMap()
    {
        if (_activeDialog != null) return;
        using var dlg = new SaveFileDialog
        {
            Title = "거래처 매핑 내보내기",
            Filter = "CSV 파일 (*.csv)|*.csv",
            FileName = "거래처매핑.csv",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            _mapping.SaveCsv(dlg.FileName);
            Log("거래처 매핑을 내보냈어요: " + dlg.FileName);
            TossToast.Show(this, "매핑을 내보냈어요");
        }
        catch (Exception ex)
        {
            Log("매핑 파일을 저장하지 못했어요: " + ex.Message);
            ShowInfoDialog("매핑 파일을 저장하지 못했어요", ex.Message);
        }
    }

    private void SaveMappingQuiet()
    {
        try { _mapping.SaveJson(AppSettingsStore.CustomerMapPath); }
        catch (Exception ex) { Log("매핑을 저장하지 못했어요: " + ex.Message); }
    }

    // ============================================================ dialogs
    private void ShowDialog(TossDialogOptions options, Action<string?>? onResult = null)
    {
        if (_activeDialog != null) return;
        CloseDatePopup();
        TossDialogHost? host = null;
        host = new TossDialogHost(this, options, result =>
        {
            if (host != null)
            {
                Controls.Remove(host);
                host.Dispose();
            }
            if (ReferenceEquals(_activeDialog, host)) _activeDialog = null;
            onResult?.Invoke(result);
        });
        _activeDialog = host;
        Controls.Add(host);
        host.BringToFront();
        host.FocusDefault();
    }

    private void ShowInfoDialog(string title, string message, Action? onClose = null)
    {
        var opts = new TossDialogOptions { Title = title, Message = message };
        opts.Buttons.Add(new TossDialogButton { Text = "확인", Variant = TossButtonVariant.Primary, IsDefault = true, IsCancel = true });
        ShowDialog(opts, _ => onClose?.Invoke());
    }

    private void ShowConfirmDialog(string title, string message, string confirmText, Action onConfirm,
        string cancelText = "취소", bool danger = false, IReadOnlyList<string>? lines = null)
    {
        var opts = new TossDialogOptions { Title = title, Message = message, Lines = lines ?? Array.Empty<string>() };
        opts.Buttons.Add(new TossDialogButton { Text = cancelText, Variant = TossButtonVariant.Neutral, IsCancel = true });
        opts.Buttons.Add(new TossDialogButton { Text = confirmText, Variant = danger ? TossButtonVariant.Danger : TossButtonVariant.Primary, IsDefault = true });
        ShowDialog(opts, result =>
        {
            if (result == confirmText) onConfirm();
        });
    }

    // ============================================================ 식자재 매입 업로드 (CJ프레시웨이 · 동원홈푸드 등)
    private void OpenPurchaseView()
    {
        if (_purchaseExporting) { OpenSecondary(_purchaseView); RefreshPurchaseView(); return; }
        if (_purchaseSource == null && !string.IsNullOrWhiteSpace(_settings.PurchaseSourcePath) && File.Exists(_settings.PurchaseSourcePath))
            TryLoadPurchaseSource(_settings.PurchaseSourcePath!, userInitiated: false);
        if (_purchaseDealers == null && !string.IsNullOrWhiteSpace(_settings.DealerCodePath) && File.Exists(_settings.DealerCodePath))
            TryLoadDealerFile(_settings.DealerCodePath!, userInitiated: false);
        OpenSecondary(_purchaseView);
        EvaluatePurchase();
        RefreshPurchaseView();
        FocusPurchaseScrollSoon();
    }

    private void FocusPurchaseScrollSoon()
    {
        BeginInvoke(new Action(() =>
        {
            if (ReferenceEquals(_currentView, _purchaseView)) _purchaseView.FocusScroll();
        }));
    }

    private void EvaluatePurchase()
    {
        _purchaseResult = PurchaseUploadService.Evaluate(_purchaseConfig, _purchaseSource, _purchaseDealers, DateTime.Today);
    }

    private void RefreshPurchaseView()
    {
        if (!ReferenceEquals(_currentView, _purchaseView)) return;
        var srcSummary = _purchaseSource != null ? PurchaseUploadService.SummarizeSource(_purchaseSource) : null;
        var dlSummary = _purchaseDealers != null ? PurchaseUploadService.SummarizeDealers(_purchaseDealers) : null;
        _purchaseView.Render(_purchaseResult, _purchaseConfig, _purchaseSource != null, _purchaseDealers != null,
            srcSummary, dlSummary,
            _purchaseSource?.FilePath ?? "", _purchaseDealers?.FilePath ?? "",
            PurchaseOutputFolder, _purchaseExporting);
    }

    private void OpenPurchaseConfigView()
    {
        if (_purchaseExporting || _activeDialog != null) return;
        OpenSecondary(_purchaseConfigView);
        _purchaseConfigOpen = true;
        _purchaseConfigView.LoadConfig(_purchaseConfig,
            _purchaseSource?.Columns ?? (IReadOnlyList<string>)Array.Empty<string>(),
            _purchaseDealers?.Columns ?? (IReadOnlyList<string>)Array.Empty<string>());
    }

    private void OnPurchaseConfigBack()
    {
        if (!_purchaseConfigOpen)
        {
            CloseSecondary();
            return;
        }
        _purchaseConfigOpen = false;
        OpenSecondary(_purchaseView);
        EvaluatePurchase();
        RefreshPurchaseView();
        FocusPurchaseScrollSoon();
        Log("매입 업로드 설정 편집을 저장하지 않고 돌아왔어요");
    }

    private void OnPurchaseConfigSaved(PurchaseUploadConfig config)
    {
        _purchaseConfig = config.Clone();
        _purchaseConfig.Normalize();
        SavePurchaseConfigQuiet();
        _purchaseConfigOpen = false;
        EvaluatePurchase();
        OpenSecondary(_purchaseView);
        RefreshPurchaseView();
        FocusPurchaseScrollSoon();
        Log("매입 업로드 매입처·컬럼 설정을 저장했어요");
        TossToast.Show(this, "매입 업로드 설정을 저장했어요");
    }

    private void OnPurchaseVendorToggled(string vendorId, bool enabled)
    {
        if (_purchaseExporting) return;
        var vendor = _purchaseConfig.Vendors.FirstOrDefault(v => string.Equals(v.Id, vendorId, StringComparison.OrdinalIgnoreCase));
        if (vendor == null) return;
        vendor.Enabled = enabled;
        SavePurchaseConfigQuiet();
        EvaluatePurchase();
        RefreshPurchaseView();
        Log($"매입처 {(enabled ? "사용" : "미사용")}: {vendor.Name}");
    }

    private void SavePurchaseConfigQuiet()
    {
        try { PurchaseUploadConfigStore.Save(AppSettingsStore.PurchaseConfigPath, _purchaseConfig); }
        catch (Exception ex) { Log("매입 업로드 설정을 저장하지 못했어요: " + ex.Message); }
    }

    private static string InitialDirFor(string? filePath, string? fallbackDir)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
                return Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? "";
        }
        catch { }
        if (!string.IsNullOrWhiteSpace(fallbackDir) && Directory.Exists(fallbackDir)) return fallbackDir!;
        return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    private void BrowsePurchaseSource()
    {
        if (_purchaseExporting || _activeDialog != null) return;
        using var dlg = new OpenFileDialog
        {
            Title = "매입 품목리스트 고르기",
            Filter = "Excel 통합 문서 (*.xlsx;*.xls)|*.xlsx;*.xls|모든 파일 (*.*)|*.*",
            InitialDirectory = InitialDirFor(_settings.PurchaseSourcePath, _settings.LastInputDir),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        TryLoadPurchaseSource(dlg.FileName, userInitiated: true);
    }

    private void TryLoadPurchaseSource(string path, bool userInitiated)
    {
        try
        {
            var table = ExcelTableReader.Read(path, PurchaseUploadService.SourceRequiredHeaders, "품목리스트");
            string full = table.FilePath;
            string prevAuto = "";
            if (_purchaseSource != null)
            {
                string? prevDir = Path.GetDirectoryName(_purchaseSource.FilePath);
                if (!string.IsNullOrEmpty(prevDir)) prevAuto = Path.Combine(prevDir, "output");
            }
            bool userCustomOut = !string.IsNullOrWhiteSpace(_settings.PurchaseOutputFolder)
                                 && !string.Equals(Path.GetFullPath(_settings.PurchaseOutputFolder!), prevAuto, StringComparison.OrdinalIgnoreCase);
            _purchaseSource = table;
            _settings.PurchaseSourcePath = full;
            if (!userCustomOut)
            {
                string? dir = Path.GetDirectoryName(full);
                _settings.PurchaseOutputFolder = string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, "output");
            }
            SaveSettingsQuiet();
            Log($"매입 품목리스트를 불러왔어요: {Path.GetFileName(full)} ({table.Rows.Count}행)");
            EvaluatePurchase();
            RefreshPurchaseView();
        }
        catch (Exception ex)
        {
            Log("매입 품목리스트를 읽지 못했어요: " + ex.Message);
            if (userInitiated) ShowInfoDialog("품목리스트를 읽지 못했어요", ex.Message);
        }
    }

    private void BrowseDealerFile()
    {
        if (_purchaseExporting || _activeDialog != null) return;
        using var dlg = new OpenFileDialog
        {
            Title = "관리처코드 파일 고르기",
            Filter = "Excel 통합 문서 (*.xlsx;*.xls)|*.xlsx;*.xls|모든 파일 (*.*)|*.*",
            InitialDirectory = InitialDirFor(_settings.DealerCodePath, _settings.LastInputDir),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        TryLoadDealerFile(dlg.FileName, userInitiated: true);
    }

    private void TryLoadDealerFile(string path, bool userInitiated)
    {
        try
        {
            var table = ExcelTableReader.Read(path, PurchaseUploadService.DealerRequiredHeaders, "관리처코드");
            _purchaseDealers = table;
            _settings.DealerCodePath = table.FilePath;
            SaveSettingsQuiet();
            Log($"관리처코드 파일을 불러왔어요: {Path.GetFileName(table.FilePath)} ({table.Rows.Count}행)");
            EvaluatePurchase();
            RefreshPurchaseView();
        }
        catch (Exception ex)
        {
            Log("관리처코드 파일을 읽지 못했어요: " + ex.Message);
            if (userInitiated) ShowInfoDialog("관리처코드 파일을 읽지 못했어요", ex.Message);
        }
    }

    private void BrowsePurchaseOutputFolder()
    {
        if (_purchaseExporting || _activeDialog != null) return;
        using var dlg = new FolderBrowserDialog
        {
            Description = "매입 업로드 파일을 저장할 폴더를 고르세요.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        string cur = PurchaseOutputFolder;
        if (Directory.Exists(cur)) dlg.SelectedPath = cur;
        else if (Directory.Exists(_settings.LastInputDir)) dlg.SelectedPath = _settings.LastInputDir;
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.PurchaseOutputFolder = dlg.SelectedPath;
        SaveSettingsQuiet();
        Log("매입 업로드 출력 폴더를 바꿨어요: " + dlg.SelectedPath);
        RefreshPurchaseView();
    }

    private void DoPurchaseExport()
    {
        if (_purchaseExporting || _activeDialog != null) return;
        if (_purchaseSource == null)
        {
            ShowInfoDialog("품목리스트 파일이 없어요", "품목리스트 파일을 먼저 골라 주세요.");
            return;
        }
        if (_purchaseResult == null) return;
        var buildable = _purchaseResult.BuildableVendors.OrderBy(v => v.VendorName, StringComparer.OrdinalIgnoreCase).ToList();
        if (buildable.Count == 0)
        {
            ShowInfoDialog("만들 파일이 없어요", "품목리스트·관리처코드 파일과 매입처 설정을 확인해 주세요.");
            return;
        }
        string dir = PurchaseOutputFolder;
        if (dir.Length == 0)
        {
            ShowInfoDialog("출력 폴더가 없어요", "폴더 변경으로 저장 위치를 먼저 정해 주세요.");
            return;
        }
        var existing = buildable
            .Select(v => Path.Combine(dir, v.FileName))
            .Where(File.Exists).Select(Path.GetFileName).Where(n => !string.IsNullOrEmpty(n)).Select(n => n!).ToList();
        if (existing.Count > 0)
        {
            ShowConfirmDialog("같은 이름의 파일이 있어요", "새 파일로 덮어쓸까요?", "덮어쓰기",
                () => StartPurchaseExport(), danger: false, lines: existing);
            return;
        }
        StartPurchaseExport();
    }

    private async void StartPurchaseExport()
    {
        if (_purchaseExporting || _purchaseResult == null) return;
        _purchaseExporting = true;
        RefreshPurchaseView();
        string dir = PurchaseOutputFolder;
        var snapshot = _purchaseResult;
        try
        {
            var files = await Task.Run(() => PurchaseUploadService.ExportAll(snapshot, dir));
            _purchaseExporting = false;
            foreach (var f in files)
                Log($"매입 업로드 파일을 만들었어요: {f.FileName} ({f.RowCount}행, {f.VendorName})");
            RefreshPurchaseView();
            ShowPurchaseExportSuccess(files, dir);
        }
        catch (Exception ex)
        {
            _purchaseExporting = false;
            Log("매입 업로드 파일을 만들지 못했어요: " + ex.Message);
            RefreshPurchaseView();
            ShowInfoDialog("파일을 만들지 못했어요", ex.Message + "\n출력 폴더를 확인한 뒤 다시 시도해 주세요.");
        }
    }

    private void ShowPurchaseExportSuccess(IReadOnlyList<PurchaseExportFileResult> files, string outputFolder)
    {
        var opts = new TossDialogOptions
        {
            Title = $"{files.Count}개 파일을 만들었어요",
            Lines = files.Select(f => $"{f.FileName}  ·  {f.RowCount}행 ({f.VendorName})").ToList(),
            Footer = "저장 위치  " + outputFolder,
        };
        opts.Buttons.Add(new TossDialogButton { Text = "닫기", Variant = TossButtonVariant.Neutral, IsCancel = true });
        opts.Buttons.Add(new TossDialogButton { Text = "폴더 열기", Variant = TossButtonVariant.Primary, IsDefault = true });
        ShowDialog(opts, result =>
        {
            if (result == "폴더 열기") OpenFolder(outputFolder);
        });
    }

    // ============================================================ settings / log
    private void SaveSettingsQuiet()
    {
        _settings.OutputFolder = (_settings.OutputFolder ?? "").Trim();
        _settings.Prefix ??= "";
        _settings.PurchaseOutputFolder = string.IsNullOrWhiteSpace(_settings.PurchaseOutputFolder) ? null : _settings.PurchaseOutputFolder.Trim();
        _settings.EarlyClosingDates = _earlyClosingDates.OrderBy(x => x).Select(x => x.ToString("yyyy-MM-dd")).ToList();
        AppSettingsStore.Save(_settings);
    }

    private void Log(string message)
    {
        _logEntries.Add((DateTime.Now, message));
        if (_logEntries.Count > 800) _logEntries.RemoveRange(0, _logEntries.Count - 800);
        if (ReferenceEquals(_currentView, _logView)) RefreshLogView();
    }

    // ============================================================ popup dismissal filter
    private sealed class PopupDismissFilter : IMessageFilter
    {
        private readonly MainForm _owner;
        private readonly Control _popup;

        public PopupDismissFilter(MainForm owner, Control popup)
        {
            _owner = owner;
            _popup = popup;
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == 0x0201 || m.Msg == 0x0204 || m.Msg == 0x00A1) // L/R button down, non-client left down
            {
                var rect = _popup.RectangleToScreen(_popup.ClientRectangle);
                if (!rect.Contains(Cursor.Position))
                {
                    _owner.CloseDatePopup();
                }
            }
            else if (m.Msg == 0x0100 && (int)m.WParam == 0x1B) // WM_KEYDOWN VK_ESCAPE
            {
                _owner.CloseDatePopup();
                return true;
            }
            return false;
        }
    }
}
