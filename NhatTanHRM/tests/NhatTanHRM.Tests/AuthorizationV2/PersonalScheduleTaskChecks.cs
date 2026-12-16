using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class PersonalScheduleTaskChecks
{
    public static void Run(Action<string, bool> check)
    {
        var day = new DateOnly(2026, 12, 7);
        WorkTask Task(int id, DateTime? start, DateTime? due) => new() { Id = id, StartAt = start, DueAt = due };
        var items = new[] {
            Task(1, new(2026,12,6,22,0,0), new(2026,12,7,2,0,0)),
            Task(2, null, new(2026,12,7,0,0,0)),
            Task(3, new(2026,12,7,23,59,0), null),
            Task(4, new(2026,12,8,0,0,0), new(2026,12,9)),
            Task(5, new(2026,12,6), new(2026,12,6,23,59,59)),
            Task(6, new(2026,12,1), new(2026,12,20)), Task(7, null, null) };
        var ids = PersonalScheduleTasks.ForDay(items.AsQueryable(), day, day).Select(t => t.Id).ToArray();
        check("Schedule tasks span midnight and include deadline at midnight", ids.Contains(1) && ids.Contains(2));
        check("Schedule tasks include a start-only task on its start day", ids.Contains(3));
        check("Schedule tasks exclude tomorrow and yesterday", !ids.Contains(4) && !ids.Contains(5));
        check("Schedule tasks include multi-day work", ids.Contains(6));
        check("Today includes work with neither start nor deadline", ids.Contains(7));
        check("Unscheduled work is not assigned to other calendar dates", !PersonalScheduleTasks.ForDay(items.AsQueryable(), day.AddDays(1), day).Any(t => t.Id == 7));
        var completedUtc=new DateTime(2026,12,6,18,0,0,DateTimeKind.Utc); // Completed on 7 Dec in Vietnam.
        foreach(var basis in new[]{"due","span","start"})
            check("Calendar completion cap for "+basis,!WorkTaskMetadataQuery.OnDisplayDate(new(2026,12,1),new(2026,12,31),WorkTaskStatus.Completed,completedUtc,day.AddDays(1),basis,day));
        check("Due calendar uses actual completion date instead of future planned deadline",WorkTaskMetadataQuery.OnDisplayDate(new(2026,12,1),new(2026,12,31),WorkTaskStatus.Completed,completedUtc,day,"due",day));
        check("Open task without deadline stays on Today",WorkTaskMetadataQuery.OnDisplayDate(new(2026,12,1),null,WorkTaskStatus.InProgress,null,day,"due",day));
        check("Completed undated task does not reappear tomorrow",!WorkTaskMetadataQuery.OnDisplayDate(null,null,WorkTaskStatus.Completed,completedUtc,day.AddDays(1),"span",day.AddDays(1)));
        var finished=Task(8,new(2026,12,1),new(2026,12,31));finished.Status=WorkTaskStatus.Completed;finished.CompletedAt=completedUtc;
        check("Database calendar filter excludes completed work after actual completion",!PersonalScheduleTasks.ForDay(new[]{finished}.AsQueryable(),day.AddDays(1),day.AddDays(1)).Any());
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=1").Options,
            new HttpContextAccessor());
        var query = PersonalScheduleTasks.ForDay(PersonalScheduleTasks.Source(db, 42, false), day)
            .Select(t => new PersonalScheduleTask(t.Id,t.Code,t.Title,t.Status,t.AcceptanceState,t.Priority,t.Progress,t.StartAt,t.DueAt,t.Workspace == null ? null : t.Workspace.Name))
            .Take(PersonalScheduleTasks.PageSize + 1).ToQueryString();
        check("Schedule SQL filters assignee, private source, archive and dates before paging", query.Contains("AssignedToEmployeeId") && query.Contains("WorkspaceId] IS NULL") && query.Contains("IsArchived") && query.Contains("StartAt") && query.Contains("DueAt") && query.Contains("TOP("));
        var shared = PersonalScheduleTasks.Source(db, 42, true).ToQueryString();
        foreach(var basis in new[]{"start","due","span"}){
            var calendarSql=WorkTaskMetadataQuery.DisplayCalendar(PersonalScheduleTasks.Source(db,42,true),new(2026,12,1),new(2027,1,1),basis,day).Take(50).ToQueryString();
            check("Completion-aware calendar SQL translates for "+basis,calendarSql.Contains("CompletedAt") && calendarSql.Contains("DATEADD"));
        }
        check("Schedule shared-task SQL retains membership and privacy checks", shared.Contains("WorkWorkspaceMembers") && shared.Contains("OwnerEmployeeId") && shared.Contains("Privacy"));
        var previewSql = PersonalScheduleTasks.CalendarQuery(PersonalScheduleTasks.Source(db, 42, false), day, day.AddDays(6), day).ToQueryString();
        check("Calendar previews use one bounded UNION ALL query", previewSql.Contains("UNION ALL") && previewSql.Contains("TOP(") && previewSql.Contains("AssignedToEmployeeId"));
        var previewItems = PersonalScheduleTasks.CalendarQuery(items.AsQueryable(), day, day.AddDays(2), day).ToArray();
        check("Calendar previews do not duplicate task within a day", previewItems.GroupBy(item => new { item.Day, item.Id }).All(group => group.Count() == 1));
        var monthSql = PersonalScheduleTasks.CalendarQuery(PersonalScheduleTasks.Source(db, 42, true), new(2026, 12, 1), new(2026, 12, 31), day).ToQueryString();
        check("Monthly task previews retain privacy SQL", monthSql.Contains("WorkWorkspaceMembers") && monthSql.Contains("Privacy") && monthSql.Contains("CompletedAt"));
        var model = new NhatTanHRM.Controllers.MyScheduleController.PersonalSchedule(day,day,day,day,false,[],[],[]);
        check("Schedule hides task data when task permission is absent", model.Tasks == null);
    }
}
