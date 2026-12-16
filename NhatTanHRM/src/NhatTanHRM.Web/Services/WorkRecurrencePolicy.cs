using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record WorkRepeatSlot(int Index,DateTime ScheduledAtUtc);
public sealed record WorkRepeatDecision(WorkRepeatSlot Selected,WorkRepeatSlot? Next,bool Create,int FromIndex);

public static class WorkRecurrencePolicy
{
    public static TimeZoneInfo Zone(string id)
    {
        try{return TimeZoneInfo.FindSystemTimeZoneById(id);}catch(Exception e) when(e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException){throw new RequestRuleException("Múi giờ không hợp lệ.");}
    }
    public static DateTime? Utc(DateTime local,TimeZoneInfo zone)
    {
        local=DateTime.SpecifyKind(local,DateTimeKind.Unspecified);
        if(zone.IsInvalidTime(local))return null;
        // Fall-back overlap runs once at the earlier instant, never twice for one wall-clock slot.
        return zone.IsAmbiguousTime(local)?new DateTimeOffset(local,zone.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime:TimeZoneInfo.ConvertTimeToUtc(local,zone);
    }
    public static void Validate(WorkRecurringSchedule schedule)
    {
        if(!Enum.IsDefined(schedule.CreationMode) || schedule.MaxOccurrences is <1 or >10000 || schedule.MonthDay is <1 or >31)throw new RequestRuleException("Phương thức, số lần lặp hoặc ngày trong tháng không hợp lệ.");
        if(!Enum.IsDefined(schedule.Frequency)||!Enum.IsDefined(schedule.CatchUp)||!Enum.IsDefined(schedule.MissingDay)||schedule.Interval is <1 or >366 || schedule.Weekdays is <0 or >127 || schedule.Frequency==WorkRepeatFrequency.Weekly && schedule.Weekdays==0 ||
           schedule.GraceMinutes is <1 or >1440 || schedule.StartsAtLocal.Year is <2000 or >2099 || schedule.EndsAtLocal<schedule.StartsAtLocal || schedule.EndsAtLocal?.Year>2199 || schedule.DeadlineOffsetMinutes is <0 or >525600)
            throw new RequestRuleException("Lịch không hợp lệ: chọn chu kỳ, ngày trong tuần, khoảng bắt đầu/kết thúc và cách xử lý mốc bị lỡ.");
        if(Utc(schedule.StartsAtLocal,Zone(schedule.TimeZoneId))==null)throw new RequestRuleException("Giờ bắt đầu không tồn tại trong múi giờ đã chọn. Hãy chọn giờ khác.");
        if(schedule.EndsAtLocal.HasValue && Utc(schedule.EndsAtLocal.Value,Zone(schedule.TimeZoneId))==null)throw new RequestRuleException("Giờ kết thúc không tồn tại trong múi giờ đã chọn. Hãy chọn giờ khác.");
    }
    private static DateTime? Local(WorkRecurringSchedule s,int index)
    {
        if(index<0)return null;
        var anchor=s.StartsAtLocal;var time=anchor.TimeOfDay;
        try{
            switch(s.Frequency){
                case WorkRepeatFrequency.Daily:case WorkRepeatFrequency.IntervalDays:return anchor.AddDays(checked((long)index*s.Interval));
                case WorkRepeatFrequency.Weekly:
                    var days=Enumerable.Range(0,7).Where(d=>(s.Weekdays&(1<<d))!=0).ToArray();if(days.Length==0)return null;
                    var weekday=((int)anchor.DayOfWeek+6)%7;var offset=days.Count(d=>d<weekday);var position=checked(index+offset);
                    return anchor.Date.AddDays(-weekday).AddDays(checked((long)(position/days.Length)*s.Interval*7+days[position%days.Length])).Add(time);
                case WorkRepeatFrequency.Monthly:case WorkRepeatFrequency.Quarterly:case WorkRepeatFrequency.Yearly:
                    var first=new DateTime(anchor.Year,anchor.Month,1);first=s.Frequency==WorkRepeatFrequency.Yearly?first.AddYears(checked(index*s.Interval)):first.AddMonths(checked(index*s.Interval*(s.Frequency==WorkRepeatFrequency.Quarterly?3:1)));
                    var last=DateTime.DaysInMonth(first.Year,first.Month);
                    var day=s.Frequency==WorkRepeatFrequency.Yearly?anchor.Day:s.UseMonthEnd?last:s.MonthDay??anchor.Day;
                    if(day>last && s.MissingDay==WorkRepeatMissingDay.Skip)return null;
                    return first.AddDays(Math.Min(day,last)-1).Add(time);
                default:return null;
            }
        }catch(Exception e) when(e is ArgumentOutOfRangeException or OverflowException){return null;}
    }
    public static WorkRepeatSlot? At(WorkRecurringSchedule s,int index)
    {
        var local=Local(s,index);if(local==null || local<s.StartsAtLocal || local.Value.Year>2199 || local>s.EndsAtLocal)return null;
        var utc=Utc(local.Value,Zone(s.TimeZoneId));return utc.HasValue?new(index,utc.Value):null;
    }
    public static WorkRepeatSlot? Next(WorkRecurringSchedule s,int fromIndex)
    {
        if(s.MaxOccurrences.HasValue && Ordinal(s,fromIndex)>=s.MaxOccurrences.Value)return null;
        // Invalid month days/leap years/DST gaps have bounded runs; never scan an unbounded backlog.
        for(var attempt=0;attempt<400 && fromIndex>=0 && fromIndex<int.MaxValue;attempt++,fromIndex++){
            if(At(s,fromIndex) is {} slot)return slot;
            var approximate=Local(s,fromIndex);
            if(approximate.HasValue && (approximate>s.EndsAtLocal || approximate.Value.Year>2199))return null;
        }
        return null;
    }
    private static int Estimate(WorkRecurringSchedule s,DateTime utc)
    {
        var local=TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc,DateTimeKind.Utc),Zone(s.TimeZoneId));var anchor=s.StartsAtLocal;
        var n=s.Frequency switch{
            WorkRepeatFrequency.Monthly=>((local.Year-anchor.Year)*12+local.Month-anchor.Month)/s.Interval,
            WorkRepeatFrequency.Quarterly=>((local.Year-anchor.Year)*12+local.Month-anchor.Month)/(3*s.Interval),
            WorkRepeatFrequency.Yearly=>(local.Year-anchor.Year)/s.Interval,
            WorkRepeatFrequency.Weekly=>WeeklyIndex(s,local),
            _=>(int)((local.Date-anchor.Date).TotalDays/s.Interval)};
        return Math.Max(0,n);
    }
    private static int Ordinal(WorkRecurringSchedule s,int index)
    {
        if(index<=0)return 0;
        if(s.Frequency is WorkRepeatFrequency.Daily or WorkRepeatFrequency.IntervalDays)return index;
        if(s.Frequency==WorkRepeatFrequency.Weekly){var prefix=0;while(prefix<7 && Local(s,prefix)<s.StartsAtLocal)prefix++;return Math.Max(0,index-prefix);}
        var count=0;for(var i=0;i<index && i<3000;i++)if(Local(s,i) is DateTime date && date>=s.StartsAtLocal)count++;
        return count;
    }
    private static int WeeklyIndex(WorkRecurringSchedule s,DateTime local)
    {
        var days=Enumerable.Range(0,7).Where(d=>(s.Weekdays&(1<<d))!=0).ToArray();var weekday=((int)s.StartsAtLocal.DayOfWeek+6)%7;
        var weeks=(int)((local.Date-s.StartsAtLocal.Date.AddDays(-weekday)).TotalDays/7);
        return Math.Max(0,weeks/s.Interval*days.Length+days.Length-1-days.Count(d=>d<weekday));
    }
    public static WorkRepeatSlot? Latest(WorkRecurringSchedule s,DateTime now,int minimum)
    {
        // End limits are wall-clock bounds, so estimate at the earlier of end and now.
        var zone=Zone(s.TimeZoneId);var bound=s.EndsAtLocal.HasValue?Utc(s.EndsAtLocal.Value,zone):null;
        var estimate=Estimate(s,bound.HasValue && bound.Value<now?bound.Value:now);
        if(s.MaxOccurrences.HasValue && Ordinal(s,estimate)>=s.MaxOccurrences.Value){
            var lo=0;var hi=estimate;
            while(lo<hi){var mid=lo+(hi-lo+1)/2;if(Ordinal(s,mid)<s.MaxOccurrences.Value)lo=mid;else hi=mid-1;}
            estimate=lo;
        }
        for(int i=estimate,attempt=0;i>=minimum && attempt<400;i--,attempt++)if(At(s,i) is {} slot && slot.ScheduledAtUtc<=now)return slot;
        return null;
    }
    public static WorkRepeatDecision? Due(WorkRecurringSchedule s,DateTime now)
    {
        if(s.IsPaused || s.IsArchived || s.NextRunAtUtc==null || s.NextRunAtUtc>now)return null;
        var first=At(s,s.NextIndex)??throw new RequestRuleException("Con trỏ lịch không còn hợp lệ. Cần rà soát lịch trước khi tiếp tục.");
        if(first.ScheduledAtUtc!=s.NextRunAtUtc)throw new RequestRuleException("Con trỏ thời điểm lịch không khớp.");
        var selected=s.CatchUp==WorkRepeatCatchUp.All?first:Latest(s,now,s.NextIndex)??first;
        var create=s.CatchUp!=WorkRepeatCatchUp.Skip || now-selected.ScheduledAtUtc<=TimeSpan.FromMinutes(s.GraceMinutes);
        return new(selected,Next(s,selected.Index+1),create,s.NextIndex);
    }
    public static bool WorkerEnabled(IHostEnvironment environment,IConfiguration configuration)=>environment.IsProduction() &&
        configuration.GetValue<bool>("WorkRecurring:Enabled");
    public static string FrequencyName(WorkRepeatFrequency frequency)=>frequency switch{WorkRepeatFrequency.Daily=>"Hằng ngày",WorkRepeatFrequency.Weekly=>"Hằng tuần",WorkRepeatFrequency.Monthly=>"Hằng tháng",WorkRepeatFrequency.Yearly=>"Hằng năm",WorkRepeatFrequency.Quarterly=>"Hằng quý",_=>"Tùy chỉnh theo số ngày"};
}
