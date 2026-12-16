using System.Text.Json;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskRepeatAuditPolicy
{
    // No source titles, child ACLs, task payloads or user credentials enter this settings snapshot.
    public static string Schedule(WorkRecurringSchedule schedule)=>JsonSerializer.Serialize(new{schedule.Name,schedule.TemplateVersionId,schedule.DestinationWorkspaceId,schedule.WorkGroupId,
        schedule.Privacy,schedule.AssigneeEmployeeId,schedule.ReviewerEmployeeId,schedule.DeadlineOffsetMinutes,schedule.Frequency,schedule.Interval,schedule.Weekdays,schedule.MissingDay,
        schedule.CatchUp,schedule.GraceMinutes,schedule.TimeZoneId,schedule.StartsAtLocal,schedule.EndsAtLocal,schedule.NextIndex,schedule.NextRunAtUtc,schedule.IsPaused,schedule.IsArchived,schedule.LastError,
        TitleDate=schedule.BlueprintJson==null?null:WorkTaskBlueprintPolicy.Read(schedule.BlueprintJson).RecurringTitleDate});
    public static string Template(WorkTaskTemplate template,string hash)=>JsonSerializer.Serialize(new{template.Name,template.CurrentVersion,template.IsArchived,ContentHash=hash});
}
