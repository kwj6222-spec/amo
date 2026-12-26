using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AmojeHubUploader.Core;

Console.OutputEncoding = Encoding.UTF8;

try
{
    return Run(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine("[오류] " + ex.Message);
    if (Environment.GetEnvironmentVariable("AMO_DEBUG") == "1") Console.Error.WriteLine(ex);
    return 1;
}

static int Run(string[] args)
{
    if (args.Length == 0 || args[0] is "-h" or "--help" or "/?")
    {
        Console.WriteLine("""
            아모제 주문 → 허브메카 업로드 변환 CLI

            사용법:
              amo-convert --input <아모제주문.xlsx> --out <출력폴더> [옵션]

            옵션:
              --work <yyyy-MM-dd>        작업일 (기본: 오늘)
              --lt1 <yyyy-MM-dd>         LT1 입고일 직접 지정
              --lt2 <yyyy-MM-dd>         LT2 입고일 직접 지정
              --lt3 <yyyy-MM-dd>         LT3 입고일 직접 지정
              --lt4 <yyyy-MM-dd>         LT4 입고일 직접 지정 (LT4 사용)
              --enable-lt4               LT4 슬롯 사용 (입고일은 자동 추천)
              --disable <1,2,3>          사용하지 않을 LT (쉼표 구분)
              --format xls|xlsx          출력 형식 (기본 xls = 허브메카 업로드용)
              --prefix <문자열>          파일명 접두어 (기본 아모제)
              --items <품목리스트.xlsx>  허브메카 품목리스트 대조(선택)
              --mapping <매핑.json>      거래처 매핑 JSON 불러오기(선택)
              --report <report.json>     결과 리포트 JSON 저장(선택)
              --holidays <연도>          (진단) 해당 연도 공휴일 목록 출력
              --garak <yyyy-MM>          (진단) 해당 월 가락시장 휴무/마감/시작일 출력
            """);
        return 0;
    }

    string? input = null, outDir = null, itemsPath = null, mappingPath = null, reportPath = null, prefix = "아모제", format = "xls";
    DateTime? work = null;
    var ltDates = new Dictionary<int, DateTime>();
    string? disable = null;
    bool enableLt4 = false;

    for (int i = 0; i < args.Length; i++)
    {
        string a = args[i];
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{a} 옵션에 값이 없습니다.");
        switch (a)
        {
            case "--input": input = Next(); break;
            case "--out": outDir = Next(); break;
            case "--work": work = DateTime.Parse(Next()); break;
            case "--lt1": ltDates[1] = DateTime.Parse(Next()); break;
            case "--lt2": ltDates[2] = DateTime.Parse(Next()); break;
            case "--lt3": ltDates[3] = DateTime.Parse(Next()); break;
            case "--lt4": ltDates[4] = DateTime.Parse(Next()); break;
            case "--enable-lt4": enableLt4 = true; break;
            case "--disable": disable = Next(); break;
            case "--format": format = Next().ToLowerInvariant(); break;
            case "--prefix": prefix = Next(); break;
            case "--items": itemsPath = Next(); break;
            case "--mapping": mappingPath = Next(); break;
            case "--report": reportPath = Next(); break;
            case "--holidays":
                {
                    int y = int.Parse(Next());
                    Console.WriteLine($"== {y}년 대한민국 공휴일 ==");
                    foreach (var h in KoreanHolidayService.GetHolidays(y))
                        Console.WriteLine($"{h.Date:yyyy-MM-dd} ({Weekday(h.Date)}) {h.Name}");
                    return 0;
                }
            case "--garak":
                {
                    var ym = Next().Split('-');
                    int y = int.Parse(ym[0]), m = int.Parse(ym[1]);
                    Console.WriteLine($"== {y}년 {m}월 가락시장 경매 일정 ==");
                    foreach (var d in GarakMarketService.GetMonth(y, m))
                    {
                        if (!d.HasAnySpecial) continue;
                        var tags = new List<string>();
                        if (d.HasClosedDay) tags.Add("휴무");
                        if (d.HasEnd) tags.Add("경매마감");
                        if (d.HasStart) tags.Add("경매시작");
                        Console.WriteLine($"{d.Date:yyyy-MM-dd} ({Weekday(d.Date)}) [{string.Join("/", tags)}] {string.Join(" | ", d.Details)}");
                    }
                    return 0;
                }
            default:
                throw new ArgumentException("알 수 없는 옵션: " + a);
        }
    }

    if (string.IsNullOrWhiteSpace(input)) throw new ArgumentException("--input 옵션이 필요합니다.");
    if (string.IsNullOrWhiteSpace(outDir)) throw new ArgumentException("--out 옵션이 필요합니다.");

    var read = ExcelOrderReader.ReadOrders(input);
    var mapping = CustomerMapping.CreateDefault();
    if (!string.IsNullOrWhiteSpace(mappingPath)) mapping.LoadJson(mappingPath, replace: true);
    var service = new ConversionService(read.Orders, mapping, work ?? DateTime.Today);
    var slots = service.CreateDefaultSlots();

    if (enableLt4) slots.First(s => s.Lt == 4).Enabled = true;
    if (!string.IsNullOrWhiteSpace(disable))
    {
        foreach (var p in disable.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (int.TryParse(p, out int lt))
                slots.FirstOrDefault(s => s.Lt == lt)!.Enabled = false;
    }
    foreach (var (lt, date) in ltDates)
    {
        var s = slots.First(x => x.Lt == lt);
        s.Enabled = true;
        s.ReceiptDate = date.Date;
        s.ManuallySet = true;
    }

    var result = service.Evaluate(slots);
    bool xlsx = format == "xlsx";
    if (format is not ("xls" or "xlsx")) throw new ArgumentException("--format 은 xls 또는 xlsx 만 가능합니다.");

    var outcome = ExportService.Export(result, outDir, prefix, xlsx);

    Console.WriteLine($"원본: {read.FilePath}  (시트 {read.SheetName}, 주문 {read.Orders.Count}건)");
    Console.WriteLine($"작업일: {DisplayFormat.DateWeekday(service.WorkDate)}");
    foreach (var slot in result.Slots)
    {
        var s = slot.Slot;
        Console.WriteLine($"  LT{s.Lt} {(s.Enabled ? "사용" : "미사용")} · 입고일 {DisplayFormat.DateWeekday(s.ReceiptDate)} · {slot.RowCount}건 / 수량 {DisplayFormat.Number(slot.TotalQuantity)}");
    }
    Console.WriteLine($"포함 {result.AllRows.Count}건 · 미포함 {result.UncoveredSourceCount}건 · 매핑제외 {result.ExcludedSourceCount}건 · 미등록 거래처 {result.UnmappedCustomerRowCount}건");
    foreach (var f in outcome.Files)
        Console.WriteLine($"  파일: {f.Path} ({f.RowCount}건)");
    foreach (var msg in outcome.Messages.Where(m => !m.StartsWith("생성:")))
        Console.WriteLine("  참고: " + msg);
    foreach (var w in read.Warnings.Take(10)) Console.WriteLine("  경고: " + w);

    List<ItemComparisonRow>? comparison = null;
    if (!string.IsNullOrWhiteSpace(itemsPath))
    {
        var itemRead = ExcelOrderReader.ReadItemList(itemsPath);
        comparison = ItemListMatcher.Compare(read.Orders, itemRead.Items);
        Console.WriteLine($"품목리스트 대조: 코드일치 {comparison.Count(c => c.Status == "코드 일치")} / 이름일치 {comparison.Count(c => c.Status == "이름 일치")} / 이름유사 {comparison.Count(c => c.Status == "이름 유사")} / 미확인 {comparison.Count(c => c.Status == "미확인")} (총 {comparison.Count}품목)");
    }

    if (!string.IsNullOrWhiteSpace(reportPath))
    {
        var report = new
        {
            input = read.FilePath,
            workDate = DisplayFormat.Date(service.WorkDate),
            outputFolder = outcome.OutputFolder,
            files = outcome.Files.Select(f => new { f.Lt, receiptDate = DisplayFormat.Date(f.ReceiptDate), f.FileName, f.RowCount, f.TotalQuantity }),
            sourceRows = read.Orders.Count,
            includedRows = result.AllRows.Count,
            uncoveredRows = result.UncoveredSourceCount,
            excludedRows = result.ExcludedSourceCount,
            unmappedCustomerRows = result.UnmappedCustomerRowCount,
            slots = result.Slots.Select(s => new { s.Slot.Lt, s.Slot.Enabled, receiptDate = DisplayFormat.Date(s.Slot.ReceiptDate), rows = s.RowCount, quantity = s.TotalQuantity }),
            issues = result.Issues.Select(i => new { i.Type, i.Lt, receiptDate = DisplayFormat.Date(i.ReceiptDate), i.CustomerCode, i.CustomerName, i.ItemName, i.Reason }),
            itemComparison = comparison?.Select(c => new { c.SupplierItemCode, c.SourceItemName, c.OrderCount, c.Status, c.HubItemCode, c.HubItemName, c.HubCustomer, similarity = Math.Round(c.Similarity, 3) }),
        };
        File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }), new UTF8Encoding(false));
        Console.WriteLine("리포트 저장: " + Path.GetFullPath(reportPath));
    }

    return outcome.Files.Count > 0 ? 0 : 2;
}

static string Weekday(DateTime d)
{
    string[] w = { "일", "월", "화", "수", "목", "금", "토" };
    return w[(int)d.DayOfWeek];
}

