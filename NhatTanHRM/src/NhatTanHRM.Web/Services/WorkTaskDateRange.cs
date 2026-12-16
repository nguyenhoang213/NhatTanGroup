using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record WorkDatePreset(string Code,string Name);
public sealed record WorkTaskDateRange(DateOnly? From,DateOnly? To,string Preset)
{
    public static readonly WorkDatePreset[] Presets=[
        new("all","Tất cả thời gian"),new("custom","Tùy chọn"),
        new("lastMonth","Tháng trước"),new("last7","7 ngày trước"),new("last3","3 ngày trước"),
        new("yesterday","Hôm qua"),new("today","Hôm nay"),new("tomorrow","Ngày mai"),new("nextWeek","Tuần sau"),
        new("thisWeek","Tuần này"),new("lastWeek","Tuần trước"),new("thisMonth","Tháng này"),new("nextMonth","Tháng sau"),
        new("last30","30 ngày gần nhất"),new("next3","3 ngày tới"),new("next7","7 ngày tới"),
        new("thisQuarter","Quý này"),new("lastQuarter","Quý trước"),new("thisYear","Năm này"),new("lastYear","Năm trước")];
    public static WorkTaskDateRange Resolve(string? preset,DateOnly? from,DateOnly? to,DateOnly today)
    {
        preset=string.IsNullOrEmpty(preset)?(from.HasValue || to.HasValue?"custom":"thisWeek"):preset;
        if(!Presets.Any(p=>p.Code==preset))throw new RequestRuleException("Khoảng ngày chọn nhanh không hợp lệ.");
        var monday=today.AddDays(-((int)today.DayOfWeek+6)%7);
        var month=new DateOnly(today.Year,today.Month,1);
        var quarter=new DateOnly(today.Year,((today.Month-1)/3)*3+1,1);
        (from,to)=preset switch {
            "all"=>(null,null),"custom"=>(from,to),
            "lastMonth"=>(month.AddMonths(-1),month.AddDays(-1)),
            "last7"=>(today.AddDays(-7),today.AddDays(-1)),"last3"=>(today.AddDays(-3),today.AddDays(-1)),
            "yesterday"=>(today.AddDays(-1),today.AddDays(-1)),"today"=>(today,today),"tomorrow"=>(today.AddDays(1),today.AddDays(1)),
            "nextWeek"=>(monday.AddDays(7),monday.AddDays(13)),"thisWeek"=>(monday,monday.AddDays(6)),"lastWeek"=>(monday.AddDays(-7),monday.AddDays(-1)),
            "thisMonth"=>(month,month.AddMonths(1).AddDays(-1)),"nextMonth"=>(month.AddMonths(1),month.AddMonths(2).AddDays(-1)),
            "last30"=>(today.AddDays(-29),today),"next3"=>(today.AddDays(1),today.AddDays(3)),"next7"=>(today.AddDays(1),today.AddDays(7)),
            "thisQuarter"=>(quarter,quarter.AddMonths(3).AddDays(-1)),"lastQuarter"=>(quarter.AddMonths(-3),quarter.AddDays(-1)),
            "thisYear"=>(new(today.Year,1,1),new(today.Year,12,31)),"lastYear"=>(new(today.Year-1,1,1),new(today.Year-1,12,31)),
            _=>(from,to)};
        if(from>to)throw new RequestRuleException("Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.");
        return new(from,to,preset);
    }
    public IQueryable<WorkTask> Apply(IQueryable<WorkTask> tasks,DateOnly today)
    {
        if(From==null && To==null)return tasks;
        if(From>today || To<today)
            tasks=tasks.Where(t=>t.StartAt!=null || t.DueAt!=null || t.Status==WorkTaskStatus.Completed && t.CompletedAt!=null);
        var start=From?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
        var end=To==null || To==DateOnly.MaxValue?DateTime.MaxValue:To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return WorkTaskMetadataQuery.DisplayCalendar(tasks,start,end,"span",today);
    }
}
