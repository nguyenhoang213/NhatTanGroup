
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

// =============================================
// KẾT QUẢ CHẤM CÔNG TỪNG KHUNG GIỜ
// =============================================

public sealed record PersonalPeriodResult(
    int PeriodIndex,
    DateTime ExpectedStart,
    DateTime ExpectedEnd,
    DateTime? RequiredStart,
    DateTime? RequiredEnd,
    DateTimeOffset? CheckIn,
    DateTimeOffset? CheckOut,
    int PlannedMinutes,
    int RequiredMinutes,
    int ApprovedLeaveMinutes,
    int? WorkedMinutes,
    int? LateMinutes,
    int? EarlyMinutes,
    int? EarlyArrivalMinutes,
    int? LateDepartureMinutes,
    int ApprovedLateMinutes,
    int ApprovedEarlyMinutes,
    bool IsFullyExcused,
    bool RequiresReview)
{
    public bool IsHolidayExcused { get; init; }
    public bool CheckInRequired { get; init; } = true;
    public bool CheckOutRequired { get; init; } = true;
    public bool CheckInFromSchedule { get; init; }
    public bool CheckOutFromSchedule { get; init; }
    public decimal RawLateMinutes { get; init; }
    public decimal RawEarlyMinutes { get; init; }
    public decimal LateViolationMinutes { get; init; }
    public decimal EarlyViolationMinutes { get; init; }
    public decimal? PreciseWorkedMinutes { get; init; }
    public bool HasLateViolation => LateViolationMinutes > 0 || LateMinutes > 0;
    public bool HasEarlyViolation => EarlyViolationMinutes > 0 || EarlyMinutes > 0;
    public DateTimeOffset? OriginalCheckIn { get; init; }
    public DateTimeOffset? OriginalCheckOut { get; init; }
    public int? ExplanationRequestId { get; init; }
    public WorkRequestStatus? ExplanationStatus { get; init; }
    public bool ExplanationConflict { get; init; }
    public string? ExplanationReason { get; init; }
    public bool IsComplete =>
        IsFullyExcused ||
        (IsHolidayExcused && !RequiresReview && !CheckIn.HasValue && !CheckOut.HasValue) ||
        (!RequiresReview &&
         CheckIn.HasValue &&
         CheckOut.HasValue &&
         CheckOut.Value > CheckIn.Value);

    public bool HasMissingPunch =>
        !IsFullyExcused && !(IsHolidayExcused && !CheckIn.HasValue && !CheckOut.HasValue) &&
        (!CheckIn.HasValue || !CheckOut.HasValue);
}

public sealed record AttendancePeriodAdjustment(int WorkRequestId, WorkRequestStatus Status,
    long WorkScheduleId, int PeriodIndex, DateTime ExpectedStart, DateTime ExpectedEnd,
    DateTimeOffset? OriginalCheckIn, DateTimeOffset? OriginalCheckOut,
    DateTimeOffset? ApprovedCheckIn, DateTimeOffset? ApprovedCheckOut,
    bool ExcuseLateArrival, bool ExcuseEarlyDeparture, string? ScheduleFingerprint,
    string? Reason = null);

// =============================================
// KẾT QUẢ CHẤM CÔNG TOÀN CA
// =============================================

public sealed record PersonalShiftResult(
    long ScheduleId,
    DateOnly WorkDate,
    string Name,
    string Start,
    string End,
    decimal? PlannedCredit,
    DateTimeOffset? CheckIn,
    DateTimeOffset? CheckOut,
    int? WorkedMinutes,
    decimal? ActualCredit,
    int? LateMinutes,
    int? EarlyMinutes,
    int? EarlyArrivalMinutes,
    int? LateDepartureMinutes,
    int ApprovedLateMinutes,
    int ApprovedEarlyMinutes)
{
    public string Color { get; init; } = "#2563eb";
    public bool HasLateViolation => LateMinutes > 0 || Periods.Any(p=>p.HasLateViolation);
    public bool HasEarlyViolation => EarlyMinutes > 0 || Periods.Any(p=>p.HasEarlyViolation);
    public decimal? PreciseWorkedMinutes { get; init; }
    public decimal? UnroundedActualCredit { get; init; }
    public decimal PaidLeaveMinutes { get; init; }
    public decimal? PaidLeaveCredit { get; init; }
    public bool IsHolidayExcused { get; init; }
    public decimal? HolidayCredit { get; init; }
    public decimal? HolidayWorkedMinutes { get; init; }
    public decimal? NightWorkedMinutes { get; init; }
    public decimal? TotalPaidCredit => ActualCredit.HasValue && PaidLeaveCredit.HasValue && HolidayCredit.HasValue
        ? (IsHolidayExcused ? 0m : ActualCredit.Value) + PaidLeaveCredit.Value + HolidayCredit.Value : null;
    // Giữ nguyên các thuộc tính của phiên bản cũ
    public DateTime? RequiredStart { get; init; }

    public DateTime? RequiredEnd { get; init; }

    public int RequiredMinutes { get; init; }

    public int ApprovedLeaveMinutes { get; init; }

    public bool IsFullyExcused { get; init; }

    // Bổ sung kết quả theo từng khung giờ
    public IReadOnlyList<PersonalPeriodResult> Periods
    { get; init; } = Array.Empty<PersonalPeriodResult>();

    public bool RequiresReview =>
        Periods.Any(period => period.RequiresReview);

    public bool HasMissingPunch =>
        Periods.Any(period => period.HasMissingPunch);

    public int ConfirmedWorkedMinutes =>
        Periods.Where(period => period.IsComplete)
               .Sum(period => period.WorkedMinutes ?? 0);
}

// =============================================
// BỘ TÍNH CHẤM CÔNG
// =============================================

public static class PersonalAttendanceCalculator
{
    // Conservative read envelope; exact per-marker matching below remains authoritative.
    public static (DateTimeOffset From, DateTimeOffset To) ReceivingEnvelope(WorkSchedule schedule)
    {
        var shift = ShiftRules.Read(schedule.Configuration!);
        var origin = schedule.WorkDate.ToDateTime(TimeOnly.MinValue).Ticks;
        var offset = TimeSpan.FromHours(7).Ticks;
        var minimum = shift.Periods.Min(p => origin + ShiftRules.Interval(p).Start * TimeSpan.TicksPerMinute -
            (long)Math.Max(shift.CheckInBefore, shift.CheckOutBefore) * TimeSpan.TicksPerMinute - offset);
        var maximum = shift.Periods.Max(p => origin + ShiftRules.Interval(p).End * TimeSpan.TicksPerMinute +
            (long)Math.Max(shift.CheckInAfter, shift.CheckOutAfter) * TimeSpan.TicksPerMinute - offset);
        return (new(Math.Clamp(minimum, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), TimeSpan.Zero),
            new(Math.Clamp(maximum, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), TimeSpan.Zero));
    }
    private static readonly TimeSpan Vietnam =
        TimeSpan.FromHours(7);

    private sealed record WorkInterval(
        DateTime Start,
        DateTime End);

    private sealed record PeriodSlot(
        long ScheduleId,
        int PeriodIndex,
        DateTime Start,
        DateTime End,
        ShiftConfiguration Shift,
        List<WorkInterval> Planned,
        List<WorkInterval> Required,
        List<WorkInterval> Breaks,
        bool CheckInRequired,
        bool CheckOutRequired)
    {
        public int PlannedMinutes =>
            TotalMinutes(Planned);

        public int RequiredMinutes =>
            TotalMinutes(Required);

        public int ApprovedLeaveMinutes =>
            Math.Max(0, PlannedMinutes - RequiredMinutes);

        public bool IsFullyExcused =>
            Required.Count == 0;

        public DateTime? RequiredStart =>
            Required.Count > 0
                ? Required[0].Start
                : null;

        public DateTime? RequiredEnd =>
            Required.Count > 0
                ? Required[^1].End
                : null;
    }

    private sealed record PunchBoundary(
        PeriodSlot Slot,
        bool IsCheckIn,
        DateTime ExpectedTime,
        DateTime WindowStart,
        DateTime WindowEnd);

    public static IReadOnlyList<PersonalShiftResult> Calculate(
        IEnumerable<WorkSchedule> schedules,
        IEnumerable<DateTimeOffset> punches,
        IEnumerable<(DateTime Start, DateTime End)> approvedLeave,
        IEnumerable<AttendancePeriodAdjustment>? adjustments = null,
        IEnumerable<(DateTime Start, DateTime End)>? approvedPaidLeave = null,
        IEnumerable<DateOnly>? holidayCalendar = null,
        IEnumerable<DateOnly>? confirmedEligibleHolidayDays = null)
    {
        var holidayDates = (holidayCalendar ?? []).ToHashSet();
        var eligibleHolidayDates = (confirmedEligibleHolidayDays ?? []).Where(holidayDates.Contains).ToHashSet();
        var holidaySchedules = new HashSet<long>();
        var adjustmentByPeriod = (adjustments ?? [])
            .GroupBy(row => (row.WorkScheduleId, row.PeriodIndex))
            .ToDictionary(group => group.Key, group => group.First());
        var ordered = schedules
            .Where(row => !row.IsDayOff)
            .OrderBy(row => row.WorkDate)
            .ThenBy(row => row.Id)
            .ToArray();
        var fingerprintBySchedule = ordered.ToDictionary(row => row.Id,
            row => AttendanceExplanationFingerprint.Of(row.Configuration!));

        var events = punches
            .Distinct()
            .OrderBy(value => value)
            .ToArray();

        var leave = approvedLeave
            .Where(value => value.End > value.Start)
            .Select(value => new WorkInterval(
                value.Start,
                value.End))
            .ToArray();

        var slots = new List<PeriodSlot>();

        // =========================================
        // 1. TẠO DANH SÁCH TỪNG KHUNG GIỜ
        // =========================================

        foreach (var row in ordered)
        {
            if (eligibleHolidayDates.Contains(row.WorkDate)) holidaySchedules.Add(row.Id);
            var shift = ShiftRules.Read(row.Configuration!);

            if (shift.Periods.Length == 0)
                continue;

            var periods = shift.Periods
                .OrderBy(period =>
                    ShiftRules.Interval(period).Start)
                .ToArray();

            var origin = row.WorkDate
                .ToDateTime(TimeOnly.MinValue);

            for (var index = 0;
                 index < periods.Length;
                 index++)
            {
                var period = periods[index];

                var (start, end) =
                    ShiftRules.Interval(period);

                var expectedStart =
                    origin.AddMinutes(start);

                var expectedEnd =
                    origin.AddMinutes(end);

                var planned = new List<WorkInterval>
                {
                    new(expectedStart, expectedEnd)
                };

                var breaks = new List<WorkInterval>();

                // Loại bỏ khoảng nghỉ không hưởng công.
                // Không tạo thêm đầu mốc chấm công.
                foreach (var pause in period.Breaks)
                {
                    var pauseStart = origin.AddMinutes(
                        ShiftRules.Minute(
                            pause.Start,
                            pause.StartDay));

                    var pauseEnd = origin.AddMinutes(
                        ShiftRules.Minute(
                            pause.End,
                            pause.EndDay));

                    var interval = new WorkInterval(
                        pauseStart,
                        pauseEnd);

                    breaks.Add(interval);

                    if (!pause.Paid)
                    {
                        planned = Subtract(
                            planned,
                            interval);
                    }
                }

                planned = planned
                    .OrderBy(item => item.Start)
                    .ToList();

                // =====================================
                // ÁP DỤNG ĐƠN NGHỈ ĐÃ ĐƯỢC DUYỆT
                // =====================================

                var required = planned.ToList();

                foreach (var approved in leave)
                {
                    required = Subtract(
                        required,
                        approved);
                }

                required = required
                    .OrderBy(item => item.Start)
                    .ToList();

                slots.Add(new PeriodSlot(
                    row.Id,
                    index,
                    expectedStart,
                    expectedEnd,
                    shift,
                    planned,
                    required,
                    breaks,
                    period.CheckIn,
                    period.CheckOut));
            }
        }

        slots = slots
            .OrderBy(slot => slot.Start)
            .ThenBy(slot => slot.End)
            .ToList();

        // =========================================
        // 2. TẠO VÙNG TÌM GIỜ VÀO VÀ GIỜ RA
        // =========================================

        var boundaries = new List<PunchBoundary>();

        foreach (var slot in slots)
        {
            // Nghỉ toàn bộ khung:
            // không yêu cầu chấm công.
            if (slot.IsFullyExcused)
                continue;

            var expectedStart =
                slot.RequiredStart!.Value;

            var expectedEnd =
                slot.RequiredEnd!.Value;

            boundaries.Add(new PunchBoundary(
                slot,
                true,
                expectedStart,
                expectedStart.AddMinutes(
                    -slot.Shift.CheckInBefore),
                expectedStart.AddMinutes(
                    slot.Shift.CheckInAfter)));

            boundaries.Add(new PunchBoundary(
                slot,
                false,
                expectedEnd,
                expectedEnd.AddMinutes(
                    -slot.Shift.CheckOutBefore),
                expectedEnd.AddMinutes(
                    slot.Shift.CheckOutAfter)));
        }

        var assigned = boundaries.ToDictionary(
            boundary => boundary,
            boundary => new List<DateTimeOffset>());

        // Conflicting working intervals cannot both contribute credit. Preserve
        // their original punches and fail closed until the schedule is resolved.
        var conflictingSlots = new HashSet<PeriodSlot>();
        var activeSlots = new List<PeriodSlot>();
        foreach (var slot in slots.OrderBy(slot => slot.Start))
        {
            activeSlots.RemoveAll(previous => previous.End <= slot.Start);
            foreach (var previous in activeSlots)
                if (previous.Planned.Any(left => slot.Planned.Any(right => left.Start < right.End && right.Start < left.End)))
                {
                    conflictingSlots.Add(previous);
                    conflictingSlots.Add(slot);
                }
            activeSlots.Add(slot);
        }
        var ambiguous = new HashSet<PeriodSlot>();

        // =========================================
        // 3. PHÂN LOẠI LƯỢT CHẤM CÔNG
        // =========================================

        foreach (var punch in events)
        {
            var time = Local(punch);

            var candidates = boundaries
                .Where(boundary =>
                    time >= boundary.WindowStart &&
                    time <= boundary.WindowEnd &&

                    // A leave-adjusted boundary can border an unpaid break.
                    // Keep its configured receiving window available in that
                    // adjacent break; other breaks still exclude the punch.
                    !boundary.Slot.Breaks.Any(pause =>
                        time >= pause.Start &&
                        time < pause.End &&
                        !(boundary.IsCheckIn && pause.End == boundary.ExpectedTime ||
                          !boundary.IsCheckIn && pause.Start == boundary.ExpectedTime)))
                .Select(boundary => new
                {
                    Boundary = boundary,
                    Distance = Math.Abs(
                        (time - boundary.ExpectedTime)
                        .TotalSeconds)
                })
                .OrderBy(item => item.Distance)
                .ToArray();

            if (candidates.Length == 0)
                continue;

            // Hai đầu mốc có khoảng cách bằng nhau:
            // không tự động quyết định.
            if (candidates.Length > 1 &&
                candidates[0].Distance ==
                candidates[1].Distance)
            {
                foreach (var candidate in candidates
                    .Where(item =>
                        item.Distance ==
                        candidates[0].Distance))
                {
                    ambiguous.Add(
                        candidate.Boundary.Slot);
                }

                continue;
            }

            // Một lượt chỉ được phân cho một đầu mốc.
            assigned[candidates[0].Boundary].Add(punch);
        }

        // =========================================
        // 4. TÍNH KẾT QUẢ TỪNG KHUNG GIỜ
        // =========================================

        var periodResults =
            new Dictionary<long,
                List<PersonalPeriodResult>>();

        foreach (var slot in slots)
        {
            PersonalPeriodResult periodResult;
            var holidayExcused = holidaySchedules.Contains(slot.ScheduleId);

            // Nghỉ toàn bộ khung giờ.
            if (slot.IsFullyExcused)
            {
                periodResult = new PersonalPeriodResult(
                    slot.PeriodIndex,
                    slot.Start,
                    slot.End,
                    null,
                    null,
                    null,
                    null,
                    slot.PlannedMinutes,
                    0,
                    slot.ApprovedLeaveMinutes,
                    0,
                    null,
                    null,
                    null,
                    null,
                    0,
                    0,
                    true,
                    conflictingSlots.Contains(slot))
                {
                    IsHolidayExcused = holidayExcused,
                    CheckInRequired = slot.CheckInRequired,
                    CheckOutRequired = slot.CheckOutRequired,
                    PreciseWorkedMinutes = 0m
                };
            }
            else
            {
                var expectedStart =
                    slot.RequiredStart!.Value;

                var expectedEnd =
                    slot.RequiredEnd!.Value;

                var inBoundary = boundaries.First(
                    boundary =>
                        boundary.Slot == slot &&
                        boundary.IsCheckIn);

                var outBoundary = boundaries.First(
                    boundary =>
                        boundary.Slot == slot &&
                        !boundary.IsCheckIn);

                DateTimeOffset? checkIn =
                    assigned[inBoundary].Count > 0
                        ? assigned[inBoundary].Min()
                        : null;

                DateTimeOffset? checkOut =
                    assigned[outBoundary].Count > 0
                        ? assigned[outBoundary].Max()
                        : null;

                var originalIn = checkIn;
                var originalOut = checkOut;
                adjustmentByPeriod.TryGetValue((slot.ScheduleId, slot.PeriodIndex), out var adjustment);
                var conflict = adjustment is { Status: WorkRequestStatus.Approved } &&
                    (adjustment.ExpectedStart != slot.Start || adjustment.ExpectedEnd != slot.End ||
                     adjustment.ScheduleFingerprint is { } fingerprint &&
                         fingerprint != fingerprintBySchedule[slot.ScheduleId] ||
                     adjustment.OriginalCheckIn != originalIn || adjustment.OriginalCheckOut != originalOut);
                if (adjustment is { Status: WorkRequestStatus.Approved } && !conflict)
                {
                    checkIn = adjustment.ApprovedCheckIn ?? checkIn;
                    checkOut = adjustment.ApprovedCheckOut ?? checkOut;
                }
                // A confirmed holiday with no attendance is paid absence, not inferred work.
                // Once attendance exists, keep the confirmed optional-marker policy.
                var mayInferOptional = !holidayExcused || checkIn.HasValue || checkOut.HasValue;
                var inFromSchedule = mayInferOptional && !checkIn.HasValue && !slot.CheckInRequired;
                var outFromSchedule = mayInferOptional && !checkOut.HasValue && !slot.CheckOutRequired;
                if(inFromSchedule)checkIn=new DateTimeOffset(expectedStart,Vietnam);
                if(outFromSchedule)checkOut=new DateTimeOffset(expectedEnd,Vietnam);

                var requiresReview =
                    ambiguous.Contains(slot) || conflictingSlots.Contains(slot) || conflict;

                int? worked = null;
                decimal? preciseWorked = null;

                if (holidayExcused && !checkIn.HasValue && !checkOut.HasValue && !requiresReview)
                {
                    worked = 0;
                    preciseWorked = 0m;
                }

                // =============================
                // TÍNH GIỜ LÀM VIỆC
                // =============================

                if (checkIn.HasValue &&
                    checkOut.HasValue)
                {
                    if (checkOut.Value > checkIn.Value &&
                        !requiresReview)
                    {
                        var inLocal =
                            Local(checkIn.Value);

                        var outLocal =
                            Local(checkOut.Value);

                        // Chỉ tính phần thời gian thực tế
                        // giao với thời gian phải làm việc.
                        // Đã loại nghỉ trưa và nghỉ phép.
                        worked = slot.Required.Sum(
                            interval => Overlap(
                                inLocal,
                                outLocal,
                                interval.Start,
                                interval.End));
                        preciseWorked=slot.Required.Sum(interval=>OverlapExact(inLocal,outLocal,interval.Start,interval.End));
                    }
                    else
                    {
                        requiresReview = true;
                    }
                }

                // =============================
                // TÍNH ĐI MUỘN
                // =============================

                int? lateMinutes = checkIn.HasValue
                    ? slot.Required.Sum(interval =>
                        Overlap(
                            expectedStart,
                            Local(checkIn.Value),
                            interval.Start,
                            interval.End))
                    : null;

                // =============================
                // TÍNH VỀ SỚM
                // =============================

                int? earlyMinutes = checkOut.HasValue
                    ? slot.Required.Sum(interval =>
                        Overlap(
                            Local(checkOut.Value),
                            expectedEnd,
                            interval.Start,
                            interval.End))
                    : null;

                // =============================
                // NGHỈ ĐƯỢC DUYỆT ĐẦU KHUNG
                // =============================

                var approvedLate = slot.Planned.Sum(
                    interval => Overlap(
                        slot.Start,
                        expectedStart,
                        interval.Start,
                        interval.End));

                // =============================
                // NGHỈ ĐƯỢC DUYỆT CUỐI KHUNG
                // =============================

                var approvedEarly = slot.Planned.Sum(
                    interval => Overlap(
                        expectedEnd,
                        slot.End,
                        interval.Start,
                        interval.End));

                // =============================
                // ĐẾN SỚM VÀ VỀ MUỘN
                // =============================

                int? earlyArrival = checkIn.HasValue
                    ? Math.Max(
                        0,
                        (int)(expectedStart -
                            Local(checkIn.Value))
                            .TotalMinutes)
                    : null;

                int? lateDeparture = checkOut.HasValue
                    ? Math.Max(
                        0,
                        (int)(Local(checkOut.Value) -
                            expectedEnd)
                            .TotalMinutes)
                    : null;

                var rawLate=checkIn.HasValue?slot.Required.Sum(interval=>OverlapExact(expectedStart,Local(checkIn.Value),interval.Start,interval.End)):0m;
                var rawEarly=checkOut.HasValue?slot.Required.Sum(interval=>OverlapExact(Local(checkOut.Value),expectedEnd,interval.Start,interval.End)):0m;
                var lateViolation=rawLate>slot.Shift.LateMinutes?rawLate:0m;
                var earlyViolation=rawEarly>slot.Shift.EarlyMinutes?rawEarly:0m;
                if (holidayExcused) { lateMinutes=0;earlyMinutes=0;lateViolation=0;earlyViolation=0; }
                if(lateViolation==0 && lateMinutes.HasValue)lateMinutes=0;
                if(earlyViolation==0 && earlyMinutes.HasValue)earlyMinutes=0;
                if (adjustment is { Status: WorkRequestStatus.Approved } && !conflict)
                {
                    if (adjustment.ExcuseLateArrival && lateMinutes.HasValue) {lateMinutes = 0;lateViolation=0;}
                    if (adjustment.ExcuseEarlyDeparture && earlyMinutes.HasValue) {earlyMinutes = 0;earlyViolation=0;}
                }

                periodResult = new PersonalPeriodResult(
                    slot.PeriodIndex,
                    slot.Start,
                    slot.End,
                    expectedStart,
                    expectedEnd,
                    checkIn,
                    checkOut,
                    slot.PlannedMinutes,
                    slot.RequiredMinutes,
                    slot.ApprovedLeaveMinutes,
                    worked,
                    lateMinutes,
                    earlyMinutes,
                    earlyArrival,
                    lateDeparture,
                    approvedLate,
                    approvedEarly,
                    false,
                    requiresReview)
                {
                    IsHolidayExcused=holidayExcused,
                    CheckInRequired=slot.CheckInRequired,CheckOutRequired=slot.CheckOutRequired,
                    CheckInFromSchedule=inFromSchedule,CheckOutFromSchedule=outFromSchedule,
                    RawLateMinutes=rawLate,RawEarlyMinutes=rawEarly,
                    LateViolationMinutes=lateViolation,EarlyViolationMinutes=earlyViolation,
                    PreciseWorkedMinutes=preciseWorked,
                    OriginalCheckIn = originalIn,
                    OriginalCheckOut = originalOut,
                    ExplanationRequestId = adjustment?.WorkRequestId,
                    ExplanationStatus = adjustment?.Status,
                    ExplanationConflict = conflict,
                    ExplanationReason = adjustment?.Reason
                };
            }

            if (!periodResults.TryGetValue(
                slot.ScheduleId,
                out var list))
            {
                list = new List<PersonalPeriodResult>();

                periodResults[slot.ScheduleId] = list;
            }

            list.Add(periodResult);
        }

        // =========================================
        // 5. TỔNG HỢP KẾT QUẢ TOÀN CA
        // =========================================

        var result = new List<PersonalShiftResult>();

        foreach (var row in ordered)
        {
            if (!periodResults.TryGetValue(
                row.Id,
                out var items))
            {
                continue;
            }

            var shift = ShiftRules.Read(
                row.Configuration!);

            var periods = items
                .OrderBy(period => period.PeriodIndex)
                .ToArray();

            var first = periods[0];
            var last = periods[^1];

            // Chỉ lấy các khung còn phải làm việc.
            var requiredPeriods = periods
                .Where(period => !period.IsFullyExcused)
                .ToArray();

            var isFullyExcused =
                requiredPeriods.Length == 0;
            var color = System.Text.RegularExpressions.Regex.IsMatch(shift.Color ?? "", "^#[0-9a-fA-F]{6}$")
                ? shift.Color! : "#2563eb";

            var requiredMinutes = periods.Sum(
                period => period.RequiredMinutes);

            var approvedLeaveMinutes = periods.Sum(
                period => period.ApprovedLeaveMinutes);

            // =====================================
            // NGHỈ ĐƯỢC DUYỆT TOÀN BỘ CA
            // =====================================

            if (isFullyExcused)
            {
                result.Add(new PersonalShiftResult(
                    row.Id,
                    row.WorkDate,
                    shift.Name,
                    first.ExpectedStart.ToString("HH:mm"),
                    last.ExpectedEnd.ToString("HH:mm"),
                    shift.WorkCredit,
                    null,
                    null,
                    0,
                    0m,
                    null,
                    null,
                    null,
                    null,
                    0,
                    0)
                {
                    Color = color,
                    PreciseWorkedMinutes=0m,UnroundedActualCredit=0m,
                    RequiredStart = null,
                    RequiredEnd = null,
                    RequiredMinutes = 0,
                    ApprovedLeaveMinutes =
                        approvedLeaveMinutes,
                    IsFullyExcused = true,
                    Periods = periods
                });

                continue;
            }

            // =====================================
            // XÁC ĐỊNH CÁC MỐC CẦN LÀM VIỆC
            // =====================================

            var firstRequired = requiredPeriods[0];
            var lastRequired = requiredPeriods[^1];

            var isComplete = periods.All(
                period => period.IsComplete);

            // Thiếu chấm công ở bất kỳ khung bắt buộc
            // nào thì chưa xác định công toàn ca.
            int? worked = isComplete
                ? periods.Sum(
                    period => period.WorkedMinutes ?? 0)
                : null;

            decimal? credit = null;
            decimal? preciseWorkedShift=isComplete?periods.Sum(period=>period.PreciseWorkedMinutes??0m):null;
            decimal? unroundedCredit=preciseWorkedShift.HasValue && periods.Sum(p => p.PlannedMinutes)>0 && shift.WorkCredit.HasValue
                ?Math.Min(periods.Sum(p => p.PlannedMinutes),preciseWorkedShift.Value)*shift.WorkCredit.Value/periods.Sum(p => p.PlannedMinutes):null;

            // Giữ nguyên công thức tính công cũ.
            credit = unroundedCredit;

            var scheduleSlots = slots
                .Where(slot => slot.ScheduleId == row.Id)
                .ToArray();

            // Giữ ý nghĩa cũ:
            // thời gian nghỉ được duyệt ở đầu và cuối ca.
            var approvedLate = scheduleSlots.Sum(slot =>
                slot.Planned.Sum(interval =>
                    Overlap(
                        first.ExpectedStart,
                        firstRequired.RequiredStart!.Value,
                        interval.Start,
                        interval.End)));

            var approvedEarly = scheduleSlots.Sum(slot =>
                slot.Planned.Sum(interval =>
                    Overlap(
                        lastRequired.RequiredEnd!.Value,
                        last.ExpectedEnd,
                        interval.Start,
                        interval.End)));

            result.Add(new PersonalShiftResult(
                row.Id,
                row.WorkDate,
                shift.Name,
                first.ExpectedStart.ToString("HH:mm"),
                last.ExpectedEnd.ToString("HH:mm"),
                shift.WorkCredit,
                firstRequired.CheckIn,
                lastRequired.CheckOut,
                worked,
                credit,
                SumNullable(requiredPeriods.Select(
                    period => period.LateMinutes)),
                SumNullable(requiredPeriods.Select(
                    period => period.EarlyMinutes)),
                firstRequired.EarlyArrivalMinutes,
                lastRequired.LateDepartureMinutes,
                approvedLate,
                approvedEarly)
            {
                Color = color,
                PreciseWorkedMinutes=preciseWorkedShift,UnroundedActualCredit=unroundedCredit,
                RequiredStart =
                    firstRequired.RequiredStart,

                RequiredEnd =
                    lastRequired.RequiredEnd,

                RequiredMinutes =
                    requiredMinutes,

                ApprovedLeaveMinutes =
                    approvedLeaveMinutes,

                IsFullyExcused = false,

                Periods = periods
            });
        }

        // Planned excludes unpaid breaks; Required excludes approved leave.
        // Subtraction produces the union, preventing overlapping paid requests.
        var paidIntervals = (approvedPaidLeave ?? [])
            .Where(value => value.End > value.Start)
            .SelectMany(value => leave.Select(approved => new WorkInterval(
                value.Start > approved.Start ? value.Start : approved.Start,
                value.End < approved.End ? value.End : approved.End)))
            .Where(interval => interval.End > interval.Start).ToArray();
        var plannedBySchedule = slots.GroupBy(slot => slot.ScheduleId)
            .ToDictionary(group => group.Key, group => group.SelectMany(slot => slot.Planned).ToList());
        return result.Select(shiftResult =>
        {
            var planned = plannedBySchedule[shiftResult.ScheduleId];
            var remaining = planned.ToList();
            foreach (var interval in paidIntervals)
                remaining = Subtract(remaining, interval);
            var plannedMinutes = planned.Sum(interval => (decimal)(interval.End - interval.Start).Ticks / TimeSpan.TicksPerMinute);
            var paidMinutes = plannedMinutes - remaining.Sum(interval => (decimal)(interval.End - interval.Start).Ticks / TimeSpan.TicksPerMinute);
            var holidayExcused = holidaySchedules.Contains(shiftResult.ScheduleId);
            var scheduleSlots = slots.Where(slot => slot.ScheduleId == shiftResult.ScheduleId).ToArray();
            decimal? holidayWorked = shiftResult.PreciseWorkedMinutes.HasValue ? 0m : null;
            decimal? nightWorked = shiftResult.PreciseWorkedMinutes.HasValue ? 0m : null;
            if (holidayWorked.HasValue)
            {
                foreach (var period in shiftResult.Periods.Where(period => period.CheckIn.HasValue && period.CheckOut.HasValue))
                {
                    var slot = scheduleSlots.Single(slot => slot.PeriodIndex == period.PeriodIndex);
                    foreach (var interval in slot.Required)
                    {
                        var from = Local(period.CheckIn!.Value) > interval.Start ? Local(period.CheckIn.Value) : interval.Start;
                        var to = Local(period.CheckOut!.Value) < interval.End ? Local(period.CheckOut.Value) : interval.End;
                        if (to <= from) continue;
                        var days = new Dictionary<DateOnly, OvertimeDayType>();
                        for (var day = DateOnly.FromDateTime(from); day <= DateOnly.FromDateTime(to); day = day.AddDays(1))
                            days[day] = holidayDates.Contains(day) ? OvertimeDayType.Holiday : OvertimeDayType.Regular;
                        // Reuse the existing calendar/night splitter, without wage rates or payroll calculation.
                        var segments = OvertimeRules.Split(from, to, null, days, [], [], []).Segments;
                        holidayWorked += segments.Where(segment => segment.Band is OvertimeBand.HolidayDay or OvertimeBand.HolidayNight)
                            .Sum(segment => segment.Minutes);
                        nightWorked += segments.Where(segment => segment.Band is OvertimeBand.RegularNight or
                            OvertimeBand.RegularNightAfterDay or OvertimeBand.HolidayNight or OvertimeBand.RestNight)
                            .Sum(segment => segment.Minutes);
                    }
                }
            }
            return shiftResult with
            {
                IsHolidayExcused = holidayExcused,
                HolidayCredit = shiftResult.RequiresReview ? null : holidayExcused ? shiftResult.PlannedCredit : 0m,
                HolidayWorkedMinutes = holidayWorked,
                NightWorkedMinutes = nightWorked,
                PaidLeaveMinutes = holidayExcused ? 0m : paidMinutes,
                PaidLeaveCredit = shiftResult.RequiresReview ? null : holidayExcused ? 0m : shiftResult.PlannedCredit.HasValue && plannedMinutes > 0
                    ? shiftResult.PlannedCredit.Value * paidMinutes / plannedMinutes : null
            };
        }).ToArray();
    }

    // =============================================
    // LOẠI BỎ MỘT KHOẢNG THỜI GIAN
    // =============================================

    private static List<WorkInterval> Subtract(
        IEnumerable<WorkInterval> source,
        WorkInterval removed)
    {
        var result = new List<WorkInterval>();

        foreach (var interval in source)
        {
            if (removed.End <= interval.Start ||
                removed.Start >= interval.End)
            {
                result.Add(interval);
                continue;
            }

            if (removed.Start > interval.Start)
            {
                result.Add(new WorkInterval(
                    interval.Start,
                    removed.Start));
            }

            if (removed.End < interval.End)
            {
                result.Add(new WorkInterval(
                    removed.End,
                    interval.End));
            }
        }

        return result;
    }

    // =============================================
    // TỔNG SỐ PHÚT CỦA CÁC KHOẢNG
    // =============================================

    private static int TotalMinutes(
        IEnumerable<WorkInterval> intervals)
    {
        return intervals.Sum(interval =>
            (int)(interval.End -
                  interval.Start).TotalMinutes);
    }

    // =============================================
    // TỔNG CÁC GIÁ TRỊ CÓ THỂ NULL
    // =============================================

    private static int? SumNullable(
        IEnumerable<int?> values)
    {
        var items = values.ToArray();

        return items.All(value => value.HasValue)
            ? items.Sum(value =>
                value.GetValueOrDefault())
            : null;
    }

    // =============================================
    // CHUYỂN GIỜ VIỆT NAM
    // =============================================

    private static DateTime Local(
        DateTimeOffset value)
    {
        return value.ToOffset(Vietnam).DateTime;
    }

    // =============================================
    // TÍNH THỜI GIAN GIAO NHAU
    // =============================================

    private static int Overlap(
        DateTime a,
        DateTime b,
        DateTime start,
        DateTime end)
    {
        var from = a > start ? a : start;
        var to = b < end ? b : end;

        return to > from
            ? (int)(to - from).TotalMinutes
            : 0;
    }
    private static decimal OverlapExact(DateTime a,DateTime b,DateTime start,DateTime end)
    {
        var from=a>start?a:start;var to=b<end?b:end;
        return to>from?(to.Ticks-from.Ticks)/(decimal)TimeSpan.TicksPerMinute:0m;
    }
}
