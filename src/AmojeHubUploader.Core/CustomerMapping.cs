using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AmojeHubUploader.Core;

/// <summary>
/// 아모제 거래처코드 → 허브메카 매출처명 매핑.
/// 기본값은 기존 '아모제 발주 업로드양식' 및 '대기업index' 시트의 매핑을 옮겨온 것이며,
/// JSON/CSV로 불러오기·내보내기·편집할 수 있다.
/// </summary>
public sealed class CustomerMapping
{
    private readonly Dictionary<string, string> _map = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _reference = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> Map => _map;
    public IReadOnlyDictionary<string, string> ReferenceNames => _reference;

    public static CustomerMapping CreateDefault()
    {
        var m = new CustomerMapping();
        foreach (var (code, hub, reference) in DefaultEntries)
        {
            m._map[code] = hub;
            m._reference[code] = reference;
        }
        return m;
    }

    public CustomerResolution Resolve(string code, string sourceName)
    {
        code = (code ?? "").Trim();
        sourceName = (sourceName ?? "").Trim();
        if (code.Length > 0 && _map.TryGetValue(code, out var hub) && !string.IsNullOrWhiteSpace(hub))
        {
            hub = hub.Trim();
            if (hub.StartsWith("삭제", StringComparison.Ordinal))
                return new CustomerResolution { Code = code, HubName = "", SourceName = sourceName, Status = CustomerMapStatus.Deleted };
            return new CustomerResolution { Code = code, HubName = hub, SourceName = sourceName, Status = CustomerMapStatus.Mapped };
        }
        return new CustomerResolution { Code = code, HubName = sourceName, SourceName = sourceName, Status = CustomerMapStatus.Unmapped };
    }

    public void Set(string code, string hubName)
    {
        code = (code ?? "").Trim();
        if (code.Length == 0) return;
        if (string.IsNullOrWhiteSpace(hubName)) { _map.Remove(code); return; }
        _map[code] = hubName.Trim();
    }

    public bool Remove(string code) => _map.Remove((code ?? "").Trim());

    public void ResetToDefaults()
    {
        _map.Clear();
        _reference.Clear();
        foreach (var (code, hub, reference) in DefaultEntries)
        {
            _map[code] = hub;
            _reference[code] = reference;
        }
    }

    public string? GetReferenceName(string code)
        => _reference.TryGetValue(code, out var v) ? v : null;

    // ------------------------------------------------------------------ JSON
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public void SaveJson(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var ordered = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _map) ordered[kv.Key] = kv.Value;
        File.WriteAllText(path, JsonSerializer.Serialize(ordered, JsonOpts), new UTF8Encoding(false));
    }

    /// <summary>JSON 파일을 읽어 현재 매핑을 '교체'한다.</summary>
    public void LoadJson(string path, bool replace = true)
    {
        var json = File.ReadAllText(path, Encoding.UTF8);
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        if (data == null) return;
        if (replace) _map.Clear();
        foreach (var kv in data) _map[kv.Key.Trim()] = (kv.Value ?? "").Trim();
    }

    // ------------------------------------------------------------------ CSV
    public void SaveCsv(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("거래처코드,매출처명(허브메카),참고(아모제사업장)");
        foreach (var kv in _map.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            sb.AppendLine($"{Csv(kv.Key)},{Csv(kv.Value)},{Csv(GetReferenceName(kv.Key) ?? "")}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    public void LoadCsv(string path, bool replace = true)
    {
        if (replace) _map.Clear();
        foreach (var line in File.ReadLines(path, Encoding.UTF8).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = ParseCsvLine(line);
            if (cols.Count >= 2 && cols[0].Trim().Length > 0)
                _map[cols[0].Trim()] = cols[1].Trim();
        }
    }

    private static string Csv(string? s)
    {
        s ??= "";
        return s.Contains(',') || s.Contains('"') || s.Contains('\n')
            ? "\"" + s.Replace("\"", "\"\"") + "\""
            : s;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var cur = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else inQuotes = false;
                }
                else cur.Append(ch);
            }
            else if (ch == '"') inQuotes = true;
            else if (ch == ',') { result.Add(cur.ToString()); cur.Clear(); }
            else cur.Append(ch);
        }
        result.Add(cur.ToString());
        return result;
    }

    // ------------------------------------------------------------------ 기본값
    /// <summary>
    /// 기존 업무 파일(대기업index / 아모제 발주 업로드양식 거래처코드 시트)에서 추출한 기본 매핑.
    /// (코드, 허브메카 매출처명, 아모제 사업장명 참고)
    /// </summary>
    public static readonly (string Code, string HubName, string Reference)[] DefaultEntries =
    {
        ("S10015", "AMO) 밀리언즈 인천공항T1", "밀리언즈 인천공항 T1점"),
        ("S10017", "AMO) 광주원샷", "광주 자문밖 4-3"),
        ("S10018", "AMO) CA잠실야구장/카페아모제", "잠실야구장"),
        ("S10019", "AMO) CA잠실야구장/카페아모제", "잠실야구장"),
        ("S10031", "AMO) B홀리데이인홍대", "홀리데이인호텔 홍대점"),
        ("S10032", "AMO) 써머셋(서머셋)팰리스서울(라운지)", "서머셋팰리스 서울"),
        ("S10033", "AMO) B호텔더보타닉세운명동", "호텔 더 보타닉 세운 명동"),
        ("S10036", "AMO) CA롯데잠실점/아모제카페", "카페아모제잠실점"),
        ("S10037", "AMO) CA롯데강남점/아모제카페", "카페아모제롯데강남점"),
        ("S10039", "AMO) 카페아모제 롯데미아점", "카페아모제롯데미아점"),
        ("S10040", "AMO) CA현대무역센터점/아모제카페", "카페아모제현대무역센터점"),
        ("S10041", "AMO) 밀리언즈 신세계센텀점 (택배)", "밀리언즈 신세계센텀점"),
        ("S10042", "AMO) CA신세계경기점/밀리언즈사우스시티", "밀리언즈 사우스시티"),
        ("S10044", "AMO) CA밀리언즈 타임스퀘어점", "밀리언즈타임스퀘어점"),
        ("S10045", "AMO) 밀리언즈 신세계대구점(택배)", "밀리언즈신세계대구점"),
        ("S10046", "AMO) CA밀리언즈본점/신세계본점", "밀리언즈 신세계본점"),
        ("S10047", "AMO) CA오므토토마토 강남본점", "오므토토마토 강남본점"),
        ("S10050", "AMO) 광주야구장/카페아모제", "광주원샷"),
        ("S10051", "AMO) 광주야구장/카페아모제", "광주원샷"),
        ("S10053", "AMO) 아일랜드캐슬 푸드캐피탈(B1) 2", "아일랜드 푸드캐피탈(B1F)"),
        ("S10056", "AMO) CA잠실야구장/카페아모제", "카페아모제 잠실야구장"),
        ("S10059", "AMO) 아모제푸드_본사(퀄리티팀)", "퀄리티팀"),
        ("S10060", "AMO) 스카이파크 킹스타운호텔(동대문)", "스카이파크 킹스타운점"),
        ("S10062", "AMO) 스카이파크 센트럴서울판교점", "스카이파크 판교점"),
        ("S10065", "AMO) 스카이파크호텔 동대문1점", "스카이파크 동대문1호점"),
        ("S10066", "AMO) 스카이파크호텔 센트럴명동점", "스카이파크 센트럴명동점"),
        ("S10067", "AMO) 시티마르쉐 현대판교점", "시티마르쉐 현대판교점"),
        ("S10068", "AMO) 인천공항 서울스트릿T1점", "인천공항 서울스트릿T1점"),
        ("S10070", "AMO) 광주야구장/카페아모제", "광주 기아챔피언스필드_CA"),
        ("S10071", "AMO) 시티마르쉐 현대압구정본점", "시티마르쉐 현대압구정본점"),
        ("S10072", "AMO) 시티마르쉐 현대충청점", "시티마르쉐 현대충청점"),
        ("S10074", "AMO) 엠디호텔 독산점", "엠디호텔 독산점"),
        ("S10077", "AMO) 알로프트호텔 강남", "알로프트 서울강남"),
        ("S10080", "AMO) 스카이파크 센트럴서울판교점", "컨세션4팀 공통"),
        ("S10081", "AMO) 아모제푸드_본사(브랜드oms)", "컨세션(OMS)"),
        ("S10082", "AMO) 아모제푸드_본사(브랜드oms)", "브랜드(OMS)"),
        ("S20025", "AMO) 광주야구장/카페아모제", "광주원샷"),
        ("S20044", "AMO) CA잠실야구장/카페아모제", "잠실야구장"),
        ("S20060", "AMO) CA잠실야구장/카페아모제", "잠실야구장"),
        ("S20105", "AMO) 잠실원샷", "잠실원샷1-1"),
        ("S20109", "AMO) CA잠실야구장/카페아모제", "잠실야구장"),
        ("S20110", "AMO) 잠실원샷", "잠실원샷4-3"),
        ("S20149", "AMO) CA잠실야구장/카페아모제", "잠실야구장"),
    };
}
