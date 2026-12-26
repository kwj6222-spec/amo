using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AmojeHubUploader.Core;

public sealed class PurchasePreviewRow
{
    public int SourceRow { get; init; }
    public Dictionary<string, string> Values { get; init; } = new(StringComparer.Ordinal);
}

public sealed class DealerMatchInfo
{
    public string SourceName { get; init; } = "";
    public string MatchedName { get; init; } = "";
    public string MatchedValue { get; init; } = "";
    public double Score { get; init; }
    /// <summary>일치 / 유사 / 확인 필요 / 실패</summary>
    public string Status { get; init; } = "";
    public string Detail { get; init; } = "";
    public int RowCount { get; init; }
}

public sealed class PurchaseVendorResult
{
    public string VendorId { get; init; } = "";
    public string VendorName { get; init; } = "";
    public bool Enabled { get; init; }
    public string Extension { get; init; } = "xlsx";
    public string FileNamePattern { get; init; } = "";
    public string FileName { get; set; } = "";
    public List<string> Columns { get; init; } = new();
    public List<bool> ColumnAsNumbers { get; init; } = new();
    public int TotalSourceRows { get; set; }
    public int IncludedCount { get; set; }
    public int ExcludedCount { get; set; }
    /// <summary>매입처 분류 키워드에 해당하지 않아 이 매입처 대상이 아닌 원본 행 수.</summary>
    public int NotMatchedCount { get; set; }
    public List<PurchasePreviewRow> Rows { get; init; } = new();
    public Dictionary<string, int> ExcludedByReason { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
    public List<DealerMatchInfo> DealerMatches { get; init; } = new();
    public DateTime? MinDate { get; set; }
    public DateTime? MaxDate { get; set; }
    public bool NeedsSourceFile { get; set; }
    public bool NeedsDealerFile { get; set; }
    /// <summary>필수 컬럼 누락, 숫자 변환 실패, 알 수 없는 파일명 토큰 등으로 그대로 만들면 안 되는 상태.</summary>
    public bool HasErrors { get; set; }

    public bool IsBuildable => Enabled && !NeedsSourceFile && !NeedsDealerFile && !HasErrors && IncludedCount > 0;
}

public sealed class PurchaseUploadResult
{
    public string SourcePath { get; init; } = "";
    public string DealerPath { get; init; } = "";
    public bool SourceLoaded { get; init; }
    public bool DealersLoaded { get; init; }
    public int SourceRowCount { get; init; }
    public List<PurchaseVendorResult> Vendors { get; init; } = new();

    public PurchaseVendorResult? FindVendor(string? id)
        => Vendors.FirstOrDefault(v => string.Equals(v.VendorId, id, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<PurchaseVendorResult> BuildableVendors => Vendors.Where(v => v.IsBuildable);

    public int BuildableCount => BuildableVendors.Count();
    public int BuildableRows => BuildableVendors.Sum(v => v.IncludedCount);
}

public sealed class PurchaseSourceSummary
{
    public int RowCount { get; init; }
    public int DealerCount { get; init; }
    public int MissingCodeRows { get; init; }
    public bool HasCodeColumn { get; init; }
    public string DateFrom { get; init; } = "";
    public string DateTo { get; init; } = "";
}

public sealed class PurchaseDealerSummary
{
    public int RowCount { get; init; }
    public int ActiveCount { get; init; }
    public int NameCount { get; init; }
    public bool HasUsageColumn { get; init; }
}

public sealed class PurchaseExportFileResult
{
    public string VendorId { get; init; } = "";
    public string VendorName { get; init; } = "";
    public string FileName { get; init; } = "";
    public string Path { get; init; } = "";
    public int RowCount { get; init; }
}

/// <summary>
/// 식자재 매입 업로드 파일 생성 서비스.
/// - 품목리스트(모든 컬럼을 이름으로 읽음) + 관리처코드 파일 + 사용자 지정 매입처/컬럼 설정으로
///   매입처별 업로드 행을 평가하고 엑셀(.xlsx/.xls)로 저장한다.
/// </summary>
public static class PurchaseUploadService
{
    public static readonly string[] SourceRequiredHeaders = { "입고일자", "거래처명" };
    public static readonly string[] DealerRequiredHeaders = { "식당명", "관리처코드" };

    // ============================================================ summaries
    public static PurchaseSourceSummary SummarizeSource(ExcelTable table)
    {
        string? codeCol = table.FindColumn("대기업품목코드");
        string? dateCol = table.FindColumn("입고일자");
        string? dealerCol = table.FindColumn("거래처명");
        int missing = 0;
        DateTime? min = null, max = null;
        var dealers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in table.Rows)
        {
            if (codeCol != null && table.Get(row, codeCol).Trim().Length == 0) missing++;
            if (dealerCol != null)
            {
                string d = table.Get(row, dealerCol).Trim();
                if (d.Length > 0) dealers.Add(d);
            }
            if (dateCol != null && PurchaseDateUtil.TryParseDate(table.Get(row, dateCol), out var dt))
            {
                if (min == null || dt < min) min = dt;
                if (max == null || dt > max) max = dt;
            }
        }
        return new PurchaseSourceSummary
        {
            RowCount = table.Rows.Count,
            DealerCount = dealers.Count,
            HasCodeColumn = codeCol != null,
            MissingCodeRows = missing,
            DateFrom = min?.ToString("yyyy-MM-dd") ?? "",
            DateTo = max?.ToString("yyyy-MM-dd") ?? "",
        };
    }

    public static PurchaseDealerSummary SummarizeDealers(ExcelTable table)
    {
        string? useCol = table.FindColumn("사용여부");
        string? nameCol = table.FindColumn("식당명");
        int active = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in table.Rows)
        {
            bool isActive = useCol == null || string.Equals(table.Get(row, useCol).Trim(), "사용", StringComparison.Ordinal);
            if (isActive) active++;
            if (nameCol != null)
            {
                string n = table.Get(row, nameCol).Trim();
                if (n.Length > 0) names.Add(n);
            }
        }
        return new PurchaseDealerSummary
        {
            RowCount = table.Rows.Count,
            ActiveCount = active,
            NameCount = names.Count,
            HasUsageColumn = useCol != null,
        };
    }

    // ============================================================ evaluate
    public static PurchaseUploadResult Evaluate(PurchaseUploadConfig config, ExcelTable? source, ExcelTable? dealers, DateTime today)
    {
        var result = new PurchaseUploadResult
        {
            SourcePath = source?.FilePath ?? "",
            DealerPath = dealers?.FilePath ?? "",
            SourceLoaded = source != null,
            DealersLoaded = dealers != null,
            SourceRowCount = source?.Rows.Count ?? 0,
        };

        foreach (var vendor in config.Vendors)
        {
            var vr = EvaluateVendor(vendor, source, dealers, today);
            result.Vendors.Add(vr);
        }
        return result;
    }

    private static PurchaseVendorResult EvaluateVendor(PurchaseVendorConfig vendor, ExcelTable? source, ExcelTable? dealers, DateTime today)
    {
        var vr = new PurchaseVendorResult
        {
            VendorId = vendor.Id,
            VendorName = vendor.Name,
            Enabled = vendor.Enabled,
            Extension = vendor.Extension,
            FileNamePattern = vendor.FileNamePattern,
            Columns = vendor.Columns.Select(c => c.Header).ToList(),
            ColumnAsNumbers = vendor.Columns.Select(c => c.AsNumber).ToList(),
        };
        var warnings = new List<string>();
        var warningSet = new HashSet<string>(StringComparer.Ordinal);
        void Warn(string msg)
        {
            if (msg.Length > 0 && warningSet.Add(msg)) warnings.Add(msg);
        }

        // 파일명 규칙 검사
        var unknownTokens = PurchaseFileName.GetUnknownTokens(vendor.FileNamePattern);
        if (unknownTokens.Count > 0)
        {
            vr.HasErrors = true;
            Warn("파일명 규칙에 알 수 없는 토큰이 있습니다: " + string.Join(", ", unknownTokens.Select(t => "{" + t + "}")));
        }
        if (vendor.Columns.Count == 0)
        {
            vr.HasErrors = true;
            Warn("컬럼이 없습니다. 매입처 · 컬럼 설정에서 컬럼을 추가해 주세요.");
        }

        if (source == null)
        {
            vr.NeedsSourceFile = true;
            vr.FileName = PurchaseFileName.Build(vendor, today, null, null);
            Warn("품목리스트 파일을 먼저 골라 주세요.");
            vr.Warnings.AddRange(warnings);
            return vr;
        }

        vr.TotalSourceRows = source.Rows.Count;

        // ---- 컬럼별 참조 검사 & 룰 준비 ----
        var lookupRules = new Dictionary<string, LookupRule>(StringComparer.Ordinal);
        PurchaseColumnConfig? primaryLookup = null;
        var seenMissingCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void MissingSourceColumn(string col)
        {
            vr.HasErrors = true;
            if (seenMissingCols.Add(col)) Warn($"품목리스트에 '{col}' 컬럼이 없습니다.");
        }

        // 매입처 분류 규칙(예: 품목명에 '(c)' 포함) — 키워드가 비어 있으면 모든 행이 대상
        var filterKeywords = vendor.GetFilterKeywords();
        if (filterKeywords.Count > 0)
        {
            if (vendor.FilterColumn.Length == 0)
            {
                vr.HasErrors = true;
                Warn("매입처 분류 컬럼이 비어 있습니다. (예: 품목명)");
            }
            else if (source.FindColumn(vendor.FilterColumn) == null)
            {
                MissingSourceColumn(vendor.FilterColumn);
            }
        }
        if (vendor.UsesBracketFallback && source.FindColumn("품목명") == null)
            MissingSourceColumn("품목명");

        LookupRule GetRule(PurchaseColumnConfig col)
        {
            if (dealers == null) return new LookupRule(col) { DealerMissing = true };
            string key = Key(col);
            if (lookupRules.TryGetValue(key, out var existing)) return existing;
            var matcher = DealerMatcher.Create(dealers, col.TargetColumn, col.ReturnColumn, col.MinSimilarity, out string? err);
            var rule = new LookupRule(col) { Matcher = matcher, Error = err };
            lookupRules[key] = rule;
            return rule;
        }

        foreach (var col in vendor.Columns)
        {
            switch (col.Kind)
            {
                case PurchaseColumnKinds.Source:
                    if (col.SourceColumn.Length == 0) { vr.HasErrors = true; Warn($"'{col.Header}' 컬럼의 원본 컬럼이 비어 있습니다."); }
                    else if (source.FindColumn(col.SourceColumn) == null) MissingSourceColumn(col.SourceColumn);
                    break;
                case PurchaseColumnKinds.Template:
                    foreach (var tokenCol in PurchaseTemplate.ExtractColumns(col.Template))
                        if (source.FindColumn(tokenCol) == null) MissingSourceColumn(tokenCol);
                    break;
                case PurchaseColumnKinds.Lookup:
                    if (primaryLookup == null) primaryLookup = col;
                    if (col.SourceColumn.Length == 0) { vr.HasErrors = true; Warn($"'{col.Header}' 컬럼의 기준 컬럼이 비어 있습니다."); }
                    else if (source.FindColumn(col.SourceColumn) == null) MissingSourceColumn(col.SourceColumn);
                    if (dealers == null)
                    {
                        vr.NeedsDealerFile = true;
                        Warn("관리처코드 파일을 먼저 골라 주세요.");
                    }
                    else
                    {
                        var rule = GetRule(col);
                        if (rule.Error != null) { vr.HasErrors = true; Warn($"'{col.Header}' 컬럼: {rule.Error}"); }
                    }
                    break;
            }
        }
        LookupRule? primaryRule = primaryLookup == null ? null : GetRule(primaryLookup);

        LookupRule RuleFor(PurchaseColumnConfig col)
        {
            if (primaryLookup != null && ReferenceEquals(col, primaryLookup) && primaryRule != null) return primaryRule;
            return GetRule(col);
        }

        string? dateRangeColumn = source.FindColumn("입고일자");
        var includedDealerCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var dealerSeenOrder = new List<string>();
        var dealerSeenSet = new HashSet<string>(StringComparer.Ordinal);
        var warnedNumericCols = new HashSet<string>(StringComparer.Ordinal);
        var warnedDateCols = new HashSet<string>(StringComparer.Ordinal);

        int rowNumber = 1; // 헤더가 1행이라고 가정한 표시용 행 번호
        foreach (var row in source.Rows)
        {
            rowNumber++;

            // 매입처 분류: 지정한 컬럼 값에 키워드 중 하나라도 포함(대소문자 무시)되어야 이 매입처 대상이다.
            if (filterKeywords.Count > 0 && vendor.FilterColumn.Length > 0)
            {
                string filterValue = source.Get(row, vendor.FilterColumn);
                bool matched = false;
                foreach (var kw in filterKeywords)
                {
                    if (filterValue.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) { matched = true; break; }
                }
                if (!matched)
                {
                    vr.NotMatchedCount++;
                    continue;
                }
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            string? excludeReason = null;
            string includedDealerKey = "";

            foreach (var col in vendor.Columns)
            {
                string val = "";
                bool lookupIssue = false;
                string lookupStatus = "";
                string lookupReason = "";

                switch (col.Kind)
                {
                    case PurchaseColumnKinds.Source:
                        {
                            string raw = source.Get(row, col.SourceColumn);
                            if (col.DateFormat.Length > 0)
                            {
                                if (raw.Trim().Length > 0 && !PurchaseDateUtil.TryParseDate(raw, out _))
                                {
                                    if (warnedDateCols.Add(col.Header))
                                    {
                                        vr.HasErrors = true;
                                        Warn($"'{col.Header}' 컬럼의 날짜를 해석하지 못한 값이 있습니다. (예: {raw.Trim()})");
                                    }
                                }
                                val = PurchaseDateUtil.Format(raw, col.DateFormat);
                            }
                            else val = raw.Trim();
                            // 대기업품목코드가 비어 있어도 품목명에 괄호 숫자(예: [439627])가 있으면 그 값을 사용한다.
                            if (val.Length == 0 && col.FallbackBracketCode)
                            {
                                string bracketCode = ExtractBracketCode(source.Get(row, "품목명"));
                                if (bracketCode.Length > 0) val = bracketCode;
                            }
                            break;
                        }
                    case PurchaseColumnKinds.Constant:
                        val = col.Value.Trim();
                        break;
                    case PurchaseColumnKinds.Template:
                        val = PurchaseTemplate.Render(col.Template, source, row).Trim();
                        break;
                    case PurchaseColumnKinds.Lookup:
                        {
                            string rawKey = source.Get(row, col.SourceColumn).Trim();
                            if (primaryLookup != null && ReferenceEquals(col, primaryLookup) && !dealerSeenSet.Contains(rawKey))
                            {
                                dealerSeenSet.Add(rawKey);
                                dealerSeenOrder.Add(rawKey);
                            }
                            var rule = RuleFor(col);
                            var res = rule.Resolve(rawKey);
                            val = res.Value.Trim();
                            if (res.Status != "일치" && res.Status != "유사")
                            {
                                lookupIssue = true;
                                lookupStatus = res.Status;
                                lookupReason = res.Status == "확인 필요" ? $"{col.Header} 확인 필요" : $"{col.Header} 매칭 실패";
                            }
                            break;
                        }
                }

                values[col.Header] = val;

                if (col.AsNumber && val.Length > 0 && !PurchaseNumber.TryParse(val, out _))
                {
                    vr.HasErrors = true;
                    if (warnedNumericCols.Add(col.Header))
                        Warn($"'{col.Header}' 컬럼은 숫자여야 하는데 숫자가 아닌 값이 있습니다. (예: {val})");
                }

                // 관리처 매칭 실패 / 확인 필요 행은 빈 코드로 업로드하지 않도록 항상 제외한다.
                if (lookupIssue)
                {
                    excludeReason ??= lookupReason;
                }
                else if (col.SkipRowIfEmpty && val.Length == 0)
                {
                    excludeReason ??= $"{col.Header} 없음";
                }
            }

            if (excludeReason == null)
            {
                vr.Rows.Add(new PurchasePreviewRow { SourceRow = rowNumber, Values = values });
                vr.IncludedCount++;
                if (primaryLookup != null)
                {
                    includedDealerKey = source.Get(row, primaryLookup.SourceColumn).Trim();
                    includedDealerCounts.TryGetValue(includedDealerKey, out int c);
                    includedDealerCounts[includedDealerKey] = c + 1;
                }
                if (dateRangeColumn != null && PurchaseDateUtil.TryParseDate(source.Get(row, dateRangeColumn), out var dt))
                {
                    if (vr.MinDate == null || dt < vr.MinDate) vr.MinDate = dt;
                    if (vr.MaxDate == null || dt > vr.MaxDate) vr.MaxDate = dt;
                }
            }
            else
            {
                vr.ExcludedCount++;
                vr.ExcludedByReason.TryGetValue(excludeReason, out int c);
                vr.ExcludedByReason[excludeReason] = c + 1;
            }
        }

        // ---- 관리처 매칭 내역 ----
        if (primaryLookup != null && primaryRule != null)
        {
            foreach (var rawKey in dealerSeenOrder)
            {
                var res = primaryRule.Resolve(rawKey);
                includedDealerCounts.TryGetValue(rawKey, out int cnt);
                vr.DealerMatches.Add(new DealerMatchInfo
                {
                    SourceName = rawKey.Length > 0 ? rawKey : "(거래처명 없음)",
                    MatchedName = res.MatchedName,
                    MatchedValue = res.Value,
                    Score = res.Score,
                    Status = res.Status,
                    Detail = res.Detail,
                    RowCount = cnt,
                });
            }
        }

        vr.FileName = PurchaseFileName.Build(vendor, today, vr.MinDate, vr.MaxDate);
        vr.Warnings.AddRange(warnings);
        return vr;
    }

    private static readonly Regex BracketCodeRegex = new(@"\[\s*(\d+)\s*\]", RegexOptions.Compiled);
    private static readonly Regex ParenCodeRegex = new(@"\(\s*(\d+)\s*\)", RegexOptions.Compiled);

    /// <summary>품목명 안의 괄호 숫자(예: "[439627]" 우선, 없으면 "(439627)") 중 첫 값을 꺼낸다.</summary>
    public static string ExtractBracketCode(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var m = BracketCodeRegex.Match(text);
        if (!m.Success) m = ParenCodeRegex.Match(text);
        return m.Success ? m.Groups[1].Value : "";
    }

    private static string Key(PurchaseColumnConfig col)
        => string.Join("|", ExcelTable.NormalizeHeader(col.TargetColumn), ExcelTable.NormalizeHeader(col.ReturnColumn), col.MinSimilarity.ToString("0.###", CultureInfo.InvariantCulture));

    private sealed class LookupRule
    {
        public readonly string TargetColumn;
        public readonly string ReturnColumn;
        public readonly double MinSimilarity;
        public DealerMatcher? Matcher;
        public string? Error;
        public bool DealerMissing;
        private readonly Dictionary<string, DealerResolveResult> _cache = new(StringComparer.Ordinal);

        public LookupRule(PurchaseColumnConfig col)
        {
            TargetColumn = col.TargetColumn;
            ReturnColumn = col.ReturnColumn;
            MinSimilarity = col.MinSimilarity;
        }

        public DealerResolveResult Resolve(string rawKey)
        {
            if (_cache.TryGetValue(rawKey, out var cached)) return cached;
            DealerResolveResult res;
            if (DealerMissing) res = DealerResolveResult.Fail("관리처 파일 없음", "관리처코드 파일을 먼저 골라 주세요.");
            else if (Error != null) res = DealerResolveResult.Fail("실패", Error);
            else if (Matcher == null) res = DealerResolveResult.Fail("실패", "관리처 매칭을 준비하지 못했습니다.");
            else res = Matcher.Resolve(rawKey);
            _cache[rawKey] = res;
            return res;
        }
    }

    // ============================================================ export
    /// <summary>만들 수 있는 상태(IsBuildable)인 매입처의 파일을 outputFolder에 생성한다.</summary>
    public static List<PurchaseExportFileResult> ExportAll(PurchaseUploadResult result, string outputFolder)
    {
        if (string.IsNullOrWhiteSpace(outputFolder))
            throw new ArgumentException("출력 폴더가 지정되지 않았습니다.", nameof(outputFolder));
        Directory.CreateDirectory(outputFolder);
        var files = new List<PurchaseExportFileResult>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var vr in result.Vendors.Where(v => v.IsBuildable).OrderBy(v => v.VendorName, StringComparer.OrdinalIgnoreCase))
        {
            string baseName = Path.GetFileNameWithoutExtension(vr.FileName);
            string ext = "." + vr.Extension;
            string fileName = vr.FileName;
            int seq = 2;
            while (!used.Add(fileName))
                fileName = $"{baseName}_{seq++}{ext}";
            string path = Path.Combine(outputFolder, fileName);
            bool xlsx = !string.Equals(vr.Extension, "xls", StringComparison.OrdinalIgnoreCase);
            PurchaseWorkbookWriter.Write(path, vr.Columns, vr.Rows, vr.ColumnAsNumbers, xlsx);
            files.Add(new PurchaseExportFileResult
            {
                VendorId = vr.VendorId,
                VendorName = vr.VendorName,
                FileName = fileName,
                Path = Path.GetFullPath(path),
                RowCount = vr.Rows.Count,
            });
        }
        return files;
    }
}

// ============================================================ lookup result & matcher
public sealed class DealerResolveResult
{
    public string Value { get; init; } = "";
    public string MatchedName { get; init; } = "";
    public double Score { get; init; }
    /// <summary>일치 / 유사 / 확인 필요 / 실패</summary>
    public string Status { get; init; } = "실패";
    public string Detail { get; init; } = "";

    public static DealerResolveResult Fail(string status, string detail) => new() { Status = status, Detail = detail };
}

/// <summary>
/// 품목리스트의 거래처명과 관리처코드 파일의 식당명을 비교해 가장 비슷한 행의 관리처코드 등을 찾는다.
/// - 'AMO)', 'A)', 'CA' 같은 지점 접두어와 '호텔/팰리스/서울' 같은 일반 단어를 제거한 뒤 비교한다.
/// - 정규화 이름이 같으면 '일치', 아니면 유사도(최대 1.0)가 최소 기준 이상이고 2순위와 차이가 충분할 때만 '유사'로 확정한다.
/// - 결과가 여러 개거나 2순위와 비슷하면 '확인 필요'로 표시하고 값을 비워 둔다.
/// </summary>
public sealed class DealerMatcher
{
    private sealed class Entry
    {
        public string Name = "";
        public string Value = "";
        public string Key = "";
        public string Core = "";
        public int Rank = int.MaxValue;
        public int Order;
    }

    private readonly List<Entry> _entries = new();
    public string? TargetColumn { get; }
    public string? ReturnColumn { get; }
    public double MinSimilarity { get; }
    public string? Error { get; }

    private DealerMatcher(List<Entry> entries, string? targetCol, string? returnCol, double minSim, string? error)
    {
        _entries = entries;
        TargetColumn = targetCol;
        ReturnColumn = returnCol;
        MinSimilarity = minSim;
        Error = error;
    }

    public static DealerMatcher? Create(ExcelTable table, string targetColumn, string returnColumn, double minSimilarity, out string? error)
    {
        error = null;
        string? target = table.FindColumn(targetColumn);
        string? ret = table.FindColumn(returnColumn);
        if (target == null)
        {
            error = $"관리처 파일에 '{targetColumn}' 컬럼이 없습니다.";
            return null;
        }
        if (ret == null)
        {
            error = $"관리처 파일에 '{returnColumn}' 컬럼이 없습니다.";
            return null;
        }

        string? useCol = table.FindColumn("사용여부");
        string? rankCol = table.FindColumn("우선순위");
        var list = new List<Entry>();
        int order = 0;
        foreach (var row in table.Rows)
        {
            order++;
            if (useCol != null && !string.Equals(table.Get(row, useCol).Trim(), "사용", StringComparison.Ordinal))
                continue;
            string name = table.Get(row, target).Trim();
            string value = table.Get(row, ret).Trim();
            if (name.Length == 0) continue;
            int rank = int.MaxValue;
            if (rankCol != null && int.TryParse(table.Get(row, rankCol).Trim(), out int rk)) rank = rk;
            list.Add(new Entry
            {
                Name = name, Value = value,
                Key = NormalizeKey(name), Core = NormalizeCore(name),
                Rank = rank, Order = order,
            });
        }
        return new DealerMatcher(list, target, ret, Math.Clamp(minSimilarity, 0.0, 1.0), null);
    }

    public DealerResolveResult Resolve(string? sourceName)
    {
        string raw = (sourceName ?? "").Trim();
        if (raw.Length == 0) return DealerResolveResult.Fail("실패", "거래처명이 비어 있습니다.");
        if (_entries.Count == 0) return DealerResolveResult.Fail("실패", "관리처 파일에 사용 중인 식당명이 없습니다.");

        string qKey = NormalizeKey(raw);
        string qCore = NormalizeCore(raw);
        if (qKey.Length == 0) return DealerResolveResult.Fail("실패", "비교할 수 없는 거래처명입니다.");

        // 1) 정규화 이름 완전 일치
        var exact = _entries.Where(e => e.Key == qKey || (qCore.Length > 0 && e.Core == qCore))
            .OrderBy(e => e.Rank).ThenBy(e => e.Order).ToList();
        if (exact.Count > 0)
        {
            var distinctValues = exact.Select(e => e.Value).Distinct(StringComparer.Ordinal).ToList();
            if (distinctValues.Count == 1)
            {
                var best = exact[0];
                return new DealerResolveResult
                {
                    Value = best.Value, MatchedName = best.Name, Score = 1.0, Status = "일치",
                    Detail = distinctValues[0].Length == 0 ? "가져올 값이 비어 있음" : "",
                };
            }
            return new DealerResolveResult
            {
                Score = 1.0, Status = "확인 필요",
                Detail = $"이름이 같은 후보가 {exact.Count}개(값 {distinctValues.Count}종)입니다: " +
                         string.Join(", ", exact.Select(e => e.Name).Distinct().Take(3)),
            };
        }

        // 2) 유사도 비교
        var scored = new List<(Entry E, double Score)>(_entries.Count);
        foreach (var e in _entries)
        {
            double s1 = Similarity(qKey, e.Key);
            double s2 = Similarity(qCore, e.Core);
            scored.Add((e, Math.Max(s1, s2)));
        }
        scored.Sort((a, b) =>
        {
            int c = b.Score.CompareTo(a.Score);
            if (c != 0) return c;
            c = a.E.Rank.CompareTo(b.E.Rank);
            return c != 0 ? c : a.E.Order.CompareTo(b.E.Order);
        });

        var top = scored[0];
        if (top.Score < MinSimilarity || top.E.Value.Length == 0)
        {
            string detail = top.Score >= 0.35
                ? $"가장 비슷한 식당명: {top.E.Name} ({top.Score:0.00})"
                : "비슷한 식당명을 찾지 못했습니다.";
            if (top.E.Value.Length == 0 && top.Score >= MinSimilarity) detail = "가장 비슷한 식당명의 값이 비어 있습니다.";
            return DealerResolveResult.Fail("실패", detail);
        }

        // 다른 값을 가진 다음 후보와 점수가 가까우면 자동 확정하지 않는다.
        var runnerUp = scored.Skip(1).FirstOrDefault(x => !string.Equals(x.E.Value, top.E.Value, StringComparison.Ordinal));
        if (runnerUp.E != null && top.Score - runnerUp.Score < PurchaseUploadRules.AmbiguityMargin)
        {
            return new DealerResolveResult
            {
                Score = top.Score, Status = "확인 필요",
                Detail = $"후보가 비슷합니다: {top.E.Name} ({top.Score:0.00}) / {runnerUp.E.Name} ({runnerUp.Score:0.00})",
            };
        }

        return new DealerResolveResult
        {
            Value = top.E.Value, MatchedName = top.E.Name, Score = top.Score, Status = "유사", Detail = "",
        };
    }

    // ---------------------------------------------------------- normalization / similarity
    private static readonly Regex PrefixAmo = new(@"^amo\)\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PrefixLetter = new(@"^[a-z]\)\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex BranchCode = new(@"^(?:ca|fa|b)(?=[\s가-힣])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex NonWord = new(@"[^0-9a-z가-힣]", RegexOptions.Compiled);

    public static string NormalizeKey(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        string x = s.Normalize(NormalizationForm.FormKC).Trim().ToLowerInvariant();
        x = PrefixAmo.Replace(x, "");
        x = PrefixLetter.Replace(x, "");
        x = BranchCode.Replace(x, "");
        x = NonWord.Replace(x, "");
        return x;
    }

    public static string NormalizeCore(string? s)
    {
        string k = NormalizeKey(s);
        return k.Replace("호텔", "").Replace("팰리스", "").Replace("서울", "");
    }

    private static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1.0;
        double dice = DiceBigrams(a, b);
        string shorter = a.Length <= b.Length ? a : b;
        string longer = a.Length <= b.Length ? b : a;
        if (shorter.Length >= 4 && longer.Contains(shorter, StringComparison.Ordinal))
        {
            double ratio = shorter.Length / (double)longer.Length;
            dice = Math.Max(dice, 0.82 + 0.18 * ratio);
        }
        return dice;
    }

    private static double DiceBigrams(string a, string b)
    {
        if (a.Length < 2 || b.Length < 2) return 0;
        var sa = new HashSet<string>(StringComparer.Ordinal);
        var sb = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < a.Length - 1; i++) sa.Add(a.Substring(i, 2));
        for (int i = 0; i < b.Length - 1; i++) sb.Add(b.Substring(i, 2));
        int inter = 0;
        foreach (var x in sa) if (sb.Contains(x)) inter++;
        return 2.0 * inter / (sa.Count + sb.Count);
    }
}

// ============================================================ helpers: date / number / template / filename
public static class PurchaseDateUtil
{
    public static bool TryParseDate(string? raw, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string s = raw.Trim();
        if (s.Length == 8 && s.All(char.IsDigit)
            && DateTime.TryParseExact(s, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            if (date.Year is >= 1900 and <= 2100) return true;
            date = default;
            return false;
        }
        if (DateTime.TryParse(s, new CultureInfo("ko-KR"), DateTimeStyles.None, out date)
            || DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            if (date.Year is >= 1900 and <= 2100) { date = date.Date; return true; }
        }
        date = default;
        return false;
    }

    /// <summary>사용자 입력 서식 보정: 날짜 전용 서식에서 소문자 mm(월)을 MM으로, DD를 dd로 바꾼다.</summary>
    public static string NormalizeFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format)) return "";
        string f = format.Trim();
        if (f is "원본" or "원본 그대로") return "";
        if (!Regex.IsMatch(f, "[hHsS]")) f = Regex.Replace(f, "mm", "MM");
        f = Regex.Replace(f, "DD", "dd");
        return f;
    }

    public static string Format(string? raw, string? format)
    {
        string value = (raw ?? "").Trim();
        string fmt = NormalizeFormat(format);
        if (fmt.Length == 0) return value;
        if (!TryParseDate(value, out var dt)) return value;
        try { return dt.ToString(fmt, CultureInfo.InvariantCulture); }
        catch (FormatException) { return value; }
    }
}

public static class PurchaseNumber
{
    public static bool TryParse(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string s = text.Trim().Replace(",", "");
        return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out value)
               || decimal.TryParse(s, NumberStyles.Number, new CultureInfo("ko-KR"), out value);
    }
}

public static class PurchaseTemplate
{
    private static readonly Regex TokenRegex = new(@"\{([^{}]+)\}", RegexOptions.Compiled);

    /// <summary>템플릿에서 참조하는 원본 컬럼 이름 목록. {컬럼}, {컬럼:서식} 형식. {{ 와 }} 는 문자로 취급.</summary>
    public static List<string> ExtractColumns(string? template)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(template)) return list;
        string s = template.Replace("{{", "\u0001").Replace("}}", "\u0002");
        foreach (Match m in TokenRegex.Matches(s))
        {
            string content = m.Groups[1].Value;
            int idx = content.IndexOf(':');
            string col = (idx >= 0 ? content[..idx] : content).Trim();
            if (col.Length > 0 && !list.Contains(col, StringComparer.OrdinalIgnoreCase)) list.Add(col);
        }
        return list;
    }

    public static string Render(string? template, ExcelTable table, IReadOnlyDictionary<string, string> row)
    {
        if (string.IsNullOrEmpty(template)) return "";
        string s = template.Replace("{{", "\u0001").Replace("}}", "\u0002");
        s = TokenRegex.Replace(s, m =>
        {
            string content = m.Groups[1].Value;
            int idx = content.IndexOf(':');
            string col = (idx >= 0 ? content[..idx] : content).Trim();
            string fmt = idx >= 0 ? content[(idx + 1)..] : "";
            string raw = table.Get(row, col);
            return fmt.Length > 0 ? PurchaseDateUtil.Format(raw, fmt) : raw.Trim();
        });
        return s.Replace("\u0001", "{").Replace("\u0002", "}");
    }
}

public static class PurchaseFileName
{
    private static readonly string[] KnownTokens = { "매입처", "오늘", "시작일", "종료일" };
    private static readonly Regex TokenRegex = new(@"\{([^{}]+)\}", RegexOptions.Compiled);

    public static List<string> GetUnknownTokens(string? pattern)
    {
        var unknown = new List<string>();
        if (string.IsNullOrEmpty(pattern)) return unknown;
        foreach (Match m in TokenRegex.Matches(pattern))
        {
            string content = m.Groups[1].Value;
            int idx = content.IndexOf(':');
            string name = (idx >= 0 ? content[..idx] : content).Trim();
            if (!KnownTokens.Contains(name) && !unknown.Contains(name)) unknown.Add(name);
        }
        return unknown;
    }

    /// <summary>확장자를 뺀 파일명을 만든다. 예: {매입처}_매입업로드_{오늘} → CJ프레시웨이_매입업로드_20261226</summary>
    public static string BuildBaseName(PurchaseVendorConfig vendor, DateTime today, DateTime? minDate, DateTime? maxDate)
    {
        string pattern = string.IsNullOrWhiteSpace(vendor.FileNamePattern) ? PurchaseUploadRules.DefaultFileNamePattern : vendor.FileNamePattern.Trim();
        string s = TokenRegex.Replace(pattern, m =>
        {
            string content = m.Groups[1].Value;
            int idx = content.IndexOf(':');
            string name = (idx >= 0 ? content[..idx] : content).Trim();
            string fmt = idx >= 0 ? content[(idx + 1)..].Trim() : "";
            switch (name)
            {
                case "매입처": return vendor.Name ?? "";
                case "오늘": return FormatDate(today, fmt);
                case "시작일": return FormatDate(minDate ?? today, fmt);
                case "종료일": return FormatDate(maxDate ?? minDate ?? today, fmt);
                default: return m.Value;
            }
        });
        return SanitizeName(s);
    }

    public static string Build(PurchaseVendorConfig vendor, DateTime today, DateTime? minDate, DateTime? maxDate)
    {
        string baseName = BuildBaseName(vendor, today, minDate, maxDate);
        string ext = string.Equals(vendor.Extension, "xls", StringComparison.OrdinalIgnoreCase) ? "xls" : "xlsx";
        // 규칙에 확장자를 직접 쓴 경우 중복되지 않게 제거
        if (baseName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) baseName = baseName[..^5];
        else if (baseName.EndsWith(".xls", StringComparison.OrdinalIgnoreCase)) baseName = baseName[..^4];
        if (baseName.Length == 0) baseName = "매입업로드";
        return $"{baseName}.{ext}";
    }

    private static string FormatDate(DateTime date, string fmt)
    {
        string f = PurchaseDateUtil.NormalizeFormat(fmt);
        if (f.Length == 0) f = "yyyyMMdd";
        try { return date.ToString(f, CultureInfo.InvariantCulture); }
        catch (FormatException) { return date.ToString("yyyyMMdd", CultureInfo.InvariantCulture); }
    }

    public static string SanitizeName(string? name)
    {
        string s = name ?? "";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s)
            sb.Append(invalid.Contains(ch) ? '_' : ch);
        return sb.ToString().Trim().TrimEnd('.');
    }
}
