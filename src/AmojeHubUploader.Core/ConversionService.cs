namespace AmojeHubUploader.Core;

/// <summary>
/// 아모제 주문 데이터를 허브메카 업로드 데이터로 변환하고, 리드타임(LT) 슬롯별로 추출한다.
/// 변환 규칙(기존 '아모제 발주 업로드양식' / 실제 허브메카 업로드 파일과 동일):
///   매출처코드 ← 거래처코드
///   매출처명   ← 거래처코드 매핑표의 허브메카 매출처명 (예: AMO) ...)
///   품목코드   ← 공급처품목코드
///   품목명     ← 품목명
///   수량       ← 수량
///   규격       ← 규격
///   과세여부   ← 부가세포함여부
///   단위       ← 주문단위
///   단가       ← 단가
///   비고       ← 특이사항
/// </summary>
public sealed class ConversionService
{
    private readonly List<SourceOrder> _orders;
    private readonly CustomerMapping _mapping;
    public DateTime WorkDate { get; set; }

    public ConversionService(IEnumerable<SourceOrder> orders, CustomerMapping mapping, DateTime workDate)
    {
        _orders = orders.ToList();
        _mapping = mapping;
        WorkDate = workDate.Date;
    }

    public IReadOnlyList<SourceOrder> Orders => _orders;
    public CustomerMapping Mapping => _mapping;

    /// <summary>작업일 기준 n번째 업무일(일요일·공휴일 제외, 토요일 포함 — 기존 엑셀 WORKDAY.INTL과 동일).</summary>
    public DateTime GetAutoDate(int lt) => KoreanHolidayService.AddWorkdays(WorkDate, lt);

    public IReadOnlyList<(DateTime Date, int Count, decimal Quantity)> GetDataDates(int lt)
        => _orders.Where(o => o.Lt == lt)
            .GroupBy(o => o.ReceiptDate.Date)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, g.Count(), g.Sum(o => o.Quantity)))
            .ToList();

    /// <summary>
    /// 해당 LT의 추천 입고일. 작업일 기준 자동 계산일(auto)에 데이터가 있으면 그대로,
    /// 없으면 실제 데이터가 있는 날짜 중 auto와 가장 가까운 날짜를 사용한다.
    /// </summary>
    public DateTime SuggestDate(int lt, out bool fromData)
    {
        var auto = GetAutoDate(lt);
        var data = GetDataDates(lt);
        if (data.Count == 0 || data.Any(d => d.Date == auto)) { fromData = false; return auto; }

        var pool = data.Where(d => d.Date >= WorkDate.Date).ToList();
        if (pool.Count == 0) pool = data.ToList();
        var pick = pool
            .OrderBy(d => Math.Abs((d.Date - auto).TotalDays))
            .ThenBy(d => d.Date < auto ? 1 : 0)
            .ThenBy(d => d.Date)
            .First();
        fromData = true;
        return pick.Date;
    }

    /// <summary>기본 슬롯: LT1~3 사용, 데이터에 LT4가 있으면 LT4도 사용. 입고일은 데이터를 고려해 추천.</summary>
    public List<SlotSelection> CreateDefaultSlots()
    {
        var slots = new List<SlotSelection>();
        for (int lt = 1; lt <= 4; lt++)
        {
            bool hasData = _orders.Any(o => o.Lt == lt);
            slots.Add(new SlotSelection
            {
                Lt = lt,
                Enabled = lt <= 3 || hasData,
                ReceiptDate = SuggestDate(lt, out _),
                ManuallySet = false,
            });
        }
        return slots;
    }

    /// <summary>작업일 기준 자동 계산일로 슬롯 입고일을 재설정(데이터와 무관).</summary>
    public void ResetSlotsToAuto(IList<SlotSelection> slots)
    {
        foreach (var s in slots)
        {
            s.ReceiptDate = GetAutoDate(s.Lt);
            s.ManuallySet = false;
        }
    }

    /// <summary>각 LT의 실제 데이터 입고일(가장 가까운 날짜)로 슬롯 입고일을 맞춘다.</summary>
    public void FitSlotsToData(IList<SlotSelection> slots)
    {
        foreach (var s in slots)
        {
            s.ReceiptDate = SuggestDate(s.Lt, out _);
            s.ManuallySet = false;
        }
    }

    public ConversionResult Evaluate(IReadOnlyList<SlotSelection> slots)
    {
        var orderedSlots = slots.Where(s => s.Enabled).OrderBy(s => s.Lt).ToList();
        var covered = new HashSet<int>();
        var issues = new List<IssueRow>();
        var slotResults = new List<SlotResult>();
        var allRows = new List<UploadRow>();
        int excludedTotal = 0;
        int unmappedRowsTotal = 0;

        foreach (var slot in orderedSlots)
        {
            var matched = _orders
                .Where(o => o.Lt == slot.Lt && o.ReceiptDate.Date == slot.ReceiptDate.Date)
                .ToList();

            var rows = new List<UploadRow>();
            int excluded = 0;
            int unmapped = 0;

            foreach (var o in matched)
            {
                covered.Add(o.ExcelRow);
                var res = _mapping.Resolve(o.CustomerCode, o.CustomerName);

                if (res.Status == CustomerMapStatus.Deleted)
                {
                    excluded++;
                    excludedTotal++;
                    issues.Add(new IssueRow
                    {
                        Type = "매핑 제외",
                        Lt = o.Lt,
                        ReceiptDate = o.ReceiptDate,
                        CustomerCode = o.CustomerCode,
                        CustomerName = o.CustomerName,
                        ItemName = o.ItemName,
                        Reason = "거래처 매핑이 '삭제'로 지정되어 업로드에서 제외됨",
                    });
                    continue;
                }

                if (res.Status == CustomerMapStatus.Unmapped)
                {
                    unmapped++;
                    unmappedRowsTotal++;
                    issues.Add(new IssueRow
                    {
                        Type = "미등록 거래처",
                        Lt = o.Lt,
                        ReceiptDate = o.ReceiptDate,
                        CustomerCode = o.CustomerCode,
                        CustomerName = o.CustomerName,
                        ItemName = o.ItemName,
                        Reason = $"거래처 매핑에 없어 원본 거래처명('{o.CustomerName}')을 매출처명으로 사용",
                    });
                }

                var row = BuildUploadRow(o, res);
                rows.Add(row);
                allRows.Add(row);
            }

            slotResults.Add(new SlotResult
            {
                Slot = slot,
                Rows = rows,
                ExcludedCount = excluded,
                UnmappedCustomerRows = unmapped,
            });
        }

        // 어떤 슬롯에도 포함되지 않은 원본 주문
        var uncovered = new List<SourceOrder>();
        foreach (var o in _orders)
        {
            if (covered.Contains(o.ExcelRow)) continue;
            uncovered.Add(o);

            var slot = orderedSlots.FirstOrDefault(s => s.Lt == o.Lt);
            string reason;
            if (slot == null)
            {
                reason = $"LT{o.Lt} 슬롯이 사용되지 않아 제외됨 (원본 입고일 {DisplayFormat.Date(o.ReceiptDate)})";
            }
            else
            {
                var dates = GetDataDates(o.Lt);
                var dateList = string.Join(", ", dates.Select(d => $"{d.Date:MM-dd}({d.Count}건)"));
                reason = $"LT{o.Lt} 슬롯 입고일({DisplayFormat.Date(slot.ReceiptDate)})과 원본 입고일({DisplayFormat.Date(o.ReceiptDate)})이 달라 제외됨 · LT{o.Lt} 데이터 입고일: {dateList}";
            }

            issues.Add(new IssueRow
            {
                Type = "미포함",
                Lt = o.Lt,
                ReceiptDate = o.ReceiptDate,
                CustomerCode = o.CustomerCode,
                CustomerName = o.CustomerName,
                ItemName = o.ItemName,
                Reason = reason,
            });
        }

        return new ConversionResult
        {
            WorkDate = WorkDate,
            Slots = slotResults,
            AllRows = allRows,
            Issues = issues
                .OrderBy(i => IssueOrder(i.Type))
                .ThenBy(i => i.Lt)
                .ThenBy(i => i.ReceiptDate)
                .ThenBy(i => i.CustomerCode, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            SourceOrderCount = _orders.Count,
            CoveredSourceCount = covered.Count,
            UncoveredSourceCount = uncovered.Count,
            ExcludedSourceCount = excludedTotal,
            UnmappedCustomerRowCount = unmappedRowsTotal,
        };
    }

    private static int IssueOrder(string type) => type switch
    {
        "미등록 거래처" => 0,
        "매핑 제외" => 1,
        _ => 2,
    };

    public static UploadRow BuildUploadRow(SourceOrder o, CustomerResolution res)
    {
        return new UploadRow
        {
            Lt = o.Lt,
            ReceiptDate = o.ReceiptDate,
            CustomerCode = o.CustomerCode,
            CustomerName = res.HubName,
            ItemCode = o.SupplierItemCode,
            ItemName = o.ItemName,
            Quantity = o.Quantity,
            Spec = o.Spec,
            Taxable = o.VatIncluded,
            Unit = o.OrderUnit,
            UnitPrice = o.UnitPrice,
            Note = o.Notes,
            SourceRow = o.ExcelRow,
            SourceCustomerName = o.CustomerName,
            CustomerStatus = res.Status,
            OrderNo = o.OrderNo,
        };
    }
}
