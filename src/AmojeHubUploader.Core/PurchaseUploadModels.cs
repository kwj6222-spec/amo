using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AmojeHubUploader.Core;

/// <summary>매입 업로드 컬럼 값을 만드는 방법.</summary>
public static class PurchaseColumnKinds
{
    public const string Source = "source";       // 품목리스트 원본 컬럼 (날짜 서식 변환 선택)
    public const string Constant = "constant";   // 고정값
    public const string Lookup = "lookup";       // 관리처코드 파일에서 식당명 유사 매칭 후 값 가져오기
    public const string Template = "template";   // 문자 조합 (예: {입고일자:MM/dd}{거래처명})

    public static readonly string[] All = { Source, Constant, Lookup, Template };

    public static string Label(string? kind) => kind switch
    {
        Source => "원본 컬럼",
        Constant => "고정값",
        Lookup => "관리처 매칭",
        Template => "문자 조합",
        _ => "원본 컬럼",
    };
}

/// <summary>매입 업로드 파일의 출력 컬럼 1개 설정.</summary>
public sealed class PurchaseColumnConfig
{
    /// <summary>출력 엑셀의 헤더 이름.</summary>
    public string Header { get; set; } = "";
    /// <summary>source / constant / lookup / template</summary>
    public string Kind { get; set; } = PurchaseColumnKinds.Source;
    /// <summary>원본 컬럼 / 관리처 매칭 기준 컬럼(품목리스트 쪽).</summary>
    public string SourceColumn { get; set; } = "";
    /// <summary>원본 컬럼이 날짜일 때 출력 서식. 비우면 원본 그대로. 예: yyyyMMdd, yyyy-MM-dd, MM/dd</summary>
    public string DateFormat { get; set; } = "";
    /// <summary>고정값.</summary>
    public string Value { get; set; } = "";
    /// <summary>문자 조합 템플릿. 예: {입고일자:MM/dd}{거래처명}</summary>
    public string Template { get; set; } = "";
    /// <summary>관리처 파일에서 비교할 컬럼(식당명).</summary>
    public string TargetColumn { get; set; } = "식당명";
    /// <summary>관리처 파일에서 실제로 가져올 컬럼(관리처코드).</summary>
    public string ReturnColumn { get; set; } = "관리처코드";
    /// <summary>비슷한 이름으로 인정할 최소 유사도(0~1).</summary>
    public double MinSimilarity { get; set; } = PurchaseUploadRules.DefaultMinSimilarity;
    /// <summary>엑셀에 숫자 셀로 저장할지.</summary>
    public bool AsNumber { get; set; }
    /// <summary>이 컬럼 값이 비어 있으면 그 행을 출력 파일에서 제외할지.</summary>
    public bool SkipRowIfEmpty { get; set; }
    /// <summary>값이 비어 있으면 품목명 안의 괄호 숫자(예: [439627], (439627))를 대신 사용할지.</summary>
    public bool FallbackBracketCode { get; set; }

    public PurchaseColumnConfig Clone() => new()
    {
        Header = Header, Kind = Kind, SourceColumn = SourceColumn, DateFormat = DateFormat, Value = Value,
        Template = Template, TargetColumn = TargetColumn, ReturnColumn = ReturnColumn, MinSimilarity = MinSimilarity,
        AsNumber = AsNumber, SkipRowIfEmpty = SkipRowIfEmpty, FallbackBracketCode = FallbackBracketCode,
    };

    public void Normalize()
    {
        Header = (Header ?? "").Trim();
        if (Header.Length == 0) Header = "컬럼";
        Kind = PurchaseColumnKinds.All.Contains(Kind) ? Kind : PurchaseColumnKinds.Source;
        SourceColumn = (SourceColumn ?? "").Trim();
        DateFormat = (DateFormat ?? "").Trim();
        Value = Value ?? "";
        Template = Template ?? "";
        TargetColumn = string.IsNullOrWhiteSpace(TargetColumn) ? "식당명" : TargetColumn.Trim();
        ReturnColumn = string.IsNullOrWhiteSpace(ReturnColumn) ? "관리처코드" : ReturnColumn.Trim();
        if (double.IsNaN(MinSimilarity) || double.IsInfinity(MinSimilarity)) MinSimilarity = PurchaseUploadRules.DefaultMinSimilarity;
        MinSimilarity = Math.Clamp(MinSimilarity, 0.0, 1.0);
    }

    [JsonIgnore]
    public string Summary
    {
        get
        {
            string s = Kind switch
            {
                PurchaseColumnKinds.Source => SourceColumn + (DateFormat.Length > 0 ? $" · {DateFormat}" : ""),
                PurchaseColumnKinds.Constant => $"값 \"{Value}\"",
                PurchaseColumnKinds.Lookup => $"{SourceColumn} ↔ {TargetColumn} → {ReturnColumn} (≥{MinSimilarity:0.00})",
                PurchaseColumnKinds.Template => Template,
                _ => "",
            };
            if (Kind == PurchaseColumnKinds.Source && FallbackBracketCode) s += " · 괄호코드";
            return s;
        }
    }
}

/// <summary>매입처(대기업 전산) 1곳의 업로드 파일 설정.</summary>
public sealed class PurchaseVendorConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
    /// <summary>파일명 규칙(확장자 제외). 토큰: {매입처} {오늘} {시작일} {종료일} (예: {오늘:yyMMdd})</summary>
    public string FileNamePattern { get; set; } = PurchaseUploadRules.DefaultFileNamePattern;
    /// <summary>xlsx 또는 xls</summary>
    public string Extension { get; set; } = "xlsx";
    /// <summary>매입처 분류: 이 컬럼 값에 아래 키워드 중 하나가 포함되어야 이 매입처로 만든다. (예: 품목명)</summary>
    public string FilterColumn { get; set; } = "품목명";
    /// <summary>매입처 분류 키워드. 쉼표로 여러 개(OR), 대소문자 무시. 비우면 모든 행 대상.</summary>
    public string FilterKeywords { get; set; } = "";
    public List<PurchaseColumnConfig> Columns { get; set; } = new();

    [JsonIgnore]
    public bool UsesLookup => Columns.Any(c => c.Kind == PurchaseColumnKinds.Lookup);

    [JsonIgnore]
    public bool UsesBracketFallback => Columns.Any(c => c.Kind == PurchaseColumnKinds.Source && c.FallbackBracketCode);

    [JsonIgnore]
    public string FilterSummary
    {
        get
        {
            var kws = GetFilterKeywords();
            if (kws.Count == 0) return "모든 행";
            string col = string.IsNullOrWhiteSpace(FilterColumn) ? "(분류 컬럼 없음)" : FilterColumn.Trim();
            return $"{col}에 " + string.Join(" 또는 ", kws.Select(k => $"'{k}'")) + " 포함";
        }
    }

    public List<string> GetFilterKeywords()
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(FilterKeywords)) return list;
        foreach (var part in FilterKeywords.Split(','))
        {
            string k = part.Trim();
            if (k.Length > 0 && !list.Contains(k, StringComparer.OrdinalIgnoreCase)) list.Add(k);
        }
        return list;
    }

    public PurchaseVendorConfig Clone() => new()
    {
        Id = Id, Name = Name, Enabled = Enabled, FileNamePattern = FileNamePattern, Extension = Extension,
        FilterColumn = FilterColumn, FilterKeywords = FilterKeywords,
        Columns = Columns.Select(c => c.Clone()).ToList(),
    };

    public void Normalize()
    {
        Id = (Id ?? "").Trim();
        if (Id.Length == 0) Id = "vendor-" + Guid.NewGuid().ToString("N")[..8];
        Name = (Name ?? "").Trim();
        if (Name.Length == 0) Name = "이름 없는 매입처";
        FileNamePattern = string.IsNullOrWhiteSpace(FileNamePattern) ? PurchaseUploadRules.DefaultFileNamePattern : FileNamePattern.Trim();
        Extension = string.Equals((Extension ?? "").Trim(), "xls", StringComparison.OrdinalIgnoreCase) ? "xls" : "xlsx";
        FilterColumn = (FilterColumn ?? "").Trim();
        FilterKeywords = (FilterKeywords ?? "").Trim();
        Columns ??= new();
        foreach (var c in Columns) c?.Normalize();
        Columns.RemoveAll(c => c == null!);
    }
}

public static class PurchaseUploadRules
{
    public const string DefaultFileNamePattern = "{매입처}_매입업로드_{오늘}";
    public const double DefaultMinSimilarity = 0.55;
    /// <summary>2순위 후보와 점수 차이가 이 값보다 작으면 자동 확정하지 않고 '확인 필요'로 표시한다.</summary>
    public const double AmbiguityMargin = 0.10;
}

/// <summary>식자재 매입 업로드 설정 전체(매입처 목록 + 컬럼 구성).</summary>
public sealed class PurchaseUploadConfig
{
    public int Version { get; set; } = 1;
    public List<PurchaseVendorConfig> Vendors { get; set; } = new();

    public PurchaseUploadConfig Clone() => new()
    {
        Version = Version,
        Vendors = Vendors.Select(v => v.Clone()).ToList(),
    };

    public void Normalize()
    {
        Version = 2;
        Vendors ??= new();
        Vendors.RemoveAll(v => v == null!);
        foreach (var v in Vendors) v.Normalize();
        // Id 중복 제거(뒤쪽은 새 Id 발급)
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in Vendors)
        {
            if (!seen.Add(v.Id))
            {
                v.Id = "vendor-" + Guid.NewGuid().ToString("N")[..8];
                seen.Add(v.Id);
            }
        }
    }

    public static PurchaseUploadConfig CreateDefault()
    {
        var cfg = new PurchaseUploadConfig();
        // 품목명에 (c)/(d)/(f)/(w) 태그가 포함된 행을 매입처별로 나눈다. (대소문자 무시)
        cfg.Vendors.Add(CreateCjStyleVendor("cj-freshway", "CJ프레시웨이", "(c)"));
        cfg.Vendors.Add(new PurchaseVendorConfig
        {
            Id = "dongwon-homefood",
            Name = "동원홈푸드",
            Enabled = true,
            FileNamePattern = PurchaseUploadRules.DefaultFileNamePattern,
            Extension = "xlsx",
            FilterColumn = "품목명",
            FilterKeywords = "(d)",
            Columns = new List<PurchaseColumnConfig>
            {
                new() { Header = "배송일자", Kind = PurchaseColumnKinds.Source, SourceColumn = "입고일자", DateFormat = "yyyyMMdd" },
                new() { Header = "사업장코드", Kind = PurchaseColumnKinds.Constant, Value = "221565" },
                new() { Header = "상품코드", Kind = PurchaseColumnKinds.Source, SourceColumn = "대기업품목코드", SkipRowIfEmpty = true, FallbackBracketCode = true },
                new() { Header = "수량", Kind = PurchaseColumnKinds.Source, SourceColumn = "실수량", AsNumber = true },
                new() { Header = "비고", Kind = PurchaseColumnKinds.Template, Template = "{입고일자:MM/dd}{거래처명}" },
            },
        });
        // 푸디스트 · 삼성웰스토리는 업로드 컬럼이 아직 지정되지 않아 CJ형 기본 컬럼으로 시작한다. (설정에서 자유롭게 변경)
        cfg.Vendors.Add(CreateCjStyleVendor("foodist", "푸디스트", "(f)"));
        cfg.Vendors.Add(CreateCjStyleVendor("samsung-welstory", "삼성웰스토리", "(w)"));
        cfg.Normalize();
        return cfg;
    }

    private static PurchaseVendorConfig CreateCjStyleVendor(string id, string name, string keyword) => new()
    {
        Id = id,
        Name = name,
        Enabled = true,
        FileNamePattern = PurchaseUploadRules.DefaultFileNamePattern,
        Extension = "xlsx",
        FilterColumn = "품목명",
        FilterKeywords = keyword,
        Columns = new List<PurchaseColumnConfig>
        {
            new() { Header = "입고일", Kind = PurchaseColumnKinds.Source, SourceColumn = "입고일자", DateFormat = "yyyyMMdd" },
            new() { Header = "관리처코드", Kind = PurchaseColumnKinds.Lookup, SourceColumn = "거래처명", TargetColumn = "식당명", ReturnColumn = "관리처코드", MinSimilarity = PurchaseUploadRules.DefaultMinSimilarity, SkipRowIfEmpty = true },
            new() { Header = "상품코드", Kind = PurchaseColumnKinds.Source, SourceColumn = "대기업품목코드", SkipRowIfEmpty = true, FallbackBracketCode = true },
            new() { Header = "주문량", Kind = PurchaseColumnKinds.Source, SourceColumn = "실수량", AsNumber = true },
            new() { Header = "비고", Kind = PurchaseColumnKinds.Source, SourceColumn = "비고" },
        },
    };
}

/// <summary>매입 업로드 설정을 JSON 파일(%AppData%\AmojeHubUploader\purchase_upload.json)에 저장/복원한다.</summary>
public static class PurchaseUploadConfigStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static PurchaseUploadConfig Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var cfg = JsonSerializer.Deserialize<PurchaseUploadConfig>(File.ReadAllText(path, System.Text.Encoding.UTF8), JsonOpts);
                if (cfg != null)
                {
                    // v1 설정(매입처 분류 없음)은 품목명 태그 기준 분류 + 새 기본 매입처로 자동 업그레이드한다.
                    if (cfg.Version < 2) UpgradeV1ToV2(cfg);
                    cfg.Normalize();
                    return cfg;
                }
            }
        }
        catch
        {
            // 설정 파일이 손상되면 기본값 사용
        }
        return PurchaseUploadConfig.CreateDefault();
    }

    private static void UpgradeV1ToV2(PurchaseUploadConfig cfg)
    {
        cfg.Vendors ??= new();
        foreach (var v in cfg.Vendors)
        {
            if (v == null) continue;
            if (string.IsNullOrWhiteSpace(v.FilterColumn)) v.FilterColumn = "품목명";
            if (string.IsNullOrWhiteSpace(v.FilterKeywords))
            {
                string id = (v.Id ?? "").Trim();
                string name = (v.Name ?? "").Trim();
                if (id.Equals("cj-freshway", StringComparison.OrdinalIgnoreCase) || name.Contains("CJ", StringComparison.OrdinalIgnoreCase) || name.Contains("프레시웨이"))
                    v.FilterKeywords = "(c)";
                else if (id.Equals("dongwon-homefood", StringComparison.OrdinalIgnoreCase) || name.Contains("동원"))
                    v.FilterKeywords = "(d)";
                else if (id.Equals("foodist", StringComparison.OrdinalIgnoreCase) || name.Contains("푸디스트"))
                    v.FilterKeywords = "(f)";
                else if (id.Equals("samsung-welstory", StringComparison.OrdinalIgnoreCase) || name.Contains("웰스토리"))
                    v.FilterKeywords = "(w)";
            }
            if (v.Columns != null)
            {
                foreach (var c in v.Columns)
                {
                    if (c == null || c.Kind != PurchaseColumnKinds.Source) continue;
                    string header = ExcelTable.NormalizeHeader(c.Header);
                    string src = ExcelTable.NormalizeHeader(c.SourceColumn);
                    if (header.Contains("상품코드") || src.Contains("대기업품목코드")) c.FallbackBracketCode = true;
                }
            }
        }
        // 이전 버전에 없던 기본 매입처(푸디스트 · 삼성웰스토리) 추가
        var defaults = PurchaseUploadConfig.CreateDefault();
        foreach (var id in new[] { "foodist", "samsung-welstory" })
        {
            var dv = defaults.Vendors.First(v => v.Id == id);
            if (!cfg.Vendors.Any(v => v != null && (string.Equals(v.Id, id, StringComparison.OrdinalIgnoreCase) || string.Equals(v.Name, dv.Name, StringComparison.OrdinalIgnoreCase))))
                cfg.Vendors.Add(dv.Clone());
        }
        cfg.Version = 2;
    }

    public static void Save(string path, PurchaseUploadConfig config)
    {
        var copy = config.Clone();
        copy.Normalize();
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(copy, JsonOpts), new System.Text.UTF8Encoding(false));
    }
}
