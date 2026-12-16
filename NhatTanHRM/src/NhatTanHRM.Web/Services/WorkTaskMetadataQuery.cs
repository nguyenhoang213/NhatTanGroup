using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskMetadataQuery
{
    public static IQueryable<WorkTask> Filter(ApplicationDbContext db,IQueryable<WorkTask> tasks,int? label,int? customStatus,WorkCustomFieldDefinition? field,string? raw)
    {
        if(label.HasValue)tasks=tasks.Where(t=>db.WorkTaskLabels.Any(l=>l.WorkTaskId==t.Id && l.LabelId==label));
        if(customStatus.HasValue)tasks=tasks.Where(t=>t.CustomStatusId==customStatus);
        if(field!=null && !string.IsNullOrWhiteSpace(raw)){
            var parsed=WorkTaskMetadataPolicy.Parse(field,raw,field.Options.Select(o=>o.Id));
            var values=db.WorkTaskFieldValues.Where(v=>v.FieldId==field.Id);
            if(parsed.TextValue!=null)values=values.Where(v=>v.TextValue!=null && v.TextValue.Contains(parsed.TextValue));
            else if(parsed.NumberValue.HasValue)values=values.Where(v=>v.NumberValue==parsed.NumberValue);
            else if(parsed.DateValue.HasValue)values=values.Where(v=>v.DateValue==parsed.DateValue);
            else if(parsed.BooleanValue.HasValue)values=values.Where(v=>v.BooleanValue==parsed.BooleanValue);
            else if(parsed.EmployeeId.HasValue)values=values.Where(v=>v.EmployeeId==parsed.EmployeeId);
            else if(parsed.OptionIdsJson!=null){
                foreach(var option in System.Text.Json.JsonSerializer.Deserialize<int[]>(parsed.OptionIdsJson)??[]){var token=","+option+",";values=values.Where(v=>v.OptionIdsJson!=null && v.OptionIdsJson.Replace("[",",").Replace("]",",").Contains(token));}
            }
            tasks=tasks.Where(t=>values.Any(v=>v.WorkTaskId==t.Id));
        }
        return tasks;
    }
    public static bool OnDate(DateTime? start,DateTime? due,DateOnly day,string basis)
    {
        var date=day.ToDateTime(TimeOnly.MinValue);
        return basis switch{"start"=>start?.Date==date,"span"=>(start??due)?.Date<=date && (due??start)?.Date>=date,_=>due?.Date==date};
    }
    public static IQueryable<WorkTask> Calendar(IQueryable<WorkTask> tasks,DateTime from,DateTime until,string basis)=>basis switch{
        "start"=>tasks.Where(t=>t.StartAt==null || t.StartAt>=from && t.StartAt<until),
        "span"=>tasks.Where(t=>t.StartAt==null && t.DueAt==null || (t.StartAt??t.DueAt)<until && (t.DueAt??t.StartAt)>=from),
        _=>tasks.Where(t=>t.DueAt==null || t.DueAt>=from && t.DueAt<until)};

    public static bool OnDisplayDate(DateTime? start, DateTime? due, WorkTaskStatus status, DateTime? completedUtc,
        DateOnly day, string basis, DateOnly today)
    {
        var completed = status == WorkTaskStatus.Completed && completedUtc.HasValue
            ? DateOnly.FromDateTime(completedUtc.Value.AddHours(7)) : (DateOnly?)null;
        if (completed.HasValue && day > completed.Value) return false;
        if (start == null && due == null && !completed.HasValue)
            return status != WorkTaskStatus.Completed && day == today;
        var first = start.HasValue ? DateOnly.FromDateTime(start.Value) : due.HasValue ? DateOnly.FromDateTime(due.Value) : completed!.Value;
        var end = completed ?? (due.HasValue ? DateOnly.FromDateTime(due.Value) : first > today ? first : today);
        return basis switch { "start" => day == first, "span" => first <= day && day <= end, _ => day == end };
    }

    public static IQueryable<WorkTask> DisplayCalendar(IQueryable<WorkTask> tasks, DateTime from, DateTime until,
        string basis, DateOnly today)
    {
        var localToday = today.ToDateTime(TimeOnly.MinValue);
        // Completion is stored in UTC, while StartAt/DueAt are Vietnam wall-clock dates from the forms.
        var points = tasks.Where(t => t.Status != WorkTaskStatus.Completed || t.CompletedAt != null || t.StartAt != null || t.DueAt != null)
            .Select(t => new { Task = t, Finished = t.Status == WorkTaskStatus.Completed ? t.CompletedAt : null,
                Begin = t.StartAt ?? t.DueAt, OpenEnd = t.DueAt ?? (t.StartAt > localToday ? t.StartAt.Value : localToday),
                Undated = t.StartAt == null && t.DueAt == null && t.Status != WorkTaskStatus.Completed })
            .Select(p => new { p.Task, p.Undated, p.Finished,
                Begin = p.Begin ?? (p.Finished != null ? p.Finished.Value.AddHours(7) : localToday),
                End = p.Finished != null ? p.Finished.Value.AddHours(7) : p.OpenEnd })
            .Where(p => p.Finished == null || p.Finished.Value.AddHours(7) >= from);
        return (basis switch {
            "start" => points.Where(p => p.Undated || p.Begin >= from && p.Begin < until),
            "span" => points.Where(p => p.Undated || p.Begin < until && p.End >= from),
            _ => points.Where(p => p.Undated || p.End >= from && p.End < until)
        }).Select(p => p.Task);
    }
}
