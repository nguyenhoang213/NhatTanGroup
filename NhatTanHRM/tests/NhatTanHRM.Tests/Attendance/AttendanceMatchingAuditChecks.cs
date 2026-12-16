using System.Text.Json;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
namespace NhatTanHRM.Tests.Attendance;
internal static class AttendanceMatchingAuditChecks
{
    public static void Run(Action<bool, string> check)
    {
        var date = new DateOnly(2026, 12, 1);
        DateTimeOffset Punch(int hour, int minute = 0, int second = 0) => new(2026,12,1,hour,minute,second,TimeSpan.FromHours(7));
        DateTime Time(int hour, int minute = 0) => new(2026,12,1,hour,minute,0);
        var config = new ShiftConfiguration("Audit", null, "#dc2626", 1m, 5, 5, 15, 30, 30, 15,
            [new ShiftPeriod("08:00", "17:00", 0, 0, true, true, [new ShiftBreak("12:00", "13:00", 0, 0, false)])]);
        PersonalShiftResult Calculate(ShiftConfiguration shift, DateTimeOffset[] punches,
            (DateTime Start, DateTime End)[]? leave = null, (DateTime Start, DateTime End)[]? paid = null) =>
            PersonalAttendanceCalculator.Calculate([new WorkSchedule { Id=9001, WorkDate=date, WorkMinutes=480,
                Configuration=JsonSerializer.Serialize(shift,ShiftRules.Json) }], punches, leave ?? [], approvedPaidLeave:paid).Single();
        check(Calculate(config,[Punch(7,45),Punch(17,15)]).ActualCredit==1m,"Matching: inclusive outer boundaries");
        check(Calculate(config,[Punch(7,44,59),Punch(17)]).HasMissingPunch,"Matching: one second before input window rejected");
        check(Calculate(config,[Punch(8),Punch(17,15,1)]).HasMissingPunch,"Matching: one second after output window rejected");
        var zero=config with { CheckInBefore=0,CheckInAfter=0,CheckOutBefore=0,CheckOutAfter=0 };
        check(Calculate(zero,[Punch(8),Punch(17)]).ActualCredit==1m,"Matching: zero windows accept exact marks");
        check(Calculate(zero,[Punch(8,0,1),Punch(17)]).HasMissingPunch,"Matching: zero window does not fall back");
        var grace=Calculate(config,[Punch(8,5),Punch(17)]);
        check(!grace.HasLateViolation && grace.ActualCredit==475m/480m,"Grace: exempts violation without adding credit");
        check(Calculate(config,[Punch(8,5,1),Punch(17)]).HasLateViolation,"Grace: one second beyond tolerance");
        check(Calculate(config with { LateMinutes=0 },[Punch(8,0,1),Punch(17)]).HasLateViolation,"Grace: zero retains second precision");
        var optional=config with { Periods=[config.Periods[0] with { CheckIn=false,CheckOut=false }] };
        var inferred=Calculate(optional,[]);
        check(inferred.ActualCredit==1m && inferred.Periods[0].CheckInFromSchedule && inferred.Periods[0].OriginalCheckIn==null,"Optional marks: scheduled fallback preserves raw origin");
        check(Calculate(config,[Punch(7,44),Punch(17)]).HasMissingPunch,"Matching: one minute before window rejected");
        check(Calculate(config,[Punch(8),Punch(17,16)]).HasMissingPunch,"Matching: one minute after window rejected");
        check(Calculate(config,[Punch(8,30),Punch(16,30)]).ActualCredit==420m/480m,"Matching: inclusive inner boundaries");
        check(Calculate(config,[Punch(8,30,1),Punch(17)]).HasMissingPunch,"Matching: after inner input boundary rejected");
        check(Calculate(config,[Punch(8),Punch(16,29,59)]).HasMissingPunch,"Matching: before inner output boundary rejected");
        check(!Calculate(config,[Punch(8),Punch(16,55)]).HasEarlyViolation,"Grace: early departure exactly at threshold");
        check(Calculate(config,[Punch(8),Punch(16,54,59)]).HasEarlyViolation,"Grace: early departure one second beyond threshold");
        check(Calculate(config with { EarlyMinutes=0 },[Punch(8),Punch(16,59,59)]).HasEarlyViolation,"Grace: early zero retains seconds");
        var partialOptional=config with { Periods=[config.Periods[0] with { CheckIn=false }] };
        check(Calculate(partialOptional,[]).HasMissingPunch,"Optional input cannot excuse required output");
        var rawOutside=new[] { Punch(7),Punch(17) };
        var optionalOutside=Calculate(partialOptional,rawOutside);
        check(optionalOutside.Periods[0].CheckInFromSchedule && optionalOutside.Periods[0].OriginalCheckIn==null && rawOutside[0]==Punch(7),"Outside optional input stays raw and never substitutes for schedule");
        var wide=config with { CheckInAfter=300,Periods=[new ShiftPeriod("08:00","16:00",0,0,true,true,[])] };
        check(Calculate(wide,[Punch(12,30),Punch(16)]).PreciseWorkedMinutes==210m,"Configured window is not clipped by half-period cutoff");
        var split=config with { Periods=[new ShiftPeriod("07:00","11:00",0,0,true,true,[]),new ShiftPeriod("13:00","17:00",0,0,true,true,[])] };
        var splitPaid=Calculate(split,[Punch(7),Punch(11)],[(Time(13),Time(17))],[(Time(13),Time(17))]);
        check(splitPaid.PaidLeaveCredit==.5m && splitPaid.ActualCredit==.5m && splitPaid.TotalPaidCredit==1m,"Split shift: separate worked and paid leave periods");
        var splitMissing=Calculate(split,[Punch(7),Punch(17)]);
        check(splitMissing.ActualCredit==null && splitMissing.HasMissingPunch,"Split shift: missing internal marks cannot use first/last all day");
        WorkSchedule Row(long id,ShiftConfiguration shift,DateOnly workDate,int minutes) => new()
        { Id=id,WorkDate=workDate,WorkMinutes=minutes,Configuration=JsonSerializer.Serialize(shift,ShiftRules.Json) };
        var morning=config with { CheckOutAfter=60, Periods=[new ShiftPeriod("08:00","12:00",0,0,true,true,[])] };
        var afternoon=config with { CheckInBefore=60, Periods=[new ShiftPeriod("13:00","17:00",0,0,true,true,[])] };
        var ambiguous=PersonalAttendanceCalculator.Calculate([Row(1,morning,date,240),Row(2,afternoon,date,240)],
            [Punch(8),Punch(12,30),Punch(17)],[]);
        check(ambiguous.All(row=>row.RequiresReview) && ambiguous.SelectMany(row=>row.Periods).All(period=>period.OriginalCheckIn!=Punch(12,30) && period.OriginalCheckOut!=Punch(12,30)),"Overlap: equal-distance punch requires review and is not reused");
        var nearest=PersonalAttendanceCalculator.Calculate([Row(1,morning,date,240),Row(2,afternoon,date,240)],
            [Punch(8),Punch(12,10),Punch(13),Punch(17)],[]);
        check(nearest.All(row=>!row.RequiresReview && !row.HasMissingPunch) && nearest[0].CheckOut==Punch(12,10) && nearest[1].CheckIn==Punch(13),"Overlap: closest boundary owns punch exactly once");
        var conflictShift=config with { Periods=[new ShiftPeriod("10:00","14:00",0,0,true,true,[])] };
        var conflictRows=PersonalAttendanceCalculator.Calculate([Row(1,morning,date,240),Row(2,conflictShift,date,240)],
            [Punch(8),Punch(10),Punch(12),Punch(14)],[]);
        check(conflictRows.All(row=>row.RequiresReview && row.ActualCredit==null && row.TotalPaidCredit==null),"Conflict: overlapping working shifts cannot double-count credit");
        foreach(var lastDay in new[]{new DateOnly(2026,2,28),new DateOnly(2028,2,29),new DateOnly(2026,11,30),new DateOnly(2026,12,31)})
        {
            var overnight=config with { Periods=[new ShiftPeriod("22:00","06:00",0,1,true,true,[])] };
            var nightStart=new DateTimeOffset(lastDay.ToDateTime(new TimeOnly(22,0)),TimeSpan.FromHours(7));
            var shiftResult=PersonalAttendanceCalculator.Calculate([Row(3,overnight,lastDay,480)], [nightStart,nightStart.AddHours(8)],[]).Single();
            check(shiftResult.ActualCredit==1m && shiftResult.WorkDate==lastDay && DateOnly.FromDateTime(shiftResult.CheckOut!.Value.DateTime)==lastDay.AddDays(1),$"Month boundary: {lastDay:yyyy-MM-dd} overnight belongs to start date");
        }
        var full=Calculate(config,[],[(Time(8),Time(17))],[(Time(8),Time(17))]);
        var leaveWindows = config with { CheckInBefore=120, CheckOutAfter=120 };
        var afternoonAfterLeave = Calculate(leaveWindows, [Punch(12,31,37),Punch(17,3)],
            [(Time(8),Time(12))]);
        check(afternoonAfterLeave.RequiredStart==Time(13) &&
            afternoonAfterLeave.CheckIn==Punch(12,31,37) && !afternoonAfterLeave.HasMissingPunch &&
            afternoonAfterLeave.WorkedMinutes==240 && afternoonAfterLeave.ActualCredit==.5m,
            "Morning leave: arrival in the adjacent lunch break matches the adjusted 13:00 boundary without crediting lunch");
        var morningBeforeLeave = Calculate(leaveWindows, [Punch(8),Punch(12,30)],
            [(Time(13),Time(17))]);
        check(morningBeforeLeave.RequiredEnd==Time(12) &&
            morningBeforeLeave.CheckOut==Punch(12,30) && morningBeforeLeave.WorkedMinutes==240,
            "Afternoon leave: departure in the adjacent lunch break matches the adjusted noon boundary without crediting lunch");
        check(Calculate(leaveWindows,[Punch(12,31,37),Punch(17)]).HasMissingPunch,
            "Lunch punches remain excluded when approved leave has not moved the boundary");
        check(Calculate(config,[Punch(12,31,37),Punch(17)],[(Time(8),Time(12))]).HasMissingPunch,
            "Leave-adjusted arrival still respects the configured receiving window");
        check(full.PaidLeaveMinutes==480m && full.PaidLeaveCredit==1m && full.ActualCredit==0m,"Paid leave: full shift excludes unpaid break");
        var partial=Calculate(config,[Punch(8),Punch(17)],[(Time(10),Time(14))],[(Time(10),Time(14)),(Time(11),Time(14))]);
        check(partial.PaidLeaveMinutes==180m && partial.PaidLeaveCredit==180m/480m && partial.TotalPaidCredit==1m,"Paid leave: union, break exclusion and no overlap with work");
        var unapproved=Calculate(config,[Punch(8),Punch(17)],paid:[(Time(8),Time(17))]);
        check(unapproved.PaidLeaveCredit==0m,"Paid ranges cannot credit leave absent from approved requests");
        var fractional=Calculate(config with { WorkCredit=.75m },[Punch(8,0,1),Punch(17)]);
        check(fractional.ActualCredit==((480m-1m/60m)*.75m/480m),"Credit: configured standard and full second precision");
        PersonalShiftResult Holiday(ShiftConfiguration shift, DateTimeOffset[] punches, DateOnly[] calendar,
            DateOnly[] confirmed, (DateTime Start,DateTime End)[]? paid=null) =>
            PersonalAttendanceCalculator.Calculate([Row(5,shift,date,480)],punches,paid??[],
                approvedPaidLeave:paid,holidayCalendar:calendar,confirmedEligibleHolidayDays:confirmed).Single();
        var holidayOff=Holiday(config,[],[date],[date]);
        check(holidayOff.HolidayCredit==1m && holidayOff.ActualCredit==0m && holidayOff.TotalPaidCredit==1m && !holidayOff.HasMissingPunch,"Holiday: confirmed scheduled entitlement permits no punches without inventing work");
        check(Holiday(config,[Punch(8)],[date],[date]).ActualCredit==null,"Holiday: single actual punch remains unresolved");
        var holidayOptional=Holiday(partialOptional,[Punch(17)],[date],[date]);
        check(holidayOptional.ActualCredit==1m && holidayOptional.Periods[0].CheckInFromSchedule,"Holiday: optional missing marker uses scheduled time when attendance exists");
        check(Holiday(optional,[],[date],[date]).ActualCredit==0m,"Holiday: no attendance does not invent actual work for optional markers");
        var holidayWork=Holiday(config,[Punch(8),Punch(17)],[date],[date]);
        check(holidayWork.HolidayCredit==1m && holidayWork.ActualCredit==1m && holidayWork.HolidayWorkedMinutes==480m && holidayWork.TotalPaidCredit==1m,"Holiday: preserve work separately without doubling paid credit");
        var holidayLeave=Holiday(config,[],[date],[date],[(Time(8),Time(17))]);
        check(holidayLeave.HolidayCredit==1m && holidayLeave.PaidLeaveCredit==0m && holidayLeave.TotalPaidCredit==1m,"Holiday: paid leave cannot duplicate holiday entitlement");
        check(Holiday(config,[],[date],[]).HolidayCredit==0m && Holiday(config,[],[],[date]).HolidayCredit==0m,"Holiday: no automatic eligibility and confirmations must match calendar");
        var crossNight=config with { Periods=[new ShiftPeriod("22:00","06:00",0,1,true,true,[])] };
        var crossPunches=new[]{Punch(22),Punch(6).AddDays(1)};
        var enterHoliday=Holiday(crossNight,crossPunches,[date.AddDays(1)],[date.AddDays(1)]);
        check(enterHoliday.NightWorkedMinutes==480m && enterHoliday.HolidayCredit==0m && enterHoliday.HolidayWorkedMinutes==360m && enterHoliday.TotalPaidCredit==1m,"Holiday night: normal start retains normal entitlement, calendar holiday hours separate");
        var leaveHoliday=Holiday(crossNight,crossPunches,[date],[date]);
        check(leaveHoliday.HolidayCredit==1m && leaveHoliday.HolidayWorkedMinutes==120m && leaveHoliday.TotalPaidCredit==1m,"Holiday night: whole entitlement follows start day, actual hours follow calendar");
        var unpaid=Calculate(config,[],[(Time(8),Time(17))]);
        check(unpaid.PaidLeaveCredit==0m && unpaid.TotalPaidCredit==0m,"Unpaid leave: no paid credit");
        var night=config with { Periods=[new ShiftPeriod("22:00","06:00",0,1,true,true,[])] };
        var nightLeave=Calculate(night,[],[(Time(22),Time(6).AddDays(1))],[(Time(22),Time(6).AddDays(1))]);
        check(nightLeave.PaidLeaveCredit==1m && nightLeave.WorkDate==date,"Paid leave: overnight anchored to shift start date");
    }
}
