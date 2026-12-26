namespace AmojeHubUploader.Core;

/// <summary>가락시장 경매 부류별 휴업 전 '경매 종료일(마감)'과 휴업 후 '경매 시작일(재개)'.</summary>
public sealed record GarakAuctionItem(
    string Category,
    DateTime EndDate,
    string EndNote,
    DateTime StartDate,
    string StartNote);

public sealed class GarakEvent
{
    public string Title { get; init; } = "";
    public string Note { get; init; } = "";
    public IReadOnlyList<GarakAuctionItem> Items { get; init; } = Array.Empty<GarakAuctionItem>();
}

/// <summary>특정 날짜의 가락시장 경매/휴무 요약.</summary>
public sealed class GarakDayInfo
{
    public DateTime Date { get; init; }
    public bool IsSunday { get; init; }
    public List<string> ClosedCategories { get; init; } = new();
    public List<string> EndCategories { get; init; } = new();
    public List<string> StartCategories { get; init; } = new();
    public List<string> Details { get; init; } = new();

    public bool HasClosedDay => IsSunday || ClosedCategories.Count > 0;
    public bool HasEnd => EndCategories.Count > 0;
    public bool HasStart => StartCategories.Count > 0;
    public bool HasAnySpecial => HasClosedDay || HasEnd || HasStart;
}

/// <summary>
/// 가락시장(서울시농수산식품공사) 경매 휴무일 및 경매 마감/시작일.
/// 2026년 정기 휴무(매주 일요일, 신정, 설·추석 연휴, 하계 휴업, 개장일 탄력운영 시범휴업 5회)와
/// 2026년 신년, 2027년 신년 일정을 수록했다. 그 외 연도의 신정·설·추석은 정기 휴무로 표시한다.
/// </summary>
public static class GarakMarketService
{
    public const string DataAsOf = "2026-12-26";
    public const string SourceNote = "서울시농수산식품공사 공지 기준 (2025-12-01 신년 / 2026-01-25 설 / 2026-04-14 시범휴업 / 2026-07-01 하계 / 2026-09-04 추석 / 2026-12-01 2027 신년)";

    private static GarakAuctionItem Item(string cat, DateTime end, string endNote, DateTime start, string startNote)
        => new(cat, end, endNote, start, startNote);

    private static DateTime D(int y, int m, int d) => new(y, m, d);

    public static IReadOnlyList<GarakEvent> Events { get; } = new List<GarakEvent>
    {
        new()
        {
            Title = "2026년 신년 연휴",
            Items = new[]
            {
                Item("채소", D(2025,12,30), "저녁 경매까지", D(2026,1,2), "저녁 경매부터"),
                Item("과일", D(2025,12,31), "아침 경매까지", D(2026,1,3), "새벽 경매부터"),
                Item("선어·패류", D(2025,12,31), "아침 경매까지", D(2026,1,2), "새벽 경매부터"),
                Item("건어", D(2025,12,31), "아침 경매까지", D(2026,1,3), "아침 경매부터"),
            },
        },
        new()
        {
            Title = "2026년 설 연휴",
            Items = new[]
            {
                Item("채소", D(2026,2,15), "저녁 경매까지", D(2026,2,19), "저녁 경매부터"),
                Item("과일", D(2026,2,16), "아침 경매까지", D(2026,2,20), "새벽 경매부터"),
                Item("선어·패류", D(2026,2,16), "아침 경매까지", D(2026,2,19), "저녁 경매부터"),
                Item("건어", D(2026,2,14), "아침 경매까지", D(2026,2,20), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "개장일 탄력운영 시범휴업 1회 (6/3)",
            Items = new[]
            {
                Item("채소", D(2026,6,1), "저녁 경매까지", D(2026,6,3), "저녁 경매부터"),
                Item("과일", D(2026,6,2), "아침 경매까지", D(2026,6,4), "새벽 경매부터"),
                Item("선어·패류", D(2026,6,2), "아침 경매까지", D(2026,6,3), "저녁 경매부터"),
                Item("건어", D(2026,6,2), "아침 경매까지", D(2026,6,4), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "개장일 탄력운영 시범휴업 2회 (7/8)",
            Items = new[]
            {
                Item("채소", D(2026,7,6), "저녁 경매까지", D(2026,7,8), "저녁 경매부터"),
                Item("과일", D(2026,7,7), "아침 경매까지", D(2026,7,9), "새벽 경매부터"),
                Item("선어·패류", D(2026,7,7), "아침 경매까지", D(2026,7,8), "저녁 경매부터"),
                Item("건어", D(2026,7,7), "아침 경매까지", D(2026,7,9), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "2026년 하계 휴업",
            Items = new[]
            {
                Item("채소", D(2026,7,30), "저녁 경매까지", D(2026,8,2), "저녁 경매부터"),
                Item("과일", D(2026,7,31), "아침 경매까지", D(2026,8,3), "새벽 경매부터"),
                Item("선어·패류", D(2026,7,31), "아침 경매까지", D(2026,8,2), "저녁 경매부터"),
                Item("건어", D(2026,7,28), "아침 경매까지", D(2026,8,3), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "2026년 추석 연휴",
            Items = new[]
            {
                Item("채소", D(2026,9,23), "저녁 경매까지", D(2026,9,27), "저녁 경매부터"),
                Item("과일", D(2026,9,24), "아침 경매까지", D(2026,9,28), "새벽 경매부터"),
                Item("선어·패류", D(2026,9,24), "아침 경매까지", D(2026,9,27), "저녁 경매부터"),
                Item("건어", D(2026,9,23), "아침 경매까지", D(2026,9,29), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "개장일 탄력운영 시범휴업 3회 (10/10)",
            Items = new[]
            {
                Item("채소", D(2026,10,8), "저녁 경매까지", D(2026,10,11), "저녁 경매부터"),
                Item("과일", D(2026,10,9), "아침 경매까지", D(2026,10,12), "새벽 경매부터"),
                Item("선어·패류", D(2026,10,9), "아침 경매까지", D(2026,10,11), "저녁 경매부터"),
                Item("건어", D(2026,10,9), "아침 경매까지", D(2026,10,12), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "개장일 탄력운영 시범휴업 4회 (11/7)",
            Items = new[]
            {
                Item("채소", D(2026,11,5), "저녁 경매까지", D(2026,11,8), "저녁 경매부터"),
                Item("과일", D(2026,11,6), "아침 경매까지", D(2026,11,9), "새벽 경매부터"),
                Item("선어·패류", D(2026,11,6), "아침 경매까지", D(2026,11,8), "저녁 경매부터"),
                Item("건어", D(2026,11,6), "아침 경매까지", D(2026,11,9), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "개장일 탄력운영 시범휴업 5회 (12/12)",
            Items = new[]
            {
                Item("채소", D(2026,12,10), "저녁 경매까지", D(2026,12,13), "저녁 경매부터"),
                Item("과일", D(2026,12,11), "아침 경매까지", D(2026,12,14), "새벽 경매부터"),
                Item("선어·패류", D(2026,12,11), "아침 경매까지", D(2026,12,13), "저녁 경매부터"),
                Item("건어", D(2026,12,11), "아침 경매까지", D(2026,12,14), "새벽 경매부터"),
            },
        },
        new()
        {
            Title = "2027년 신년 연휴",
            Items = new[]
            {
                Item("채소", D(2026,12,30), "저녁 경매까지", D(2027,1,3), "저녁 경매부터"),
                Item("과일", D(2026,12,31), "아침 경매까지", D(2027,1,4), "새벽 경매부터"),
                Item("선어·패류", D(2026,12,31), "아침 경매까지", D(2027,1,3), "새벽 경매부터"),
                Item("건어", D(2026,12,31), "아침 경매까지", D(2027,1,4), "새벽 경매부터"),
            },
        },
    };

    public static GarakDayInfo GetDayInfo(DateTime date)
    {
        date = date.Date;
        var info = new GarakDayInfo
        {
            Date = date,
            IsSunday = date.DayOfWeek == DayOfWeek.Sunday,
        };

        bool coveredBySpecial = false;

        foreach (var ev in Events)
        {
            var ends = new List<string>();
            var starts = new List<string>();
            var closed = new List<string>();

            foreach (var it in ev.Items)
            {
                if (date >= it.EndDate && date <= it.StartDate) coveredBySpecial = true;
                if (date == it.EndDate) ends.Add($"{it.Category}({it.EndNote})");
                if (date == it.StartDate) starts.Add($"{it.Category}({it.StartNote})");
                if (date > it.EndDate && date < it.StartDate) closed.Add(it.Category);
            }

            if (ends.Count == 0 && starts.Count == 0 && closed.Count == 0) continue;

            var parts = new List<string>();
            if (ends.Count > 0) parts.Add("경매 마감: " + string.Join(", ", ends));
            if (closed.Count > 0) parts.Add("휴무: " + string.Join(", ", closed));
            if (starts.Count > 0) parts.Add("경매 시작: " + string.Join(", ", starts));

            info.EndCategories.AddRange(ends);
            info.ClosedCategories.AddRange(closed);
            info.StartCategories.AddRange(starts);
            info.Details.Add($"[{ev.Title}] " + string.Join(" / ", parts));
        }

        // 공사 공지가 수록되지 않은 연도의 신정·설·추석은 정기 휴무로 안내
        if (!coveredBySpecial)
        {
            bool genericClosed = date.Month == 1 && date.Day == 1;
            string genericName = "신정";
            if (!genericClosed)
            {
                var seollal = KoreanHolidayService.GetLunarBlock(date.Year, chuseok: false);
                var chuseok = KoreanHolidayService.GetLunarBlock(date.Year, chuseok: true);
                if (date >= seollal.First && date <= seollal.Last) { genericClosed = true; genericName = "설 연휴"; }
                else if (date >= chuseok.First && date <= chuseok.Last) { genericClosed = true; genericName = "추석 연휴"; }
            }
            if (genericClosed)
            {
                info.ClosedCategories.Add($"{genericName}(정기)");
                info.Details.Add($"[정기 휴무] {genericName} — 경매 없음 (세부 경매 마감/시작일은 공사 공지 확인)");
            }
        }

        if (info.IsSunday)
            info.Details.Add("일요일 정기 휴무 — 경매 없음");

        return info;
    }

    /// <summary>해당 날짜가 속한 달의 모든 날짜 정보.</summary>
    public static List<GarakDayInfo> GetMonth(int year, int month)
    {
        var list = new List<GarakDayInfo>();
        int days = DateTime.DaysInMonth(year, month);
        for (int d = 1; d <= days; d++) list.Add(GetDayInfo(new DateTime(year, month, d)));
        return list;
    }
}
