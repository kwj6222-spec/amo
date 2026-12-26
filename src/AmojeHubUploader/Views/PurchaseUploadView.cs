using System.Drawing.Drawing2D;
using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>
/// 식자재 매입 업로드 파일 만들기 화면.
/// 품목리스트·관리처코드 파일을 고르고, 사용자가 정의한 매입처(대기업 전산)별 컬럼 규칙으로
/// 업로드 엑셀 파일을 만들어 준다. (예: CJ프레시웨이, 동원홈푸드, 푸디스트, 삼성웰스토리)
/// </summary>
public sealed class PurchaseUploadView : SecondaryViewBase
{
    private readonly ToolTip _tip = new() { AutoPopDelay = 12000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };
    private readonly FocusableScrollPanel _scroll;
    private readonly Panel _canvas;
    private readonly PurchaseFileCard _cardSource;
    private readonly PurchaseFileCard _cardDealer;
    private readonly Label _lblVendorsTitle;
    private readonly TossButton _btnEditVendors;
    private readonly Panel _vendorHost;
    private readonly Label _lblNoVendors;
    private readonly Label _lblOut;
    private readonly TossTextField _txtOut;
    private readonly TossButton _btnFolder;
    private readonly Label _lblPreview;
    private readonly TossSegmentedControl _segPreview;
    private readonly Label _lblPreviewSummary;
    private readonly Label _lblPreviewWarn;
    private readonly TossGrid _previewGrid;
    private readonly Label _lblPreviewEmpty;
    private readonly Label _lblMatchesTitle;
    private readonly Label _lblMatchesSummary;
    private readonly TossGrid _matchGrid;
    private readonly TossBottomBar _bottomBar;

    private readonly List<VendorRowPanel> _vendorRows = new();
    private bool _suppressSeg;
    private bool _inLayout;
    private int _lastHostW = -1, _lastHostH = -1;

    private PurchaseUploadResult? _result;
    private PurchaseUploadConfig _config = new();
    private bool _sourceLoaded, _dealersLoaded, _exporting;
    private string _sourcePath = "", _dealerPath = "", _outputFolder = "";
    private PurchaseSourceSummary? _sourceSummary;
    private PurchaseDealerSummary? _dealerSummary;
    private string? _previewVendorId;
    private bool _matchesVisible;
    private int _matchGridHeight = 160;
    private string _previewWarnFull = "";

    public event Action? PickSourceRequested;
    public event Action? PickDealerRequested;
    public event Action? EditVendorsRequested;
    public event Action? FolderChangeRequested;
    public event Action? BuildRequested;
    public event Action<string, bool>? VendorToggled;

    public PurchaseUploadView() : base("식자재 매입 업로드")
    {
        SetSubtitle("CJ프레시웨이 · 동원홈푸드 · 푸디스트 · 삼성웰스토리 등 대기업 전산에 올릴 매입 업로드 엑셀 파일을 만듭니다.");

        _scroll = new FocusableScrollPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Canvas };
        _canvas = new Panel { Location = new Point(0, 0), BackColor = Theme.Canvas };

        _cardSource = new PurchaseFileCard("품목리스트");
        _cardDealer = new PurchaseFileCard("관리처코드");
        _cardSource.PickRequested += () => PickSourceRequested?.Invoke();
        _cardDealer.PickRequested += () => PickDealerRequested?.Invoke();

        _lblVendorsTitle = new Label
        {
            Text = "매입처", Font = Theme.SectionTitle, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false,
        };
        _btnEditVendors = new TossButton
        {
            Text = "매입처 · 컬럼 설정", Variant = TossButtonVariant.Text, Font = Theme.Label, TextColor = Theme.PrimaryText,
            Size = new Size(184, 34),
        };
        _btnEditVendors.Click += (_, _) => EditVendorsRequested?.Invoke();
        _tip.SetToolTip(_btnEditVendors, "매입처를 추가/삭제하거나, 매입처별 출력 컬럼과 변환 규칙을 바꿀 수 있어요.");

        _vendorHost = new Panel { BackColor = Theme.Canvas };
        _lblNoVendors = new Label
        {
            Text = "등록된 매입처가 없어요. [매입처 · 컬럼 설정]에서 매입처를 추가해 주세요.",
            Font = Theme.LabelRegular, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas,
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Visible = false,
        };

        _lblOut = new Label
        {
            Text = "출력 폴더", Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false,
        };
        _txtOut = new TossTextField { ReadOnly = true };
        _btnFolder = new TossButton { Text = "폴더 변경", Variant = TossButtonVariant.Weak, Font = Theme.Label, Size = new Size(112, 48) };
        _btnFolder.Click += (_, _) => FolderChangeRequested?.Invoke();

        _lblPreview = new Label
        {
            Text = "미리보기", Font = Theme.SectionTitle, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false,
        };
        _segPreview = new TossSegmentedControl { Options = Array.Empty<string>(), Font = Theme.Label, Height = 44 };
        _segPreview.SelectedIndexChanged += OnPreviewVendorChanged;
        _lblPreviewSummary = new Label
        {
            Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false,
            AutoEllipsis = true, UseMnemonic = false,
        };
        _lblPreviewWarn = new Label
        {
            Font = Theme.Caption, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas, AutoSize = false,
            AutoEllipsis = true, UseMnemonic = false,
        };
        _previewGrid = new TossGrid { CellPaddingX = 6, ScrollBars = ScrollBars.Vertical };
        _previewGrid.ColumnHeadersHeight = 38;
        _previewGrid.RowTemplate.Height = 40;
        _lblPreviewEmpty = new Label
        {
            Font = Theme.LabelRegular, ForeColor = Theme.TextMuted, BackColor = Theme.Canvas, AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false, Visible = false,
        };

        _lblMatchesTitle = new Label
        {
            Text = "관리처 매칭", Font = Theme.SectionTitle, ForeColor = Theme.TextPrimary, BackColor = Theme.Canvas,
            AutoSize = false, UseMnemonic = false, Visible = false,
        };
        _lblMatchesSummary = new Label
        {
            Font = Theme.Caption, ForeColor = Theme.TextSecondary, BackColor = Theme.Canvas, AutoSize = false,
            TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, UseMnemonic = false, Visible = false,
        };
        _matchGrid = new TossGrid { CellPaddingX = 6, ScrollBars = ScrollBars.Vertical };
        _matchGrid.ColumnHeadersHeight = 38;
        _matchGrid.RowTemplate.Height = 42;
        _matchGrid.AddTextColumn("status", "상태", 80, center: true);
        _matchGrid.AddTextColumn("src", "거래처명(품목리스트)", 280);
        _matchGrid.AddTextColumn("target", "관리처 식당명", 240);
        _matchGrid.AddTextColumn("code", "관리처코드", 130, center: true);
        _matchGrid.AddTextColumn("score", "유사도", 76, right: true);
        _matchGrid.AddTextColumn("rows", "포함 행", 70, right: true);
        _matchGrid.Visible = false;

        _canvas.Controls.AddRange(new Control[]
        {
            _cardSource, _cardDealer, _lblVendorsTitle, _btnEditVendors, _vendorHost, _lblNoVendors,
            _lblOut, _txtOut, _btnFolder,
            _lblPreview, _segPreview, _lblPreviewSummary, _lblPreviewWarn, _previewGrid, _lblPreviewEmpty,
            _lblMatchesTitle, _lblMatchesSummary, _matchGrid,
        });
        _scroll.Controls.Add(_canvas);
        Body.Controls.Add(_scroll);

        _bottomBar = new TossBottomBar();
        Controls.Add(_bottomBar);
        _bottomBar.PrimaryClicked += () => BuildRequested?.Invoke();

        _scroll.ClientSizeChanged += (_, _) =>
        {
            if (_scroll.ClientSize.Width != _lastHostW || _scroll.ClientSize.Height != _lastHostH)
                UpdateLayout();
        };
    }

    public void Render(PurchaseUploadResult? result, PurchaseUploadConfig config, bool sourceLoaded, bool dealersLoaded,
        PurchaseSourceSummary? sourceSummary, PurchaseDealerSummary? dealerSummary,
        string sourcePath, string dealerPath, string outputFolder, bool exporting)
    {
        _result = result;
        _config = config;
        _sourceLoaded = sourceLoaded;
        _dealersLoaded = dealersLoaded;
        _sourceSummary = sourceSummary;
        _dealerSummary = dealerSummary;
        _sourcePath = sourcePath ?? "";
        _dealerPath = dealerPath ?? "";
        _outputFolder = outputFolder ?? "";
        _exporting = exporting;

        // ---- 파일 카드 ----
        string srcInfo, srcFullInfo;
        if (_sourceLoaded && sourceSummary != null)
        {
            var shortParts = new List<string> { $"{sourceSummary.RowCount}행" };
            if (sourceSummary.DateFrom.Length > 0)
                shortParts.Add(sourceSummary.DateFrom == sourceSummary.DateTo
                    ? $"입고일 {sourceSummary.DateFrom[5..]}"
                    : $"입고일 {sourceSummary.DateFrom[5..]}~{sourceSummary.DateTo[5..]}");
            shortParts.Add($"거래처 {sourceSummary.DealerCount}곳");
            if (sourceSummary.HasCodeColumn) shortParts.Add($"코드 없음 {sourceSummary.MissingCodeRows}행");
            srcInfo = string.Join(" · ", shortParts);

            var fullParts = new List<string> { $"{sourceSummary.RowCount}행" };
            if (sourceSummary.DateFrom.Length > 0)
                fullParts.Add(sourceSummary.DateFrom == sourceSummary.DateTo
                    ? $"입고일 {sourceSummary.DateFrom}"
                    : $"입고일 {sourceSummary.DateFrom} ~ {sourceSummary.DateTo}");
            fullParts.Add($"거래처 {sourceSummary.DealerCount}곳");
            if (sourceSummary.HasCodeColumn) fullParts.Add($"대기업품목코드 없음 {sourceSummary.MissingCodeRows}행");
            srcFullInfo = string.Join(" · ", fullParts);
        }
        else
        {
            srcInfo = "입고일자·거래처명 헤더가 있는 품목리스트 엑셀";
            srcFullInfo = srcInfo;
        }
        _cardSource.SetState(_sourceLoaded, _sourceLoaded ? Path.GetFileName(_sourcePath) : "", srcInfo,
            _sourceLoaded ? _sourcePath + "\n" + srcFullInfo : "매입 업로드에 사용할 품목리스트 엑셀을 고릅니다.", _tip);

        bool needsLookup = config.Vendors.Any(v => v.Enabled && v.UsesLookup);
        string dlInfo;
        if (_dealersLoaded && dealerSummary != null)
        {
            var parts = new List<string> { $"관리처 {dealerSummary.RowCount}행", $"식당명 {dealerSummary.NameCount}곳" };
            if (dealerSummary.HasUsageColumn) parts.Add($"사용 {dealerSummary.ActiveCount}행");
            if (!needsLookup) parts.Add("지금 켜진 매입처는 사용하지 않음");
            dlInfo = string.Join(" · ", parts);
        }
        else dlInfo = needsLookup
            ? "식당명·관리처코드 헤더가 있는 관리처코드 엑셀"
            : "관리처 매칭을 쓰는 매입처가 있을 때 필요합니다";
        _cardDealer.SetState(_dealersLoaded, _dealersLoaded ? Path.GetFileName(_dealerPath) : "", dlInfo,
            _dealersLoaded ? _dealerPath + "\n" + dlInfo
                : "관리처 매칭에 사용할 관리처코드 엑셀을 고릅니다.\n식당명·관리처코드 헤더가 필요하고, 사용여부가 '사용'인 행만 매칭합니다.", _tip);

        // ---- 매입처 목록 ----
        _vendorHost.SuspendLayout();
        _vendorHost.Controls.Clear();
        foreach (var r in _vendorRows) r.Dispose();
        _vendorRows.Clear();
        foreach (var vendor in config.Vendors)
        {
            var vr = result?.FindVendor(vendor.Id);
            var row = new VendorRowPanel(vendor, vr, sourceLoaded, _tip);
            row.Switch.CheckedChanged += (_, _) =>
            {
                if (_exporting) return;
                VendorToggled?.Invoke(vendor.Id, row.Switch.Checked);
            };
            row.SelectRequested += id => SelectPreviewVendor(id);
            _vendorRows.Add(row);
            _vendorHost.Controls.Add(row);
        }
        _lblNoVendors.Visible = config.Vendors.Count == 0;
        _vendorHost.ResumeLayout();

        // ---- 미리보기 필터 ----
        var enabledVendors = config.Vendors.Where(v => v.Enabled).ToList();
        if (_previewVendorId == null || enabledVendors.All(v => !string.Equals(v.Id, _previewVendorId, StringComparison.OrdinalIgnoreCase)))
            _previewVendorId = enabledVendors.FirstOrDefault()?.Id;
        _suppressSeg = true;
        _segPreview.Options = enabledVendors.Select(v => v.Name).ToArray();
        int selIdx = enabledVendors.FindIndex(v => string.Equals(v.Id, _previewVendorId, StringComparison.OrdinalIgnoreCase));
        _segPreview.SetSelectedIndexSilent(Math.Max(0, selIdx));
        _suppressSeg = false;
        _segPreview.Visible = enabledVendors.Count > 0;

        _txtOut.Value = _outputFolder;
        _tip.SetToolTip(_txtOut, _outputFolder);
        _tip.SetToolTip(_lblOut, _outputFolder);

        RefreshPreviewContent();
        UpdateLayout();
        UpdateBottomBar();
    }

    public void SetExporting(bool exporting)
    {
        _exporting = exporting;
        UpdateBottomBar();
    }

    /// <summary>화면을 연 직후 마우스 휠 스크롤이 바로 동작하도록 스크롤 영역에 포커스를 준다.</summary>
    public void FocusScroll()
    {
        if (_scroll.CanFocus) _scroll.Focus();
        else _scroll.Select();
    }

    private sealed class FocusableScrollPanel : Panel
    {
        public FocusableScrollPanel()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }
    }

    // ============================================================ preview / matches
    private void OnPreviewVendorChanged(object? sender, EventArgs e)
    {
        if (_suppressSeg) return;
        var enabledVendors = _config.Vendors.Where(v => v.Enabled).ToList();
        int idx = _segPreview.SelectedIndex;
        if (idx < 0 || idx >= enabledVendors.Count) return;
        _previewVendorId = enabledVendors[idx].Id;
        RefreshPreviewContent();
        UpdateLayout();
        UpdateBottomBar();
    }

    private void SelectPreviewVendor(string id)
    {
        var enabledVendors = _config.Vendors.Where(v => v.Enabled).ToList();
        int idx = enabledVendors.FindIndex(v => string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return;
        if (string.Equals(_previewVendorId, id, StringComparison.OrdinalIgnoreCase)) return;
        _previewVendorId = id;
        _suppressSeg = true;
        _segPreview.SetSelectedIndexSilent(idx);
        _suppressSeg = false;
        RefreshPreviewContent();
        UpdateLayout();
        UpdateBottomBar();
    }

    private void RefreshPreviewContent()
    {
        _previewGrid.SuspendLayout();
        _matchGrid.SuspendLayout();
        _previewGrid.Rows.Clear();
        _previewGrid.ClearBadges();
        _previewGrid.Columns.Clear();
        _previewGrid.CurrentCell = null;
        _matchGrid.Rows.Clear();
        _matchGrid.ClearBadges();
        _matchGrid.CurrentCell = null;
        _matchesVisible = false;
        _previewWarnFull = "";

        var enabledVendors = _config.Vendors.Where(v => v.Enabled).ToList();
        if (enabledVendors.Count == 0)
        {
            _lblPreviewSummary.Text = "";
            SetWarn("", Theme.TextMuted);
            ShowPreviewEmpty("사용할 매입처가 없어요. [매입처 · 컬럼 설정]에서 매입처를 켜 주세요.");
            FinishPreviewLayout();
            return;
        }
        var vendor = enabledVendors.FirstOrDefault(v => string.Equals(v.Id, _previewVendorId, StringComparison.OrdinalIgnoreCase)) ?? enabledVendors[0];
        _previewVendorId = vendor.Id;
        var vr = _result?.FindVendor(vendor.Id);

        if (!_sourceLoaded || _result == null || vr == null)
        {
            _lblPreviewSummary.Text = $"{vendor.Name} · 품목리스트 파일을 기다리는 중";
            SetWarn("", Theme.TextMuted);
            ShowPreviewEmpty("품목리스트 파일을 고르면 만들 파일의 내용이 여기에 표시됩니다.");
            FinishPreviewLayout();
            return;
        }

        // 요약 / 경고
        string summary = $"{vendor.Name} · 포함 {vr.IncludedCount}행";
        if (vr.ExcludedCount > 0) summary += $" · 제외 {vr.ExcludedCount}행";
        if (vr.NotMatchedCount > 0) summary += $" · 분류 외 {vr.NotMatchedCount}행";
        summary += $" · 파일명 {vr.FileName}";
        _lblPreviewSummary.Text = summary;
        _tip.SetToolTip(_lblPreviewSummary, summary + "\n분류 기준: " + vendor.FilterSummary + "\n" + string.Join("\n", vr.Warnings));

        var warnParts = new List<string>();
        if (vr.ExcludedByReason.Count > 0)
            warnParts.Add("제외: " + string.Join(", ", vr.ExcludedByReason.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}행")));
        if (vr.Warnings.Count > 0) warnParts.Add(string.Join(" · ", vr.Warnings));
        bool warnImportant = vr.HasErrors || vr.NeedsDealerFile;
        if (warnParts.Count == 0)
            SetWarn(vendor.UsesLookup ? "제외된 행이 없습니다." : "제외된 행이 없습니다.", Theme.TextMuted);
        else
            SetWarn(string.Join("  |  ", warnParts), warnImportant ? Theme.WarningText : Theme.TextMuted);

        // 관리처 매칭 섹션 (첫 번째 lookup 컬럼 기준 결과)
        if (vr.DealerMatches.Count > 0)
        {
            _matchesVisible = true;
            int total = vr.DealerMatches.Count;
            int ok = vr.DealerMatches.Count(m => m.Status == "일치" || m.Status == "유사");
            int check = vr.DealerMatches.Count(m => m.Status == "확인 필요");
            int fail = vr.DealerMatches.Count(m => m.Status == "실패");
            _lblMatchesTitle.Text = "관리처 매칭";
            _lblMatchesSummary.Text = $"거래처 {total}곳 → 관리처 {ok}곳 연결" +
                                      (check > 0 ? $" · 확인 필요 {check}곳" : "") + (fail > 0 ? $" · 실패 {fail}곳" : "");
            _lblMatchesSummary.ForeColor = check + fail > 0 ? Theme.WarningText : Theme.TextSecondary;
            foreach (var m in vr.DealerMatches)
            {
                int idx = _matchGrid.Rows.Add("", m.SourceName, m.MatchedName.Length > 0 ? m.MatchedName : "—",
                    m.MatchedValue, m.Status == "일치" ? "100%" : m.Score > 0 ? $"{m.Score * 100:0}%" : "", m.RowCount.ToString());
                var (badgeText, kind) = m.Status switch
                {
                    "일치" => ("일치", TossBadgeKind.Success),
                    "유사" => ("유사", TossBadgeKind.Blue),
                    "확인 필요" => ("확인 필요", TossBadgeKind.Warning),
                    _ => ("실패", TossBadgeKind.Danger),
                };
                _matchGrid.SetBadge(idx, 0, badgeText, kind);
            }
            _matchGridHeight = 40 + Math.Min(vr.DealerMatches.Count, 6) * 42 + 6;
        }
        else
        {
            _lblMatchesTitle.Visible = false;
            _lblMatchesSummary.Visible = false;
            _matchGrid.Visible = false;
        }

        // 미리보기 그리드
        if (vr.HasErrors)
        {
            ShowPreviewEmpty("설정에 문제가 있어 파일을 만들 수 없어요. 위 안내를 확인해 주세요.");
        }
        else if (vr.NeedsDealerFile)
        {
            ShowPreviewEmpty("관리처코드 파일을 고르면 관리처코드가 채워집니다.");
        }
        else if (vr.IncludedCount == 0)
        {
            ShowPreviewEmpty("만들 수 있는 행이 없어요. 제외 사유를 확인해 주세요.");
        }
        else
        {
            _previewGrid.Visible = true;
            _lblPreviewEmpty.Visible = false;
            for (int i = 0; i < vr.Columns.Count; i++)
            {
                _previewGrid.AddTextColumn("c" + i, vr.Columns[i], 80, right: i < vr.ColumnAsNumbers.Count && vr.ColumnAsNumbers[i]);
            }
            int shown = 0;
            foreach (var row in vr.Rows)
            {
                var vals = new object[vr.Columns.Count];
                for (int i = 0; i < vr.Columns.Count; i++)
                    vals[i] = row.Values.TryGetValue(vr.Columns[i], out var v) ? v : "";
                _previewGrid.Rows.Add(vals);
                if (++shown >= 300) break;
            }
            _previewGrid.ClearSelection();
            _previewGrid.CurrentCell = null;
        }

        FinishPreviewLayout();
    }

    private void FinishPreviewLayout()
    {
        _previewGrid.ResumeLayout();
        _matchGrid.ResumeLayout();
        _lblMatchesTitle.Visible = _matchesVisible;
        _lblMatchesSummary.Visible = _matchesVisible;
        _matchGrid.Visible = _matchesVisible;
    }

    private void ShowPreviewEmpty(string message)
    {
        _previewGrid.Visible = false;
        _lblPreviewEmpty.Visible = true;
        _lblPreviewEmpty.Text = message;
        _tip.SetToolTip(_lblPreviewEmpty, message);
    }

    private void SetWarn(string text, Color color)
    {
        _previewWarnFull = text;
        _lblPreviewWarn.Text = text;
        _lblPreviewWarn.ForeColor = color;
        _tip.SetToolTip(_lblPreviewWarn, text);
    }

    // ============================================================ bottom bar
    private void UpdateBottomBar()
    {
        int enabledCount = _config.Vendors.Count(v => v.Enabled);
        var buildable = _result?.BuildableVendors.ToList() ?? new List<PurchaseVendorResult>();
        bool anyBuildable = buildable.Count > 0;
        bool needsDealerFile = _sourceLoaded && _config.Vendors.Any(v => v.Enabled && v.UsesLookup) && !_dealersLoaded;
        bool hasOutput = !string.IsNullOrWhiteSpace(_outputFolder);
        bool canBuild = !_exporting && anyBuildable && hasOutput;

        string summary;
        Color color = Theme.TextSecondary;
        if (_exporting) { summary = "파일을 만들고 있어요"; }
        else if (!_sourceLoaded) { summary = "품목리스트 파일을 먼저 골라 주세요"; color = Theme.TextMuted; }
        else if (enabledCount == 0) { summary = "사용할 매입처가 없어요"; color = Theme.TextMuted; }
        else if (needsDealerFile) { summary = "관리처코드 파일을 골라 주세요"; color = Theme.TextMuted; }
        else if (!hasOutput) { summary = "출력 폴더를 정해 주세요"; color = Theme.TextMuted; }
        else if (!anyBuildable) { summary = "만들 수 있는 파일이 없어요"; color = Theme.TextMuted; }
        else { summary = $"매입처 {buildable.Count}곳 · {buildable.Sum(v => v.IncludedCount)}행"; }

        _bottomBar.Configure(showLeft: false, primaryText: "매입 업로드 파일 만들기", primaryEnabled: canBuild,
            summary: summary, summaryColor: color, extraText: null, primaryLoading: _exporting);
    }

    // ============================================================ layout
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_bottomBar is null) return;
        int footerH = 80;
        _bottomBar.Bounds = new Rectangle(0, Math.Max(0, Height - footerH), Width, footerH);
        if (Body != null && Body.Height > 0)
            Body.Bounds = new Rectangle(Body.Left, Body.Top, Body.Width, Math.Max(120, Body.Height - footerH));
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

            // 높이는 폭과 무관하게 결정된다.
            int filesH = 112, afterFiles = 22;
            int vendorHeaderH = 36;
            int vendorListH = _config.Vendors.Count == 0 ? 48 : _config.Vendors.Count * 72 - 8;
            int afterVendors = 16;
            int folderBlockH = 22 + 48 + 22;
            int previewHeaderH = 30, segH = 48, summaryH = 22, warnH = 26, previewAreaH = 280, afterPreview = 22;
            int matchesBlockH = _matchesVisible ? 34 + _matchGridHeight + 12 : 0;
            int bottomPad = 16;
            int desiredH = filesH + afterFiles + vendorHeaderH + vendorListH + afterVendors + folderBlockH
                           + previewHeaderH + segH + summaryH + warnH + previewAreaH + afterPreview
                           + matchesBlockH + bottomPad;

            bool needScroll = desiredH > hostH;
            int canvasW = hostW - (needScroll ? SystemInformation.VerticalScrollBarWidth : 0);
            int contentW = canvasW;

            _canvas.SuspendLayout();
            _canvas.Size = new Size(canvasW, Math.Max(desiredH, hostH));
            _scroll.AutoScrollMinSize = new Size(0, desiredH);

            int y = 0;
            // 파일 카드 2개
            int cardW = (contentW - 16) / 2;
            _cardSource.Bounds = new Rectangle(0, y, cardW, filesH);
            _cardDealer.Bounds = new Rectangle(cardW + 16, y, contentW - cardW - 16, filesH);
            y += filesH + afterFiles;

            // 매입처
            _lblVendorsTitle.Bounds = new Rectangle(0, y, 240, 28);
            _btnEditVendors.Bounds = new Rectangle(contentW - 184, y - 3, 184, 34);
            y += vendorHeaderH;
            if (_config.Vendors.Count == 0)
            {
                _vendorHost.Bounds = new Rectangle(0, y, contentW, 0);
                _lblNoVendors.Bounds = new Rectangle(0, y, contentW, 48);
                y += 48;
            }
            else
            {
                _vendorHost.Bounds = new Rectangle(0, y, contentW, vendorListH);
                int ry = 0;
                foreach (var row in _vendorRows)
                {
                    row.Bounds = new Rectangle(0, ry, contentW, 64);
                    ry += 72;
                }
                y += vendorListH;
            }
            y += afterVendors;

            // 출력 폴더
            _lblOut.Bounds = new Rectangle(0, y, 300, 22);
            y += 24;
            _txtOut.Bounds = new Rectangle(0, y, contentW - 112 - 8, 48);
            _btnFolder.Bounds = new Rectangle(contentW - 112, y, 112, 48);
            y += 48 + 22;

            // 미리보기
            _lblPreview.Bounds = new Rectangle(0, y, 240, 28);
            y += previewHeaderH;
            int segW = Math.Max(120, Math.Min(contentW, Math.Max(1, _segPreview.Options.Length) * 116));
            _segPreview.Bounds = new Rectangle(0, y, segW, 44);
            y += segH;
            _lblPreviewSummary.Bounds = new Rectangle(0, y, contentW, 22);
            y += summaryH;
            _lblPreviewWarn.Bounds = new Rectangle(0, y, contentW, 22);
            y += warnH;
            _previewGrid.Bounds = new Rectangle(0, y, contentW, previewAreaH);
            _lblPreviewEmpty.Bounds = new Rectangle(0, y, contentW, 100);
            y += previewAreaH + afterPreview;

            // 관리처 매칭
            if (_matchesVisible)
            {
                _lblMatchesTitle.Bounds = new Rectangle(0, y, 240, 28);
                _lblMatchesSummary.Bounds = new Rectangle(244, y, contentW - 244, 28);
                y += 34;
                _matchGrid.Bounds = new Rectangle(0, y, contentW, _matchGridHeight);
                y += _matchGridHeight + 12;
            }

            ApplyGridWidths();
            _canvas.ResumeLayout();
        }
        finally { _inLayout = false; }
    }

    private void ApplyGridWidths()
    {
        ApplyPreviewGridWidths();
        ApplyMatchGridWidths();
    }

    private void ApplyPreviewGridWidths()
    {
        int totalW = _previewGrid.Width;
        int n = _previewGrid.Columns.Count;
        if (totalW <= 0 || n == 0) return;
        bool vscroll = _previewGrid.Rows.Count * 40 + 40 > _previewGrid.Height;
        int avail = Math.Max(200, totalW - (vscroll ? SystemInformation.VerticalScrollBarWidth : 0));
        var weights = new double[n];
        for (int i = 0; i < n; i++)
        {
            double w = Math.Max(7, Math.Min(22, DisplayWidth(_previewGrid.Columns[i].HeaderText ?? "")));
            int sample = Math.Min(_previewGrid.Rows.Count, 40);
            for (int r = 0; r < sample; r++)
            {
                string val = _previewGrid.Rows[r].Cells[i].Value?.ToString() ?? "";
                w = Math.Max(w, Math.Min(26, DisplayWidth(val)));
            }
            weights[i] = w;
        }
        AssignWidths(_previewGrid, avail, weights);
    }

    private void ApplyMatchGridWidths()
    {
        int totalW = _matchGrid.Width;
        if (totalW <= 0) return;
        bool vscroll = _matchGrid.Rows.Count * 42 + 40 > _matchGrid.Height;
        int avail = Math.Max(300, totalW - (vscroll ? SystemInformation.VerticalScrollBarWidth : 0));
        AssignWidths(_matchGrid, avail, new double[] { 0.10, 0.29, 0.23, 0.16, 0.10, 0.12 });
    }

    private static void AssignWidths(TossGrid grid, int avail, double[] weights)
    {
        int n = grid.Columns.Count;
        if (n == 0) return;
        double sum = 0;
        for (int i = 0; i < n; i++) sum += Math.Max(0.01, weights[Math.Min(i, weights.Length - 1)]);
        int used = 0;
        int minW = 46;
        for (int i = 0; i < n; i++)
        {
            double wt = Math.Max(0.01, weights[Math.Min(i, weights.Length - 1)]);
            int w = i == n - 1 ? avail - used : Math.Max(minW, (int)Math.Round(avail * wt / sum));
            if (i == n - 1) w = Math.Max(minW, w);
            grid.Columns[i].Width = w;
            used += w;
        }
    }

    private static int DisplayWidth(string? s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        int w = 0;
        foreach (char ch in s) w += ch >= 0x2E80 ? 2 : 1;
        return w;
    }

    // ============================================================ nested controls
    private sealed class PurchaseFileCard : Panel
    {
        private readonly Label _lblTitle, _lblName, _lblInfo;
        private readonly TossButton _btn;
        public event Action? PickRequested;

        public PurchaseFileCard(string title)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            _lblTitle = new Label
            {
                Text = title, Font = Theme.Label, ForeColor = Theme.TextSecondary, BackColor = Theme.SurfaceSubtle,
                AutoSize = false, UseMnemonic = false,
            };
            _lblName = new Label
            {
                Font = Theme.SectionTitle, ForeColor = Theme.TextPrimary, BackColor = Theme.SurfaceSubtle,
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
            };
            _lblInfo = new Label
            {
                Font = Theme.Caption, ForeColor = Theme.TextSecondary, BackColor = Theme.SurfaceSubtle,
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
            };
            _btn = new TossButton
            {
                Text = "파일 선택", Variant = TossButtonVariant.Weak, Font = Theme.Label,
                Size = new Size(88, 36), BackColor = Theme.SurfaceSubtle,
            };
            _btn.Click += (_, _) => PickRequested?.Invoke();
            Controls.AddRange(new Control[] { _lblTitle, _lblName, _lblInfo, _btn });
        }

        public void SetState(bool loaded, string fileName, string info, string tooltip, ToolTip tip)
        {
            _lblName.Text = loaded ? fileName : "선택한 파일이 없어요";
            _lblName.ForeColor = loaded ? Theme.TextPrimary : Theme.TextMuted;
            _lblInfo.Text = info;
            _btn.Text = loaded ? "바꾸기" : "파일 선택";
            _btn.Variant = loaded ? TossButtonVariant.Text : TossButtonVariant.Weak;
            _btn.TextColor = loaded ? Theme.PrimaryText : null;
            _btn.Width = loaded ? 76 : 88;
            tip.SetToolTip(this, tooltip);
            tip.SetToolTip(_lblTitle, tooltip);
            tip.SetToolTip(_lblName, tooltip);
            tip.SetToolTip(_lblInfo, tooltip);
            tip.SetToolTip(_btn, tooltip);
            PerformLayout();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_btn is null || _lblTitle is null || _lblName is null || _lblInfo is null) return;
            int w = Width, h = Height;
            if (w <= 0 || h <= 0) return;
            _lblTitle.Bounds = new Rectangle(20, 12, w - 130, 20);
            _lblName.Bounds = new Rectangle(20, 34, w - 130, 28);
            _lblInfo.Bounds = new Rectangle(20, 66, w - 130, 20);
            _btn.Bounds = new Rectangle(w - 20 - _btn.Width, (h - _btn.Height) / 2, _btn.Width, _btn.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Canvas);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(g, Theme.SurfaceSubtle, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.RadiusPanel);
        }
    }

    private sealed class VendorRowPanel : Panel
    {
        public readonly TossSwitch Switch;
        private readonly Label _lblName;
        private readonly Label _lblColumns;
        private readonly TossBadge _badge;
        private readonly string _vendorId;
        public event Action<string>? SelectRequested;

        public VendorRowPanel(PurchaseVendorConfig vendor, PurchaseVendorResult? result, bool sourceLoaded, ToolTip tip)
        {
            _vendorId = vendor.Id;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            Switch = new TossSwitch { BackColor = Theme.SurfaceSubtle };
            Switch.SetCheckedSilent(vendor.Enabled);
            _lblName = new Label
            {
                Text = vendor.Name, Font = Theme.BodyBold, ForeColor = Theme.TextPrimary, BackColor = Theme.SurfaceSubtle,
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Cursor = Cursors.Hand,
            };
            string cols = vendor.Columns.Count > 0 ? string.Join(" · ", vendor.Columns.Select(c => c.Header)) : "(컬럼 없음)";
            _lblColumns = new Label
            {
                Text = vendor.FilterSummary + " · " + cols, Font = Theme.Caption, ForeColor = Theme.TextSecondary, BackColor = Theme.SurfaceSubtle,
                AutoSize = false, AutoEllipsis = true, UseMnemonic = false, Cursor = Cursors.Hand,
            };
            _badge = new TossBadge { BackColor = Theme.SurfaceSubtle, Height = 26 };

            string statusText;
            TossBadgeKind kind;
            if (!vendor.Enabled) { statusText = "미사용"; kind = TossBadgeKind.Neutral; }
            else if (!sourceLoaded || result == null || result.NeedsSourceFile) { statusText = "파일 필요"; kind = TossBadgeKind.Neutral; }
            else if (result.NeedsDealerFile) { statusText = "관리처 파일 필요"; kind = TossBadgeKind.Warning; }
            else if (result.HasErrors) { statusText = "확인 필요"; kind = TossBadgeKind.Warning; }
            else if (result.IncludedCount == 0) { statusText = "만들 수 없음"; kind = TossBadgeKind.Danger; }
            else { statusText = $"{result.IncludedCount}행"; kind = TossBadgeKind.Success; }
            _badge.Set(statusText, kind);

            string rowTip = vendor.Name + "\n분류: " + vendor.FilterSummary + "\n컬럼: " + cols;
            if (result != null)
            {
                rowTip += "\n" + result.FileName + $"\n포함 {result.IncludedCount}행" + (result.ExcludedCount > 0 ? $" · 제외 {result.ExcludedCount}행" : "")
                         + (result.NotMatchedCount > 0 ? $" · 분류 외 {result.NotMatchedCount}행" : "");
                if (result.Warnings.Count > 0) rowTip += "\n" + string.Join("\n", result.Warnings);
            }
            else if (vendor.FilterKeywords.Trim().Length > 0)
            {
                rowTip += "\n(분류 외 행은 이 매입처 파일에 들어가지 않습니다)";
            }
            tip.SetToolTip(this, rowTip);
            tip.SetToolTip(Switch, vendor.Enabled ? "끄면 이 매입처 파일을 만들지 않아요." : "켜면 이 매입처 파일을 만들어요.");
            tip.SetToolTip(_lblName, rowTip + "\n(클릭하면 미리보기를 이 매입처로 바꿔요)");
            tip.SetToolTip(_lblColumns, rowTip);
            tip.SetToolTip(_badge, rowTip);

            Controls.AddRange(new Control[] { Switch, _lblName, _lblColumns, _badge });
            Switch.CheckedChanged += (_, _) => Invalidate();
            _lblName.Click += (_, _) => SelectRequested?.Invoke(_vendorId);
            _lblColumns.Click += (_, _) => SelectRequested?.Invoke(_vendorId);
            Click += (_, _) => SelectRequested?.Invoke(_vendorId);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_lblName is null || _lblColumns is null || _badge is null || Switch is null) return;
            int w = Width;
            Switch.Bounds = new Rectangle(14, 17, 50, 30);
            _badge.Location = new Point(Math.Max(74, w - 14 - _badge.Width), 19);
            int textW = Math.Max(80, _badge.Left - 12 - 74);
            _lblName.Bounds = new Rectangle(74, 10, textW, 24);
            _lblColumns.Bounds = new Rectangle(74, 36, textW, 20);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Canvas);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(g, Theme.SurfaceSubtle, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.RadiusRow);
        }
    }
}
