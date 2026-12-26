using AmojeHubUploader.App.Controls;
using AmojeHubUploader.Core;

namespace AmojeHubUploader.App.Views;

/// <summary>
/// 식자재 매입 업로드 설정 편집 화면 — 매입처 추가/삭제, 매입처별 파일명·형식, 출력 컬럼과 값 규칙을 편집한다.
/// 작업 복사본을 편집하고 [저장]을 눌러야 실제 설정에 반영된다. (← 뒤로 가면 저장하지 않고 취소)
/// </summary>
public sealed class PurchaseConfigView : SecondaryViewBase
{
    private static readonly string[] KindKeys =
    {
        PurchaseColumnKinds.Source, PurchaseColumnKinds.Constant, PurchaseColumnKinds.Lookup, PurchaseColumnKinds.Template,
    };
    private static readonly string[] KindLabels = { "원본 컬럼", "고정값", "관리처 매칭", "문자 조합" };

    private readonly ToolTip _tip = new() { AutoPopDelay = 15000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };

    // left — 매입처 목록
    private readonly Label _lblVendors;
    private readonly Panel _vendorListPanel;
    private readonly TossButton _btnAddVendor;
    private readonly TossButton _btnRemoveVendor;
    private readonly Dictionary<string, TossButton> _vendorButtons = new();

    // right — 매입처 기본 정보
    private readonly Label _lblVName, _lblVPattern, _lblVPatternHint, _lblVExt, _lblVEnabled, _lblVFilterCol, _lblVFilterKw;
    private readonly TossTextField _txtVName, _txtVPattern, _txtVFilterCol, _txtVFilterKw;
    private readonly TossSegmentedControl _segExt;
    private readonly TossSwitch _swEnabled;

    // right — 컬럼 목록
    private readonly Label _lblColumns;
    private readonly TossButton _btnAddCol, _btnDelCol, _btnUpCol, _btnDownCol;
    private readonly TossGrid _grid;

    // right — 선택한 컬럼 설정 카드
    private readonly RoundedPanel _colCard;
    private readonly Label _lblColTitle;
    private readonly Label _lblHeader, _lblKind, _lblSrcCol, _lblSrcFmt, _lblConst, _lblTpl;
    private readonly Label _lblLkSrc, _lblLkTarget, _lblLkReturn, _lblLkMin;
    private readonly TossTextField _txtHeader, _txtSrcCol, _txtSrcFmt, _txtConst, _txtTpl;
    private readonly TossTextField _txtLkSrc, _txtLkTarget, _txtLkReturn, _txtLkMin;
    private readonly TossSegmentedControl _segKind;
    private readonly Label _lblSwNumber, _lblSwSkip, _lblSwBracket, _lblKindHint;
    private readonly TossSwitch _swNumber, _swSkip, _swBracket;

    // bottom
    private readonly Label _lblMessage;
    private readonly TossButton _btnDefaults, _btnSave;

    private const string DefaultHint = "변경 내용은 [저장]을 눌러야 반영됩니다. (← 뒤로 가면 저장하지 않고 돌아갑니다.)";

    private PurchaseUploadConfig _work = new();
    private List<string> _sourceColumns = new();
    private List<string> _dealerColumns = new();
    private string? _selectedVendorId;
    private int _selectedColumnIndex = -1;
    private readonly List<TossButton> _vendorBtnList = new();
    private bool _binding;
    private bool _bindingGrid;

    public event Action<PurchaseUploadConfig>? SaveRequested;

    public PurchaseConfigView() : base("매입처 · 컬럼 설정")
    {
        SetSubtitle("매입처를 추가·삭제하고, 품목명 분류 태그와 매입처별 출력 컬럼·값 규칙을 바꿀 수 있어요.");

        // ---------- left: vendor list ----------
        _lblVendors = MakeLabel("매입처", Theme.SectionTitle, Theme.TextPrimary);
        _vendorListPanel = new Panel { AutoScroll = true, BackColor = Theme.Canvas };
        _btnAddVendor = new TossButton { Text = "매입처 추가", Variant = TossButtonVariant.Weak, Font = Theme.Label, TextColor = Theme.PrimaryText, Size = new Size(122, 36) };
        _btnRemoveVendor = new TossButton { Text = "선택 삭제", Variant = TossButtonVariant.DangerText, Font = Theme.Label, TextColor = Theme.DangerText, Size = new Size(118, 36) };
        _btnAddVendor.Click += (_, _) => AddVendor();
        _btnRemoveVendor.Click += (_, _) => RemoveSelectedVendor();
        _vendorListPanel.ClientSizeChanged += (_, _) => LayoutVendorButtons();

        // ---------- right: vendor fields ----------
        _lblVName = MakeLabel("매입처 이름", Theme.Caption, Theme.TextSecondary);
        _lblVFilterCol = MakeLabel("분류 컬럼", Theme.Caption, Theme.TextSecondary);
        _lblVFilterKw = MakeLabel("포함 키워드 (대소문자 무시 · 쉼표로 여러 개)", Theme.Caption, Theme.TextSecondary);
        _lblVPattern = MakeLabel("파일명 규칙 (확장자 제외)", Theme.Caption, Theme.TextSecondary);
        _lblVPatternHint = MakeLabel("토큰: {매입처} {오늘} {시작일} {종료일}  ·  날짜 예: {오늘:yyMMdd}", Theme.Micro, Theme.TextMuted);
        _txtVName = new TossTextField { Height = 36, MaxLength = 40 };
        _txtVFilterCol = new TossTextField { Height = 36, MaxLength = 40 };
        _txtVFilterKw = new TossTextField { Height = 36, MaxLength = 120 };
        _txtVPattern = new TossTextField { Height = 36, MaxLength = 120 };
        _lblVExt = MakeLabel("파일 형식", Theme.Caption, Theme.TextSecondary);
        _segExt = new TossSegmentedControl { Options = new[] { "xlsx", "xls" }, Font = Theme.Label, Height = 34, Width = 150 };
        _lblVEnabled = MakeLabel("사용", Theme.Caption, Theme.TextSecondary);
        _swEnabled = new TossSwitch();
        _tip.SetToolTip(_txtVFilterCol, "매입처를 나눌 기준 컬럼입니다. (예: 품목명)\n이 컬럼 값에 포함 키워드가 하나라도 있어야 이 매입처 파일에 들어갑니다.");
        _tip.SetToolTip(_txtVFilterKw, "매입처 분류 키워드. 쉼표로 여러 개(OR) 쓸 수 있고 대소문자를 구분하지 않습니다.\n예: (c)  →  품목명에 (C) 또는 (c)가 들어간 행만 이 매입처 대상\n비우면 분류하지 않고 모든 행을 대상으로 합니다.");

        _txtVName.InputTextChanged += (_, _) =>
        {
            if (_binding) return;
            var v = SelectedVendor; if (v == null) return;
            v.Name = _txtVName.Value;
            if (_vendorButtons.TryGetValue(v.Id, out var btn)) btn.Text = string.IsNullOrWhiteSpace(v.Name) ? "(이름 없음)" : v.Name;
            SetMessage("", false);
        };
        _txtVFilterCol.InputTextChanged += (_, _) =>
        {
            if (_binding) return;
            var v = SelectedVendor; if (v == null) return;
            v.FilterColumn = _txtVFilterCol.Value;
            SetMessage("", false);
        };
        _txtVFilterKw.InputTextChanged += (_, _) =>
        {
            if (_binding) return;
            var v = SelectedVendor; if (v == null) return;
            v.FilterKeywords = _txtVFilterKw.Value;
            SetMessage("", false);
        };
        _txtVPattern.InputTextChanged += (_, _) =>
        {
            if (_binding) return;
            var v = SelectedVendor; if (v == null) return;
            v.FileNamePattern = _txtVPattern.Value;
            SetMessage("", false);
        };
        _segExt.SelectedIndexChanged += (_, _) =>
        {
            if (_binding) return;
            var v = SelectedVendor; if (v == null) return;
            v.Extension = _segExt.SelectedIndex == 1 ? "xls" : "xlsx";
        };
        _swEnabled.CheckedChanged += (_, _) =>
        {
            if (_binding) return;
            var v = SelectedVendor; if (v == null) return;
            v.Enabled = _swEnabled.Checked;
        };

        // ---------- right: columns ----------
        _lblColumns = MakeLabel("컬럼 (순서대로)", Theme.BodyBold, Theme.TextPrimary);
        _btnAddCol = MakeSmall("컬럼 추가", 84, TossButtonVariant.Weak, Theme.PrimaryText);
        _btnDelCol = MakeSmall("삭제", 56, TossButtonVariant.DangerText, Theme.DangerText);
        _btnUpCol = MakeSmall("위로", 52, TossButtonVariant.Text, Theme.TextSecondary);
        _btnDownCol = MakeSmall("아래로", 60, TossButtonVariant.Text, Theme.TextSecondary);
        _btnAddCol.Click += (_, _) => AddColumn();
        _btnDelCol.Click += (_, _) => RemoveSelectedColumn();
        _btnUpCol.Click += (_, _) => MoveSelectedColumn(-1);
        _btnDownCol.Click += (_, _) => MoveSelectedColumn(1);

        _grid = new TossGrid { CellPaddingX = 6, RowTemplate = { Height = 42 }, ColumnHeadersHeight = 36, ScrollBars = ScrollBars.Vertical };
        _grid.AddTextColumn("order", "순서", 46, center: true);
        _grid.AddTextColumn("header", "헤더명", 124);
        _grid.AddTextColumn("kind", "종류", 96, center: true);
        _grid.AddTextColumn("summary", "설정 요약", 400);
        _grid.AddTextColumn("num", "숫자", 56, center: true);
        _grid.AddTextColumn("skip", "빈값 제외", 78, center: true);
        _grid.SelectionChanged += (_, _) => OnGridSelectionChanged();

        // ---------- right: column editor card ----------
        _colCard = new RoundedPanel { BackColor = Theme.SurfaceSubtle, Radius = 14 };
        _lblColTitle = MakeLabel("선택한 컬럼 설정", Theme.BodyBold, Theme.TextPrimary, Theme.SurfaceSubtle);
        _lblHeader = MakeSmallLabel("헤더명", Theme.SurfaceSubtle);
        _txtHeader = new TossTextField { Height = 40, MaxLength = 60, BackColor = Theme.SurfaceSubtle };
        _txtHeader.Input.BackColor = Theme.SurfaceMuted;
        _lblKind = MakeSmallLabel("값 종류", Theme.SurfaceSubtle);
        _segKind = new TossSegmentedControl { Options = KindLabels, Font = Theme.Label, Height = 36, Width = 430, BackColor = Theme.SurfaceSubtle };

        _lblSrcCol = MakeSmallLabel("원본 컬럼", Theme.SurfaceSubtle);
        _txtSrcCol = MakeColField();
        _lblSrcFmt = MakeSmallLabel("날짜 서식 (비우면 원본 그대로)", Theme.SurfaceSubtle);
        _txtSrcFmt = MakeColField();
        _lblConst = MakeSmallLabel("고정값", Theme.SurfaceSubtle);
        _txtConst = MakeColField();
        _lblTpl = MakeSmallLabel("템플릿", Theme.SurfaceSubtle);
        _txtTpl = MakeColField();
        _lblLkSrc = MakeSmallLabel("기준 컬럼 (품목리스트)", Theme.SurfaceSubtle);
        _txtLkSrc = MakeColField();
        _lblLkTarget = MakeSmallLabel("대상 컬럼 (관리처 파일)", Theme.SurfaceSubtle);
        _txtLkTarget = MakeColField();
        _lblLkReturn = MakeSmallLabel("가져올 컬럼", Theme.SurfaceSubtle);
        _txtLkReturn = MakeColField();
        _lblLkMin = MakeSmallLabel("최소 유사도(0~1)", Theme.SurfaceSubtle);
        _txtLkMin = MakeColField();
        _lblSwNumber = MakeSmallLabel("숫자로 저장", Theme.SurfaceSubtle);
        _lblSwSkip = MakeSmallLabel("비어 있으면 행 제외", Theme.SurfaceSubtle);
        _lblSwBracket = MakeSmallLabel("괄호 코드 사용", Theme.SurfaceSubtle);
        _swNumber = new TossSwitch { BackColor = Theme.SurfaceSubtle };
        _swSkip = new TossSwitch { BackColor = Theme.SurfaceSubtle };
        _swBracket = new TossSwitch { BackColor = Theme.SurfaceSubtle };
        _lblKindHint = MakeLabel("", Theme.Caption, Theme.TextSecondary, Theme.SurfaceSubtle);

        _colCard.Controls.AddRange(new Control[]
        {
            _lblColTitle, _lblKindHint, _lblHeader, _txtHeader, _lblKind, _segKind,
            _lblSrcCol, _txtSrcCol, _lblSrcFmt, _txtSrcFmt,
            _lblConst, _txtConst, _lblTpl, _txtTpl,
            _lblLkSrc, _txtLkSrc, _lblLkTarget, _txtLkTarget, _lblLkReturn, _txtLkReturn, _lblLkMin, _txtLkMin,
            _lblSwNumber, _swNumber, _lblSwSkip, _swSkip, _lblSwBracket, _swBracket,
        });

        _txtHeader.InputTextChanged += (_, _) => EditColumn(c => c.Header = _txtHeader.Value, updateHeader: true);
        _segKind.SelectedIndexChanged += (_, _) =>
        {
            if (_binding) return;
            var c = SelectedColumn; if (c == null) return;
            int idx = Math.Clamp(_segKind.SelectedIndex, 0, KindKeys.Length - 1);
            c.Kind = KindKeys[idx];
            UpdateKindVisibility();
            UpdateGridRow(_selectedColumnIndex);
            SetMessage("", false);
        };
        _txtSrcCol.InputTextChanged += (_, _) => EditColumn(c => c.SourceColumn = _txtSrcCol.Value);
        _txtSrcFmt.InputTextChanged += (_, _) => EditColumn(c => c.DateFormat = _txtSrcFmt.Value);
        _txtConst.InputTextChanged += (_, _) => EditColumn(c => c.Value = _txtConst.Value);
        _txtTpl.InputTextChanged += (_, _) => EditColumn(c => c.Template = _txtTpl.Value);
        _txtLkSrc.InputTextChanged += (_, _) => EditColumn(c => c.SourceColumn = _txtLkSrc.Value);
        _txtLkTarget.InputTextChanged += (_, _) => EditColumn(c => c.TargetColumn = _txtLkTarget.Value);
        _txtLkReturn.InputTextChanged += (_, _) => EditColumn(c => c.ReturnColumn = _txtLkReturn.Value);
        _txtLkMin.InputTextChanged += (_, _) =>
        {
            if (_binding) return;
            var c = SelectedColumn; if (c == null) return;
            if (double.TryParse(_txtLkMin.Value.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double d))
            {
                if (d < 0 || d > 1) { SetMessage("최소 유사도는 0~1 사이 숫자로 입력해 주세요. (예: 0.55)", true); return; }
                c.MinSimilarity = d;
                UpdateGridRow(_selectedColumnIndex);
                SetMessage("", false);
            }
            else
            {
                SetMessage("최소 유사도는 0~1 사이 숫자로 입력해 주세요. (예: 0.55)", true);
            }
        };
        _swNumber.CheckedChanged += (_, _) =>
        {
            if (_binding) return;
            var c = SelectedColumn; if (c == null) return;
            c.AsNumber = _swNumber.Checked;
            UpdateGridRow(_selectedColumnIndex);
        };
        _swSkip.CheckedChanged += (_, _) =>
        {
            if (_binding) return;
            var c = SelectedColumn; if (c == null) return;
            c.SkipRowIfEmpty = _swSkip.Checked;
            UpdateGridRow(_selectedColumnIndex);
        };
        _swBracket.CheckedChanged += (_, _) =>
        {
            if (_binding) return;
            var c = SelectedColumn; if (c == null) return;
            c.FallbackBracketCode = _swBracket.Checked;
            UpdateGridRow(_selectedColumnIndex);
        };

        // bottom
        _lblMessage = MakeLabel("", Theme.Caption, Theme.TextSecondary);
        _btnDefaults = new TossButton { Text = "기본값으로", Variant = TossButtonVariant.Weak, Font = Theme.Label, TextColor = Theme.PrimaryText, Size = new Size(108, 36) };
        _btnSave = new TossButton { Text = "저장", Variant = TossButtonVariant.Primary, Font = Theme.Label, Size = new Size(96, 36) };
        _btnDefaults.Click += (_, _) => LoadDefaults();
        _btnSave.Click += (_, _) => TrySave();

        // tip texts
        _tip.SetToolTip(_txtSrcCol, "품목리스트 컬럼 이름을 적어 주세요. (공백/대소문자 차이는 무시합니다)");
        _tip.SetToolTip(_txtSrcFmt, "날짜 컬럼 출력 서식. 비우면 원본 그대로.\n예: yyyyMMdd, yyyy-MM-dd, yyyy/MM/dd, MM/dd (월/일은 대문자 MM)");
        _tip.SetToolTip(_txtConst, "모든 행에 같은 값을 넣습니다. 예: 사업장코드 221565");
        _tip.SetToolTip(_txtTpl, "값을 이어 붙입니다. {컬럼명} 또는 {컬럼명:날짜서식}\n예: {입고일자:MM/dd}{거래처명}");
        _tip.SetToolTip(_segKind, "원본 컬럼: 품목리스트 값 그대로/날짜 서식 변환\n고정값: 모든 행에 같은 값\n관리처 매칭: 거래처명과 비슷한 식당명의 관리처코드 등 가져오기\n문자 조합: 여러 값을 붙여 만들기");
        _tip.SetToolTip(_txtLkTarget, "관리처코드 파일에서 비교할 컬럼 이름 (예: 식당명)");
        _tip.SetToolTip(_txtLkReturn, "관리처코드 파일에서 실제로 가져올 컬럼 이름 (예: 관리처코드)");
        _tip.SetToolTip(_txtLkMin, "0~1 사이. 기본 0.55. 비슷한 후보가 2개 이상이면 자동 확정하지 않고 '확인 필요'로 표시합니다.");
        _tip.SetToolTip(_txtVPattern, "파일명 규칙(확장자 제외). 사용 가능한 토큰: {매입처}, {오늘}, {시작일}, {종료일}\n날짜 서식 지정 예: {오늘:yyMMdd}\n기본값: {매입처}_매입업로드_{오늘}");
        _tip.SetToolTip(_swNumber, "켜면 엑셀에 숫자 셀로 저장합니다. (수량·주문량 등)");
        _tip.SetToolTip(_swSkip, "켜면 이 컬럼 값이 비어 있는 행은 출력 파일에서 제외합니다. (예: 상품코드 없음, 관리처 매칭 실패)");
        _tip.SetToolTip(_swBracket, "원본 컬럼 값이 비어 있으면 품목명 안의 괄호 숫자를 대신 사용합니다.\n예: 품목명 '(C) [439627] ★4팩발주 …' → 값 439627\n(대기업품목코드가 비어 있는 행 보완용)");

        // 컨트롤은 모두 본문(Body) 안에 배치한다. (좌표는 Body 기준)
        Body.Controls.AddRange(new Control[]
        {
            _lblVendors, _vendorListPanel, _btnAddVendor, _btnRemoveVendor,
            _lblVName, _txtVName, _lblVFilterCol, _txtVFilterCol, _lblVFilterKw, _txtVFilterKw,
            _lblVPattern, _txtVPattern, _lblVPatternHint, _lblVExt, _segExt, _lblVEnabled, _swEnabled,
            _lblColumns, _btnAddCol, _btnDelCol, _btnUpCol, _btnDownCol, _grid, _colCard,
            _lblMessage, _btnDefaults, _btnSave,
        });
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (Body is null || _lblVendors is null) return;
        LayoutEditor();
    }

    // ============================================================ public API
    public void LoadConfig(PurchaseUploadConfig config, IEnumerable<string>? sourceColumns, IEnumerable<string>? dealerColumns)
    {
        _work = config.Clone();
        _work.Normalize();
        _sourceColumns = (sourceColumns ?? Array.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        _dealerColumns = (dealerColumns ?? Array.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        _selectedVendorId = _work.Vendors.FirstOrDefault()?.Id;
        _selectedColumnIndex = _work.Vendors.FirstOrDefault()?.Columns.Count > 0 ? 0 : -1;
        _binding = true;
        _bindingGrid = true;
        RebuildVendorList();
        BindVendorFields();
        RebuildGrid();
        _binding = false;
        _bindingGrid = false;
        BindColumnFields();
        SetMessage(DefaultHint, false);
        UpdateColumnButtons();
        LayoutEditor();
    }

    // ============================================================ helpers
    private PurchaseVendorConfig? SelectedVendor
        => _selectedVendorId == null ? null : _work.Vendors.FirstOrDefault(v => v.Id == _selectedVendorId);

    private PurchaseColumnConfig? SelectedColumn
    {
        get
        {
            var v = SelectedVendor;
            if (v == null || _selectedColumnIndex < 0 || _selectedColumnIndex >= v.Columns.Count) return null;
            return v.Columns[_selectedColumnIndex];
        }
    }

    private static Label MakeLabel(string text, Font font, Color color, Color? back = null) => new()
    {
        Text = text, Font = font, ForeColor = color, BackColor = back ?? Theme.Canvas,
        AutoSize = false, UseMnemonic = false, AutoEllipsis = true,
    };

    private static Label MakeSmallLabel(string text, Color back) => new()
    {
        Text = text, Font = Theme.Caption, ForeColor = Theme.TextSecondary, BackColor = back,
        AutoSize = false, UseMnemonic = false, AutoEllipsis = true,
    };

    private static TossButton MakeSmall(string text, int width, TossButtonVariant variant, Color color)
        => new() { Text = text, Variant = variant, Font = Theme.Label, TextColor = color, Size = new Size(width, 30) };

    private static TossTextField MakeColField() => new() { Height = 38, BackColor = Theme.SurfaceSubtle };

    private void SetMessage(string text, bool error)
    {
        string shown = string.IsNullOrEmpty(text) ? DefaultHint : text;
        _lblMessage.Text = shown;
        _lblMessage.ForeColor = error ? Theme.DangerText : (string.IsNullOrEmpty(text) ? Theme.TextMuted : Theme.TextSecondary);
        _tip.SetToolTip(_lblMessage, shown);
    }

    // ============================================================ vendor list
    private void RebuildVendorList()
    {
        foreach (var b in _vendorBtnList) b.Dispose();
        _vendorBtnList.Clear();
        _vendorButtons.Clear();
        foreach (var v in _work.Vendors)
        {
            string id = v.Id;
            bool sel = id == _selectedVendorId;
            var btn = new TossButton
            {
                Text = string.IsNullOrWhiteSpace(v.Name) ? "(이름 없음)" : v.Name,
                Variant = sel ? TossButtonVariant.Weak : TossButtonVariant.Text,
                Font = Theme.Label,
                TextAlign = ContentAlignment.MiddleLeft,
                TextColor = sel ? Theme.PrimaryText : Theme.TextSecondary,
                Height = 38,
                Width = 200,
            };
            btn.Click += (_, _) => SelectVendor(id);
            _vendorBtnList.Add(btn);
            _vendorButtons[id] = btn;
            _vendorListPanel.Controls.Add(btn);
        }
        _vendorListPanel.AutoScrollMinSize = new Size(0, _vendorBtnList.Count * 44);
        LayoutVendorButtons();
    }

    private void LayoutVendorButtons()
    {
        if (_vendorListPanel is null || _vendorBtnList is null) return;
        int w = _vendorListPanel.ClientSize.Width;
        if (w <= 0) return;
        bool needScroll = _vendorBtnList.Count * 44 > _vendorListPanel.ClientSize.Height;
        int bw = Math.Max(120, w - (needScroll ? SystemInformation.VerticalScrollBarWidth : 0) - 2);
        for (int i = 0; i < _vendorBtnList.Count; i++)
        {
            _vendorBtnList[i].Bounds = new Rectangle(0, i * 44, bw, 38);
        }
    }

    private void SelectVendor(string id)
    {
        if (_selectedVendorId == id) return;
        _selectedVendorId = id;
        var v = SelectedVendor;
        _selectedColumnIndex = v != null && v.Columns.Count > 0 ? 0 : -1;
        _binding = true;
        _bindingGrid = true;
        RebuildVendorList();
        BindVendorFields();
        RebuildGrid();
        _binding = false;
        _bindingGrid = false;
        BindColumnFields();
        UpdateColumnButtons();
        SetMessage("", false);
    }

    private void AddVendor()
    {
        string id;
        do { id = "vendor-" + Guid.NewGuid().ToString("N")[..8]; } while (_work.Vendors.Any(v => v.Id == id));
        var v = new PurchaseVendorConfig
        {
            Id = id, Name = "새 매입처", Enabled = true,
            FileNamePattern = PurchaseUploadRules.DefaultFileNamePattern, Extension = "xlsx",
        };
        v.Columns.Add(new PurchaseColumnConfig
        {
            Header = "새 컬럼", Kind = PurchaseColumnKinds.Source,
            SourceColumn = _sourceColumns.FirstOrDefault() ?? "입고일자",
        });
        _work.Vendors.Add(v);
        _selectedVendorId = id;
        _selectedColumnIndex = 0;
        _binding = true; _bindingGrid = true;
        RebuildVendorList(); BindVendorFields(); RebuildGrid();
        _binding = false; _bindingGrid = false;
        BindColumnFields(); UpdateColumnButtons();
        SetMessage("새 매입처를 추가했습니다. 이름과 컬럼을 확인한 뒤 [저장]을 눌러 주세요.", false);
        LayoutEditor();
        _txtVName.FocusInput();
        _txtVName.SelectAll();
    }

    private void RemoveSelectedVendor()
    {
        var v = SelectedVendor;
        if (v == null) return;
        int idx = _work.Vendors.IndexOf(v);
        _work.Vendors.Remove(v);
        var next = _work.Vendors.Count == 0 ? null : _work.Vendors[Math.Min(idx, _work.Vendors.Count - 1)];
        _selectedVendorId = next?.Id;
        _selectedColumnIndex = next != null && next.Columns.Count > 0 ? 0 : -1;
        _binding = true; _bindingGrid = true;
        RebuildVendorList(); BindVendorFields(); RebuildGrid();
        _binding = false; _bindingGrid = false;
        BindColumnFields(); UpdateColumnButtons();
        SetMessage($"매입처 '{v.Name}'을(를) 목록에서 뺐습니다. [저장]을 눌러야 반영됩니다.", false);
    }

    private void BindVendorFields()
    {
        var v = SelectedVendor;
        bool has = v != null;
        _txtVName.Enabled = has;
        _txtVFilterCol.Enabled = has;
        _txtVFilterKw.Enabled = has;
        _txtVPattern.Enabled = has;
        _segExt.Enabled = has;
        _swEnabled.Enabled = has;
        bool old = _binding;
        _binding = true;
        _txtVName.Value = v?.Name ?? "";
        _txtVFilterCol.Value = v?.FilterColumn ?? "";
        _txtVFilterKw.Value = v?.FilterKeywords ?? "";
        _txtVPattern.Value = v?.FileNamePattern ?? "";
        _segExt.SetSelectedIndexSilent(v != null && v.Extension == "xls" ? 1 : 0);
        _swEnabled.SetCheckedSilent(v?.Enabled ?? false);
        _binding = old;
    }

    // ============================================================ columns grid
    private void RebuildGrid()
    {
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.ClearBadges();
        var v = SelectedVendor;
        if (v != null)
        {
            for (int i = 0; i < v.Columns.Count; i++)
            {
                var c = v.Columns[i];
                _grid.Rows.Add((i + 1).ToString(), c.Header, PurchaseColumnKinds.Label(c.Kind), c.Summary,
                    c.AsNumber ? "예" : "—", c.SkipRowIfEmpty ? "예" : "—");
            }
        }
        _grid.ResumeLayout();
        _grid.ClearSelection();
        if (v != null && _selectedColumnIndex >= 0 && _selectedColumnIndex < v.Columns.Count)
        {
            _grid.CurrentCell = _grid.Rows[_selectedColumnIndex].Cells[0];
            _grid.Rows[_selectedColumnIndex].Selected = true;
            try { _grid.FirstDisplayedScrollingRowIndex = Math.Clamp(_selectedColumnIndex, 0, Math.Max(0, _selectedColumnIndex)); } catch { }
        }
        else
        {
            _grid.CurrentCell = null;
        }
    }

    private void OnGridSelectionChanged()
    {
        if (_bindingGrid) return;
        int idx = _grid.CurrentRow?.Index ?? -1;
        var v = SelectedVendor;
        if (v == null || idx < 0 || idx >= v.Columns.Count) return;
        if (idx == _selectedColumnIndex) return;
        _selectedColumnIndex = idx;
        BindColumnFields();
        UpdateColumnButtons();
    }

    private void UpdateGridRow(int idx)
    {
        var v = SelectedVendor;
        if (v == null || idx < 0 || idx >= v.Columns.Count || idx >= _grid.Rows.Count) return;
        var c = v.Columns[idx];
        var row = _grid.Rows[idx];
        row.Cells[0].Value = (idx + 1).ToString();
        row.Cells[1].Value = c.Header;
        row.Cells[2].Value = PurchaseColumnKinds.Label(c.Kind);
        row.Cells[3].Value = c.Summary;
        row.Cells[4].Value = c.AsNumber ? "예" : "—";
        row.Cells[5].Value = c.SkipRowIfEmpty ? "예" : "—";
        _grid.InvalidateRow(idx);
    }

    private void RefreshGridOrder()
    {
        var v = SelectedVendor;
        if (v == null) return;
        _bindingGrid = true;
        for (int i = 0; i < v.Columns.Count && i < _grid.Rows.Count; i++)
        {
            _grid.Rows[i].Cells[0].Value = (i + 1).ToString();
        }
        _bindingGrid = false;
    }

    private void UpdateColumnButtons()
    {
        var v = SelectedVendor;
        bool hasVendor = v != null;
        bool hasCol = SelectedColumn != null;
        _btnAddCol.Enabled = hasVendor;
        _btnDelCol.Enabled = hasCol;
        _btnUpCol.Enabled = hasCol && _selectedColumnIndex > 0;
        _btnDownCol.Enabled = hasCol && v != null && _selectedColumnIndex < v.Columns.Count - 1;
        _btnRemoveVendor.Enabled = hasVendor;
        _colCard.Visible = hasCol;
    }

    // ============================================================ column editing
    private void EditColumn(Action<PurchaseColumnConfig> apply, bool updateHeader = false)
    {
        if (_binding) return;
        var c = SelectedColumn;
        if (c == null) return;
        apply(c);
        UpdateGridRow(_selectedColumnIndex);
        SetMessage("", false);
    }

    private void BindColumnFields()
    {
        var c = SelectedColumn;
        bool has = c != null;
        if (!has)
        {
            _colCard.Visible = false;
            return;
        }
        _colCard.Visible = true;
        bool old = _binding;
        _binding = true;
        _txtHeader.Value = c!.Header;
        int kindIdx = Array.IndexOf(KindKeys, c.Kind);
        _segKind.SetSelectedIndexSilent(Math.Max(0, kindIdx));
        _txtSrcCol.Value = c.SourceColumn;
        _txtSrcFmt.Value = c.DateFormat;
        _txtConst.Value = c.Value;
        _txtTpl.Value = c.Template;
        _txtLkSrc.Value = c.SourceColumn;
        _txtLkTarget.Value = c.TargetColumn;
        _txtLkReturn.Value = c.ReturnColumn;
        _txtLkMin.Value = c.MinSimilarity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        _swNumber.SetCheckedSilent(c.AsNumber);
        _swSkip.SetCheckedSilent(c.SkipRowIfEmpty);
        _swBracket.SetCheckedSilent(c.FallbackBracketCode);
        _binding = old;
        UpdateKindVisibility();
        UpdateColumnButtons();
    }

    private void UpdateKindVisibility()
    {
        var c = SelectedColumn;
        if (c == null) return;
        string kind = c.Kind;
        bool src = kind == PurchaseColumnKinds.Source;
        bool con = kind == PurchaseColumnKinds.Constant;
        bool lk = kind == PurchaseColumnKinds.Lookup;
        bool tpl = kind == PurchaseColumnKinds.Template;

        _lblSrcCol.Visible = _txtSrcCol.Visible = src;
        _lblSrcFmt.Visible = _txtSrcFmt.Visible = src;
        _lblSwBracket.Visible = _swBracket.Visible = src;
        _lblConst.Visible = _txtConst.Visible = con;
        _lblTpl.Visible = _txtTpl.Visible = tpl;
        _lblLkSrc.Visible = _txtLkSrc.Visible = lk;
        _lblLkTarget.Visible = _txtLkTarget.Visible = lk;
        _lblLkReturn.Visible = _txtLkReturn.Visible = lk;
        _lblLkMin.Visible = _txtLkMin.Visible = lk;

        string srcCols = _sourceColumns.Count > 0 ? string.Join(", ", _sourceColumns) : "(품목리스트 파일을 먼저 불러오면 목록을 툴팁으로 볼 수 있어요)";
        string dlCols = _dealerColumns.Count > 0 ? string.Join(", ", _dealerColumns) : "(관리처코드 파일을 먼저 불러오면 목록을 툴팁으로 볼 수 있어요)";
        _tip.SetToolTip(_txtSrcCol, "품목리스트 컬럼 이름 (공백/대소문자 무시)\n사용 가능: " + srcCols);
        _tip.SetToolTip(_txtLkSrc, "품목리스트 기준 컬럼 이름 (보통 거래처명)\n사용 가능: " + srcCols);
        _tip.SetToolTip(_txtTpl, "값을 이어 붙입니다. {컬럼명} 또는 {컬럼명:날짜서식}\n예: {입고일자:MM/dd}{거래처명}\n품목리스트 컬럼: " + srcCols);
        _tip.SetToolTip(_txtLkTarget, "관리처 파일에서 비교할 컬럼 이름 (예: 식당명)\n관리처 파일 컬럼: " + dlCols);
        _tip.SetToolTip(_txtLkReturn, "관리처 파일에서 실제로 가져올 컬럼 이름 (예: 관리처코드)\n관리처 파일 컬럼: " + dlCols);

        _lblKindHint.Text = kind switch
        {
            PurchaseColumnKinds.Source => "품목리스트의 같은 이름 컬럼을 그대로 가져옵니다. 날짜 서식은 비우면 원본 그대로(예: 20261228), 예: yyyyMMdd · yyyy-MM-dd · MM/dd",
            PurchaseColumnKinds.Constant => "모든 행에 같은 값을 넣습니다. 예: 사업장코드 221565",
            PurchaseColumnKinds.Lookup => "거래처명과 비슷한 관리처 식당명을 찾아 그 행의 관리처코드를 가져옵니다. 실패하거나 애매한 행은 제외됩니다.",
            PurchaseColumnKinds.Template => "값을 이어 붙입니다. 예: {입고일자:MM/dd}{거래처명} → 12/28AMO) ...",
            _ => "",
        };
        _tip.SetToolTip(_lblKindHint, _lblKindHint.Text);
    }

    private void AddColumn()
    {
        var v = SelectedVendor;
        if (v == null) return;
        string header = "새 컬럼";
        int n = 2;
        while (v.Columns.Any(c => string.Equals(c.Header, header, StringComparison.OrdinalIgnoreCase)))
            header = "새 컬럼 " + n++;
        v.Columns.Add(new PurchaseColumnConfig
        {
            Header = header, Kind = PurchaseColumnKinds.Source,
            SourceColumn = _sourceColumns.FirstOrDefault() ?? "입고일자",
        });
        _selectedColumnIndex = v.Columns.Count - 1;
        _binding = true; _bindingGrid = true;
        RebuildGrid();
        _binding = false; _bindingGrid = false;
        BindColumnFields();
        UpdateColumnButtons();
        SetMessage("컬럼을 추가했습니다. 아래에서 이름과 규칙을 정한 뒤 [저장]을 눌러 주세요.", false);
        _txtHeader.FocusInput();
        _txtHeader.SelectAll();
    }

    private void RemoveSelectedColumn()
    {
        var v = SelectedVendor;
        var c = SelectedColumn;
        if (v == null || c == null) return;
        int idx = _selectedColumnIndex;
        v.Columns.RemoveAt(idx);
        _selectedColumnIndex = v.Columns.Count == 0 ? -1 : Math.Min(idx, v.Columns.Count - 1);
        _binding = true; _bindingGrid = true;
        RebuildGrid();
        _binding = false; _bindingGrid = false;
        BindColumnFields();
        UpdateColumnButtons();
        SetMessage($"컬럼 '{c.Header}'을(를) 뺐습니다. [저장]을 눌러야 반영됩니다.", false);
    }

    private void MoveSelectedColumn(int delta)
    {
        var v = SelectedVendor;
        if (v == null || _selectedColumnIndex < 0) return;
        int to = _selectedColumnIndex + delta;
        if (to < 0 || to >= v.Columns.Count) return;
        (v.Columns[_selectedColumnIndex], v.Columns[to]) = (v.Columns[to], v.Columns[_selectedColumnIndex]);
        _selectedColumnIndex = to;
        _binding = true; _bindingGrid = true;
        RebuildGrid();
        _binding = false; _bindingGrid = false;
        BindColumnFields();
        UpdateColumnButtons();
        SetMessage("", false);
    }

    // ============================================================ defaults / save
    private void LoadDefaults()
    {
        _work = PurchaseUploadConfig.CreateDefault();
        _selectedVendorId = _work.Vendors.FirstOrDefault()?.Id;
        _selectedColumnIndex = 0;
        _binding = true; _bindingGrid = true;
        RebuildVendorList(); BindVendorFields(); RebuildGrid();
        _binding = false; _bindingGrid = false;
        BindColumnFields(); UpdateColumnButtons();
        SetMessage("기본 매입처 구성(CJ프레시웨이 · 동원홈푸드 · 푸디스트 · 삼성웰스토리)으로 되돌렸습니다. [저장]을 눌러야 반영됩니다.", false);
        LayoutEditor();
    }

    private void TrySave()
    {
        // 1) 기본 검증
        if (_work.Vendors.Count == 0)
        {
            SetMessage("매입처를 1곳 이상 추가해 주세요.", true);
            return;
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in _work.Vendors)
        {
            string name = (v.Name ?? "").Trim();
            if (name.Length == 0) { SetMessage("매입처 이름을 입력해 주세요.", true); FocusVendorField(v, _txtVName); return; }
            if (!names.Add(name)) { SetMessage($"매입처 이름이 겹칩니다: {name}", true); FocusVendorField(v, _txtVName); return; }
            if (v.GetFilterKeywords().Count > 0 && string.IsNullOrWhiteSpace(v.FilterColumn))
            {
                SetMessage($"매입처 '{name}'에 분류 키워드를 쓰려면 분류 컬럼을 입력해 주세요. (예: 품목명)", true);
                FocusVendorField(v, _txtVFilterCol); return;
            }
            if (v.Columns.Count == 0) { SetMessage($"매입처 '{name}'에 컬럼이 없습니다. 컬럼을 1개 이상 추가해 주세요.", true); FocusVendorField(v, _btnAddCol); return; }
            var headers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < v.Columns.Count; i++)
            {
                var c = v.Columns[i];
                string header = (c.Header ?? "").Trim();
                if (header.Length == 0) { SetMessage($"'{name}' {i + 1}번째 컬럼의 헤더명을 입력해 주세요.", true); FocusColumn(v, i, _txtHeader); return; }
                if (!headers.Add(header)) { SetMessage($"'{name}'에 같은 헤더명이 두 번 있습니다: {header}", true); FocusColumn(v, i, _txtHeader); return; }
                switch (c.Kind)
                {
                    case PurchaseColumnKinds.Source:
                        if (string.IsNullOrWhiteSpace(c.SourceColumn)) { SetMessage($"'{name}'의 '{header}' 컬럼에 원본 컬럼 이름을 입력해 주세요.", true); FocusColumn(v, i, _txtSrcCol); return; }
                        break;
                    case PurchaseColumnKinds.Lookup:
                        if (string.IsNullOrWhiteSpace(c.SourceColumn)) { SetMessage($"'{name}'의 '{header}' 컬럼에 기준 컬럼(품목리스트)을 입력해 주세요.", true); FocusColumn(v, i, _txtLkSrc); return; }
                        if (string.IsNullOrWhiteSpace(c.TargetColumn)) { SetMessage($"'{name}'의 '{header}' 컬럼에 대상 컬럼(관리처 파일)을 입력해 주세요.", true); FocusColumn(v, i, _txtLkTarget); return; }
                        if (string.IsNullOrWhiteSpace(c.ReturnColumn)) { SetMessage($"'{name}'의 '{header}' 컬럼에 가져올 컬럼을 입력해 주세요.", true); FocusColumn(v, i, _txtLkReturn); return; }
                        break;
                    case PurchaseColumnKinds.Template:
                        if (string.IsNullOrWhiteSpace(c.Template)) { SetMessage($"'{name}'의 '{header}' 컬럼에 템플릿을 입력해 주세요. 예: {{입고일자:MM/dd}}{{거래처명}}", true); FocusColumn(v, i, _txtTpl); return; }
                        break;
                }
            }
        }
        // 현재 선택된 컬럼의 최소 유사도 입력값 검증 (텍스트가 아직 모델에 반영되지 않았을 수 있음)
        var selCol = SelectedColumn;
        if (selCol != null && selCol.Kind == PurchaseColumnKinds.Lookup)
        {
            if (!double.TryParse(_txtLkMin.Value.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double d) || d < 0 || d > 1)
            {
                SetMessage("최소 유사도는 0~1 사이 숫자로 입력해 주세요. (예: 0.55)", true);
                _txtLkMin.FocusInput();
                _txtLkMin.SelectAll();
                return;
            }
            selCol.MinSimilarity = d;
        }
        _work.Normalize();
        SaveRequested?.Invoke(_work.Clone());
    }

    private void FocusVendorField(PurchaseVendorConfig v, Control target)
    {
        string keepMsg = _lblMessage.Text;
        Color keepColor = _lblMessage.ForeColor;
        if (_selectedVendorId != v.Id) SelectVendor(v.Id);
        SetMessage(keepMsg == DefaultHint ? "" : keepMsg, keepColor == Theme.DangerText);
        if (keepColor == Theme.DangerText) { _lblMessage.Text = keepMsg; _lblMessage.ForeColor = keepColor; }
        if (target is TossTextField tf) { tf.FocusInput(); tf.SelectAll(); }
    }

    private void FocusColumn(PurchaseVendorConfig v, int colIndex, Control target)
    {
        string keepMsg = _lblMessage.Text;
        Color keepColor = _lblMessage.ForeColor;
        if (_selectedVendorId != v.Id) SelectVendor(v.Id);
        if (colIndex >= 0 && colIndex < _grid.Rows.Count)
        {
            _bindingGrid = true;
            _grid.CurrentCell = _grid.Rows[colIndex].Cells[0];
            _grid.Rows[colIndex].Selected = true;
            _bindingGrid = false;
            _selectedColumnIndex = colIndex;
            BindColumnFields();
            UpdateColumnButtons();
        }
        SetMessage(keepMsg == DefaultHint ? "" : keepMsg, keepColor == Theme.DangerText);
        if (keepColor == Theme.DangerText) { _lblMessage.Text = keepMsg; _lblMessage.ForeColor = keepColor; }
        if (target is TossTextField tf) { tf.FocusInput(); tf.SelectAll(); }
    }

    // ============================================================ layout
    private void LayoutEditor()
    {
        if (Body is null || _lblVendors is null || Body.Width <= 0) return;
        int W = Body.Width, H = Body.Height;
        const int LW = 250, Gap = 20;
        int RX = LW + Gap;
        int RW = Math.Max(300, W - RX);

        // bottom row (좌우 버튼을 같은 높이에 맞춘다)
        int cardY = 288;
        int bottomY = Math.Min(cardY + 180 + 10, Math.Max(0, H - 42));

        // left
        _lblVendors.Bounds = new Rectangle(0, 0, LW, 22);
        _vendorListPanel.Bounds = new Rectangle(0, 26, LW, Math.Max(80, bottomY - 10 - 26));
        _btnAddVendor.Bounds = new Rectangle(0, bottomY, 122, 36);
        _btnRemoveVendor.Bounds = new Rectangle(LW - 118, bottomY, 118, 36);
        LayoutVendorButtons();

        // right row 1: name + filter column + filter keywords
        const int nameW = 230, filterW = 170, fieldGap = 16;
        int f2x = RX + nameW + fieldGap;
        int f3x = f2x + filterW + fieldGap;
        int f3w = Math.Max(120, RX + RW - f3x);
        _lblVName.Bounds = new Rectangle(RX, 0, nameW, 16);
        _txtVName.Bounds = new Rectangle(RX, 16, nameW, 36);
        _lblVFilterCol.Bounds = new Rectangle(f2x, 0, filterW, 16);
        _txtVFilterCol.Bounds = new Rectangle(f2x, 16, filterW, 36);
        _lblVFilterKw.Bounds = new Rectangle(f3x, 0, f3w, 16);
        _txtVFilterKw.Bounds = new Rectangle(f3x, 16, f3w, 36);

        // right row 2: filename pattern + format + enabled switch
        const int segW = 150, enabledW = 40, swW = 50, between = 16, groupGap = 14;
        int swX = RX + RW - swW;
        int enX = swX - between - enabledW;
        int segX = enX - groupGap - segW;
        int patW = Math.Max(160, segX - 24 - RX);
        _lblVPattern.Bounds = new Rectangle(RX, 58, patW, 16);
        _txtVPattern.Bounds = new Rectangle(RX, 74, patW, 36);
        _lblVPatternHint.Bounds = new Rectangle(RX, 110, patW, 14);
        _lblVExt.Bounds = new Rectangle(segX, 58, segW, 16);
        _segExt.Bounds = new Rectangle(segX, 74, segW, 34);
        _lblVEnabled.Bounds = new Rectangle(enX, 80, enabledW, 18);
        _swEnabled.Bounds = new Rectangle(swX, 74, swW, 30);

        // right row 3: columns grid
        _lblColumns.Bounds = new Rectangle(RX, 130, 220, 22);
        int bx = RX + RW;
        _btnDownCol.Bounds = new Rectangle(bx - 60, 129, 60, 28); bx -= 60 + 4;
        _btnUpCol.Bounds = new Rectangle(bx - 52, 129, 52, 28); bx -= 52 + 4;
        _btnDelCol.Bounds = new Rectangle(bx - 56, 129, 56, 28); bx -= 56 + 4;
        _btnAddCol.Bounds = new Rectangle(bx - 84, 129, 84, 28);
        _grid.Bounds = new Rectangle(RX, 158, RW, 124);

        int[] fixedCols = { 46, 124, 96, 400, 56, 78 };
        bool vscroll = _work.Vendors.Any(v => v.Id == _selectedVendorId && v.Columns.Count > 2);
        int gridAvail = Math.Max(200, RW - (vscroll ? SystemInformation.VerticalScrollBarWidth : 0));
        int other = fixedCols[0] + fixedCols[1] + fixedCols[2] + fixedCols[4] + fixedCols[5];
        int summaryW = Math.Max(160, gridAvail - other);
        for (int i = 0; i < _grid.Columns.Count && i < fixedCols.Length; i++)
            _grid.Columns[i].Width = i == 3 ? summaryW : fixedCols[i];

        // column edit card
        _colCard.Bounds = new Rectangle(RX, cardY, RW, 180);
        LayoutColumnCard(RW);

        // bottom row
        _btnSave.Bounds = new Rectangle(W - 96, bottomY, 96, 36);
        _btnDefaults.Bounds = new Rectangle(W - 96 - 8 - 108, bottomY, 108, 36);
        _lblMessage.Bounds = new Rectangle(RX, bottomY + 9, Math.Max(80, W - 96 - 8 - 108 - 12 - RX), 20);
    }

    private void LayoutColumnCard(int cardW)
    {
        // card-relative coordinates (카드 높이 180)
        _lblColTitle.Bounds = new Rectangle(14, 6, 240, 20);
        _lblHeader.Bounds = new Rectangle(14, 30, 160, 16);
        _txtHeader.Bounds = new Rectangle(14, 46, 170, 38);
        _lblKind.Bounds = new Rectangle(196, 30, 200, 16);
        _segKind.Bounds = new Rectangle(196, 44, 430, 36);

        // row B: labels at y=88, fields at y=104 (height 36)
        const int ly = 88, fy = 104;
        _lblSrcCol.Bounds = new Rectangle(14, ly, 196, 16);
        _txtSrcCol.Bounds = new Rectangle(14, fy, 196, 36);
        _lblSrcFmt.Bounds = new Rectangle(222, ly, 212, 16);
        _txtSrcFmt.Bounds = new Rectangle(222, fy, 180, 36);
        _lblSwBracket.Bounds = new Rectangle(442, ly, 110, 16);
        _swBracket.Bounds = new Rectangle(556, fy - 8, 50, 30);

        _lblConst.Bounds = new Rectangle(14, ly, 220, 16);
        _txtConst.Bounds = new Rectangle(14, fy, 320, 36);

        _lblTpl.Bounds = new Rectangle(14, ly, 420, 16);
        _txtTpl.Bounds = new Rectangle(14, fy, 520, 36);

        _lblLkSrc.Bounds = new Rectangle(14, ly, 138, 16);
        _txtLkSrc.Bounds = new Rectangle(14, fy, 138, 36);
        _lblLkTarget.Bounds = new Rectangle(162, ly, 138, 16);
        _txtLkTarget.Bounds = new Rectangle(162, fy, 138, 36);
        _lblLkReturn.Bounds = new Rectangle(310, ly, 138, 16);
        _txtLkReturn.Bounds = new Rectangle(310, fy, 138, 36);
        _lblLkMin.Bounds = new Rectangle(458, ly, 120, 16);
        _txtLkMin.Bounds = new Rectangle(458, fy, 110, 36);

        // row C: switches + hint
        _lblSwNumber.Bounds = new Rectangle(14, 148, 84, 18);
        _swNumber.Bounds = new Rectangle(102, 140, 50, 30);
        _lblSwSkip.Bounds = new Rectangle(166, 148, 130, 18);
        _swSkip.Bounds = new Rectangle(298, 140, 50, 30);
        _lblKindHint.Bounds = new Rectangle(360, 146, Math.Max(80, cardW - 374), 26);
        _lblKindHint.AutoEllipsis = true;
    }
}
