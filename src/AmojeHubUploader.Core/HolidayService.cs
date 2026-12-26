using System.Globalization;

namespace AmojeHubUploader.Core;

public enum HolidayKind
{
    PublicHoliday,
    Substitute,
    Election,
    Temporary,
}

public sealed record HolidayInfo(DateTime Date, string Name, HolidayKind Kind);

/// <summary>
/// 대한민국 공휴일(관공서의 공휴일에 관한 규정) 계산.
/// - 양력 고정 공휴일 + 음력(설날 연휴/부처님오신날/추석 연휴) + 대체공휴일 규칙을 계산한다.
/// - 2026년부터 시행된 노동절(5/1)·제헌절(7/17) 공휴일 지정을 반영한다.
/// - 선거일/임시공휴일은 별도 표로 보완한다.
/// - 업무일 계산은 기존 엑셀 양식(WORKDAY.INTL, weekend=11)과 동일하게 '일요일 + 공휴일'만 제외한다.
///   (토요일은 업무일로 계산)
/// </summary>
public static class KoreanHolidayService
{
    private static readonly object Gate = new();
    private static readonly Dictionary<int, IReadOnlyList<HolidayInfo>> Cache = new();
    private static readonly KoreanLunisolarCalendar Lunar = new();

    // 선거일·임시공휴일 (법령/정부 발표)
    private static readonly (DateTime Date, string Name, HolidayKind Kind)[] Extras =
    {
        (new DateTime(2024, 4, 10), "제22대 국회의원선거", HolidayKind.Election),
        (new DateTime(2024, 10, 1), "국군의 날(임시공휴일)", HolidayKind.Temporary),
        (new DateTime(2025, 1, 27), "임시공휴일", HolidayKind.Temporary),
        (new DateTime(2025, 6, 3), "제21대 대통령선거", HolidayKind.Election),
        (new DateTime(2026, 6, 3), "제9회 전국동시지방선거", HolidayKind.Election),
    };

    private sealed class HolidayGroup
    {
        public DateTime Start;
        public DateTime End;
        public bool IsBlock;
        public bool SubstituteEligible;
        public string[] Names = Array.Empty<string>();
        public string SubName = "";
    }

    public static IReadOnlyList<HolidayInfo> GetHolidays(int year)
    {
        lock (Gate)
        {
            if (Cache.TryGetValue(year, out var cached)) return cached;
            var list = BuildYear(year);
            Cache[year] = list;
            return list;
        }
    }

    public static HolidayInfo? FindHoliday(DateTime date)
    {
        date = date.Date;
        foreach (var h in GetHolidays(date.Year))
            if (h.Date == date) return h;
        return null;
    }

    public static bool IsHoliday(DateTime date) => FindHoliday(date) != null;

    /// <summary>일요일 또는 공휴일 여부(업무 제외일). 토요일은 제외하지 않는다(엑셀 WORKDAY.INTL weekend=11과 동일).</summary>
    public static bool IsNonWorkingDay(DateTime date)
        => date.DayOfWeek == DayOfWeek.Sunday || IsHoliday(date);

    /// <summary>start 이후 workdays번째 업무일(일요일·공휴일 제외, 토요일 포함).</summary>
    public static DateTime AddWorkdays(DateTime start, int workdays)
    {
        if (workdays < 0) throw new ArgumentOutOfRangeException(nameof(workdays));
        var d = start.Date;
        int added = 0;
        while (added < workdays)
        {
            d = d.AddDays(1);
            if (!IsNonWorkingDay(d)) added++;
        }
        return d;
    }

    /// <summary>설날/추석 3일 연휴(전날·당일·다음날)를 반환.</summary>
    public static (DateTime First, DateTime Mid, DateTime Last) GetLunarBlock(int solarYear, bool chuseok)
    {
        var mid = LunarToSolar(solarYear, chuseok ? 8 : 1, chuseok ? 15 : 1);
        return (mid.AddDays(-1), mid, mid.AddDays(1));
    }

    /// <summary>음력 월/일 → 양력 날짜 (해당 양력연도 내에서 검색).</summary>
    public static DateTime LunarToSolar(int solarYear, int lunarMonth, int lunarDay)
    {
        // 음력 1/1, 4/8, 8/15 은 모두 해당 양력연도 안에 들어온다.
        for (var d = new DateTime(solarYear, 1, 1); d.Year == solarYear; d = d.AddDays(1))
        {
            int ly = Lunar.GetYear(d);
            if (ly != solarYear) continue;
            int leap = Lunar.GetLeapMonth(ly);
            int idx = lunarMonth + (leap > 0 && lunarMonth >= leap ? 1 : 0);
            if (Lunar.GetMonth(d) == idx && Lunar.GetDayOfMonth(d) == lunarDay && !Lunar.IsLeapMonth(ly, idx))
                return d;
        }
        throw new InvalidOperationException($"음력 {solarYear}-{lunarMonth}-{lunarDay} 변환 실패");
    }

    private static IReadOnlyList<HolidayInfo> BuildYear(int year)
    {
        var map = new SortedDictionary<DateTime, HolidayInfo>();
        var groups = new List<HolidayGroup>();

        void Single(DateTime date, string name, bool substituteEligible)
        {
            groups.Add(new HolidayGroup
            {
                Start = date, End = date, IsBlock = false,
                SubstituteEligible = substituteEligible,
                Names = new[] { name }, SubName = name,
            });
        }

        void Block((DateTime First, DateTime Mid, DateTime Last) b, string midName)
        {
            groups.Add(new HolidayGroup
            {
                Start = b.First, End = b.Last, IsBlock = true,
                SubstituteEligible = true,
                Names = new[] { midName + " 연휴", midName, midName + " 연휴" },
                SubName = midName,
            });
        }

        var seollal = GetLunarBlock(year, chuseok: false);
        var chuseok = GetLunarBlock(year, chuseok: true);
        var buddha = LunarToSolar(year, 4, 8);

        Single(new DateTime(year, 1, 1), "신정", substituteEligible: false);
        Block(seollal, "설날");
        Single(new DateTime(year, 3, 1), "삼일절", substituteEligible: true);
        if (year >= 2026) Single(new DateTime(year, 5, 1), "노동절", substituteEligible: true);
        Single(new DateTime(year, 5, 5), "어린이날", substituteEligible: true);
        Single(buddha, "부처님오신날", substituteEligible: true);
        Single(new DateTime(year, 6, 6), "현충일", substituteEligible: false);
        if (year >= 2026) Single(new DateTime(year, 7, 17), "제헌절", substituteEligible: true);
        Single(new DateTime(year, 8, 15), "광복절", substituteEligible: true);
        Block(chuseok, "추석");
        Single(new DateTime(year, 10, 3), "개천절", substituteEligible: true);
        Single(new DateTime(year, 10, 9), "한글날", substituteEligible: true);
        Single(new DateTime(year, 12, 25), "기독탄신일", substituteEligible: true);

        // 선거일·임시공휴일은 미리 등록(대체공휴일이 겹치지 않도록)
        foreach (var (date, name, kind) in Extras)
            if (date.Year == year && !map.ContainsKey(date))
                map[date] = new HolidayInfo(date, name, kind);

        foreach (var g in groups.OrderBy(g => g.Start))
        {
            var dates = new List<DateTime>();
            for (var d = g.Start; d <= g.End; d = d.AddDays(1)) dates.Add(d);

            bool overlapExisting = dates.Any(map.ContainsKey);
            bool weekendOverlap = g.IsBlock
                ? dates.Any(d => d.DayOfWeek == DayOfWeek.Sunday)
                : g.Start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

            for (int i = 0; i < dates.Count; i++)
                if (!map.ContainsKey(dates[i]))
                    map[dates[i]] = new HolidayInfo(dates[i], g.Names[Math.Min(i, g.Names.Length - 1)], HolidayKind.PublicHoliday);

            if (g.SubstituteEligible && (overlapExisting || weekendOverlap))
            {
                var sub = g.End.AddDays(1);
                while (sub.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || map.ContainsKey(sub))
                    sub = sub.AddDays(1);
                map[sub] = new HolidayInfo(sub, $"대체공휴일({g.SubName})", HolidayKind.Substitute);
            }
        }

        return map.Values.OrderBy(h => h.Date).ToList();
    }
}
