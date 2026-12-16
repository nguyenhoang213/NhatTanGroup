using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkTaskDateRangeChecks
{
    public static void Run(Action<string,bool> check)
    {
        var today=new DateOnly(2026,12,7);
        void Range(string code,DateOnly first,DateOnly last){var r=WorkTaskDateRange.Resolve(code,null,null,today);check("Quick date range "+code,r.From==first && r.To==last);}
        Range("today",today,today);Range("yesterday",today.AddDays(-1),today.AddDays(-1));Range("tomorrow",today.AddDays(1),today.AddDays(1));
        Range("last3",today.AddDays(-3),today.AddDays(-1));Range("last7",today.AddDays(-7),today.AddDays(-1));Range("last30",today.AddDays(-29),today);
        Range("thisWeek",today,today.AddDays(6));Range("lastWeek",today.AddDays(-7),today.AddDays(-1));Range("nextWeek",today.AddDays(7),today.AddDays(13));
        Range("lastMonth",new(2026,11,1),new(2026,11,30));Range("thisMonth",new(2026,12,1),new(2026,12,31));Range("nextMonth",new(2027,1,1),new(2027,1,31));
        Range("thisQuarter",new(2026,10,1),new(2026,12,31));Range("lastQuarter",new(2026,7,1),new(2026,9,30));
        Range("thisYear",new(2026,1,1),new(2026,12,31));Range("lastYear",new(2025,1,1),new(2025,12,31));
        Range("next3",today.AddDays(1),today.AddDays(3));Range("next7",today.AddDays(1),today.AddDays(7));
        check("Quick range calendar handles leap February",WorkTaskDateRange.Resolve("lastMonth",null,null,new(2024,3,1)).To==new DateOnly(2024,2,29));
        check("All time clears previous range",WorkTaskDateRange.Resolve("all",today,today,today) is {From:null,To:null});
        bool Denied(Action a){try{a();return false;}catch(RequestRuleException){return true;}}
        check("Reversed dates rejected",Denied(()=>WorkTaskDateRange.Resolve("custom",today,today.AddDays(-1),today)));
        check("Unknown quick range rejected",Denied(()=>WorkTaskDateRange.Resolve("unexpected",null,null,today)));
        var tasks=new[]{new WorkTask{Id=1,StartAt=today.AddDays(-1).ToDateTime(TimeOnly.MinValue),DueAt=today.AddDays(1).ToDateTime(TimeOnly.MinValue)},
            new WorkTask{Id=2},new WorkTask{Id=3,Status=WorkTaskStatus.Completed,StartAt=today.AddDays(-3).ToDateTime(TimeOnly.MinValue),DueAt=today.AddDays(5).ToDateTime(TimeOnly.MinValue),CompletedAt=today.AddDays(-1).ToDateTime(new(8,0)).AddHours(-7)}}.AsQueryable();
        var ids=WorkTaskDateRange.Resolve("today",null,null,today).Apply(tasks,today).Select(t=>t.Id).ToArray();
        check("Today includes spanning and undated tasks, excludes earlier completed task",ids.SequenceEqual(new[]{1,2}));
        check("Range end includes entire final day",WorkTaskDateRange.Resolve("yesterday",null,null,today).Apply(tasks,today).Any(t=>t.Id==3));
        check("Undated tasks only appear in ranges containing today",!WorkTaskDateRange.Resolve("yesterday",null,null,today).Apply(tasks,today).Any(t=>t.Id==2));
        check("Open range supported",WorkTaskDateRange.Resolve(null,today,null,today).From==today);
        using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=offline;Database=HRM_DB;Integrated Security=true;TrustServerCertificate=true").Options,new Microsoft.AspNetCore.Http.HttpContextAccessor());
        check("Date range filters translate before paging in SQL",WorkTaskDateRange.Resolve("today",null,null,today).Apply(db.WorkTasks,today).Take(50).ToQueryString().Contains("DATEADD"));
        var saved=WorkTablePreferences.Filters(WorkTablePreferences.NormalizeFilters("{\"datePreset\":\"today\",\"fromDate\":\"2026-12-07\",\"toDate\":\"2026-12-07\"}"));
        check("Date range persists with existing table preferences",saved["datePreset"]=="today");
    }
}
