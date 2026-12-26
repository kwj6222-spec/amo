using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AmojeHubUploader.Core;

public sealed class ItemComparisonRow
{
    public string SupplierItemCode { get; init; } = "";
    public string SourceItemName { get; init; } = "";
    public int OrderCount { get; init; }
    public decimal TotalQuantity { get; init; }
    public string Status { get; init; } = "";   // 코드 일치 / 이름 일치 / 이름 유사 / 미확인
    public string HubItemCode { get; init; } = "";
    public string HubItemName { get; init; } = "";
    public string HubSpec { get; init; } = "";
    public string HubCustomer { get; init; } = "";
    public double Similarity { get; init; }
}

/// <summary>
/// (선택) 허브메카 품목리스트와 아모제 주문 품목을 대조한다.
/// 업로드 파일의 품목코드/품목명은 아모제 원본(공급처품목코드/품목명)을 그대로 사용하므로,
/// 이 대조는 '허브메카에 이미 어떤 품목코드로 연결되어 있는지' 참고 확인용이다.
/// </summary>
public static class ItemListMatcher
{
    public sealed class ItemAggregate
    {
        public string HubKey = "";
        public string ItemCode = "";
        public string ItemName = "";
        public string Spec = "";
        public string Customer = "";
        public int Rows;
        public int DistinctCustomers;
    }

    public static List<ItemComparisonRow> Compare(IEnumerable<SourceOrder> orders, IReadOnlyList<HubItemRow> hubItems)
    {
        // 허브메카 품목리스트 집계
        var codeIndex = new Dictionary<string, Dictionary<string, ItemAggregate>>(StringComparer.OrdinalIgnoreCase);
        var nameIndex = new Dictionary<string, Dictionary<string, ItemAggregate>>(StringComparer.Ordinal);
        var allAggregates = new List<(ItemAggregate Agg, string NormName, HashSet<string> Customers)>();

        foreach (var group in hubItems.GroupBy(h => (h.ItemCode.Trim(), h.ItemName.Trim(), h.CustomerName.Trim())))
        {
            var first = group.First();
            var agg = new ItemAggregate
            {
                ItemCode = first.ItemCode.Trim(),
                ItemName = first.ItemName.Trim(),
                Spec = first.Spec.Trim(),
                Customer = first.CustomerName.Trim(),
                Rows = group.Count(),
                DistinctCustomers = group.Select(g => g.CustomerName.Trim()).Where(x => x.Length > 0).Distinct().Count(),
            };
            agg.HubKey = agg.ItemCode + "|" + agg.ItemName;
            string norm = NormalizeName(agg.ItemName);

            var sup = first.SupplierItemCode.Trim();
            if (sup.Length > 0)
            {
                if (!codeIndex.TryGetValue(sup, out var d)) codeIndex[sup] = d = new Dictionary<string, ItemAggregate>(StringComparer.Ordinal);
                if (!d.ContainsKey(agg.HubKey)) d[agg.HubKey] = agg;
            }
            if (norm.Length > 0)
            {
                if (!nameIndex.TryGetValue(norm, out var d2)) nameIndex[norm] = d2 = new Dictionary<string, ItemAggregate>(StringComparer.Ordinal);
                if (!d2.ContainsKey(agg.HubKey)) d2[agg.HubKey] = agg;
                allAggregates.Add((agg, norm, new HashSet<string>(group.Select(g => g.CustomerName.Trim()))));
            }
        }

        // 아모제 주문을 공급처품목코드 기준으로 집계
        var result = new List<ItemComparisonRow>();
        foreach (var g in orders.GroupBy(o => (o.SupplierItemCode ?? "").Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var code = g.Key;
            var srcName = g.GroupBy(o => o.ItemName).OrderByDescending(x => x.Count()).First().Key;
            string normSrc = NormalizeName(srcName);
            ItemComparisonRow row;

            if (code.Length > 0 && codeIndex.TryGetValue(code, out var byCode) && byCode.Count > 0)
            {
                var best = PickBest(byCode.Values);
                row = Make(code, srcName, g, "코드 일치", best, 1.0);
            }
            else if (normSrc.Length > 0 && nameIndex.TryGetValue(normSrc, out var byName) && byName.Count > 0)
            {
                var best = PickBest(byName.Values);
                row = Make(code, srcName, g, "이름 일치", best, 1.0);
            }
            else
            {
                ItemAggregate? best = null;
                double bestScore = 0;
                if (normSrc.Length > 0)
                {
                    foreach (var (agg, normName, _) in allAggregates)
                    {
                        double sc = NameSimilarity(normSrc, normName);
                        if (sc > bestScore) { bestScore = sc; best = agg; }
                    }
                }

                if (best != null && bestScore >= 0.50)
                    row = Make(code, srcName, g, "이름 유사", best, bestScore);
                else
                    row = new ItemComparisonRow
                    {
                        SupplierItemCode = code,
                        SourceItemName = srcName,
                        OrderCount = g.Count(),
                        TotalQuantity = g.Sum(o => o.Quantity),
                        Status = "미확인",
                        Similarity = bestScore,
                    };
            }
            result.Add(row);
        }

        return result
            .OrderBy(r => StatusOrder(r.Status))
            .ThenByDescending(r => r.OrderCount)
            .ThenBy(r => r.SupplierItemCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static int StatusOrder(string s) => s switch
    {
        "미확인" => 0,
        "이름 유사" => 1,
        "이름 일치" => 2,
        _ => 3,
    };

    private static ItemAggregate PickBest(IEnumerable<ItemAggregate> items)
        => items.OrderByDescending(a => a.Rows).ThenBy(a => a.ItemCode, StringComparer.Ordinal).First();

    private static ItemComparisonRow Make(string code, string srcName, IEnumerable<SourceOrder> g, string status, ItemAggregate best, double similarity)
        => new()
        {
            SupplierItemCode = code,
            SourceItemName = srcName,
            OrderCount = g.Count(),
            TotalQuantity = g.Sum(o => o.Quantity),
            Status = status,
            HubItemCode = best.ItemCode,
            HubItemName = best.ItemName,
            HubSpec = best.Spec,
            HubCustomer = best.Customer,
            Similarity = similarity,
        };

    // ------------------------------------------------------------------ name normalization
    private static readonly Regex BracketTag = new(@"\[[^\]]{1,14}\]", RegexOptions.Compiled);
    private static readonly Regex ParenTag = new(@"\(\s*(?:st|d-2|d|dawn|c|w|f|g|oa|i|ut|비젼|비전|아모제|아모제전용)\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex NonWord = new(@"[^0-9a-z가-힣]", RegexOptions.Compiled);

    /// <summary>품목명 비교용 정규화: [A]/(D)/아모제/프로모션 등 태그·기호 제거.</summary>
    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        string s = name.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        s = s.Replace('（', '(').Replace('）', ')').Replace('％', '%');
        s = BracketTag.Replace(s, " ");
        s = ParenTag.Replace(s, " ");
        // 품목명 안의 괄호는 내용만 남긴다 (예: "토마토(국내산/상급)" → "토마토국내산상급")
        s = s.Replace("(", " ").Replace(")", " ");
        s = s.Replace("아모제전용", " ").Replace("아모제", " ").Replace("프로모션", " ")
             .Replace("스마트팜", " ").Replace("너랑", " ").Replace("주식회사", " ");
        s = NonWord.Replace(s, "");
        return s;
    }

    public static double DiceBigrams(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a.Length == 1 || b.Length == 1) return a == b ? 1 : 0;
        var setA = new HashSet<string>();
        for (int i = 0; i < a.Length - 1; i++) setA.Add(a.Substring(i, 2));
        var setB = new HashSet<string>();
        for (int i = 0; i < b.Length - 1; i++) setB.Add(b.Substring(i, 2));
        int inter = 0;
        foreach (var x in setA) if (setB.Contains(x)) inter++;
        return 2.0 * inter / (setA.Count + setB.Count);
    }

    public static double NameSimilarity(string normA, string normB)
    {
        if (normA.Length == 0 || normB.Length == 0) return 0;
        if (normA == normB) return 1.0;
        double dice = DiceBigrams(normA, normB);
        if (normA.Length >= 4 && normB.Length >= 4 && (normA.Contains(normB) || normB.Contains(normA)))
        {
            double ratio = Math.Min(normA.Length, normB.Length) / (double)Math.Max(normA.Length, normB.Length);
            dice = Math.Max(dice, 0.80 + 0.15 * ratio);
        }
        return dice;
    }
}
