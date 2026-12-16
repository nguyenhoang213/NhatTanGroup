using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed partial class WorkTaskAnalyticsService
{
    private static Task<List<WorkAnalyticsRow>> Rows(IQueryable<WorkTask> q,CancellationToken ct)=>q.Select(t=>new WorkAnalyticsRow{
        Id=t.Id,ParentId=t.ParentTaskId,Title=t.Title,AssigneeId=t.AssignedToEmployeeId,CreatorId=t.CreatedByEmployeeId,
        Assignee=t.AssignedToEmployee.LastName+" "+t.AssignedToEmployee.FirstName,Creator=t.CreatedByEmployee==null?"Hệ thống":t.CreatedByEmployee.LastName+" "+t.CreatedByEmployee.FirstName,
        Avatar=t.AssignedToEmployee.Profile==null?null:t.AssignedToEmployee.Profile.AvatarPath,CreatorAvatar=t.CreatedByEmployee==null || t.CreatedByEmployee.Profile==null?null:t.CreatedByEmployee.Profile.AvatarPath,
        WorkspaceId=t.WorkspaceId,Workspace=t.Workspace==null?null:t.Workspace.Name,Group=t.WorkspaceId!=null && t.Group!=null && t.Group.WorkspaceId==t.WorkspaceId?t.Group.Name:null,BranchId=t.BranchId,
        Branch=t.Branch==null?null:t.Branch.BranchName,DepartmentId=t.DepartmentId,Department=t.Department==null?null:t.Department.DepartmentName,
        DueAt=t.DueAt,StartAt=t.StartAt,CompletedAt=t.CompletedAt,CreatedAt=t.CreatedAtUtc,Status=t.Status,CustomStatusId=t.CustomStatusId,Priority=t.Priority,
        Acceptance=t.AcceptanceState,Progress=t.Progress,Version=Convert.ToBase64String(t.RowVersion),Archived=t.IsArchived,SourceArchived=t.Workspace!=null && t.Workspace.IsArchived,
        Recurring=t.RecurringScheduleId!=null,Checklist=t.Checklists.Count(c=>!c.IsArchived),ChecklistDone=t.Checklists.Count(c=>!c.IsArchived && c.IsCompleted),
        ReviewerId=t.ReviewerEmployeeId,Reviewer=t.ReviewerEmployee==null?null:t.ReviewerEmployee.LastName+" "+t.ReviewerEmployee.FirstName}).ToListAsync(ct);
    private async Task RowMetadata(IEnumerable<WorkAnalyticsRow> rows,WorkAnalyticsPage model,string user,CancellationToken ct)
    {
        var map=rows.ToDictionary(t=>t.Id);var ids=map.Keys.ToArray();if(ids.Length==0)return;
        var labels=await db.WorkTaskLabels.AsNoTracking().Where(l=>ids.Contains(l.WorkTaskId)).Select(l=>new{l.WorkTaskId,l.Label.Name}).ToListAsync(ct);
        foreach(var g in labels.GroupBy(l=>l.WorkTaskId))map[g.Key].Labels=string.Join(", ",g.Select(l=>l.Name));
        var people=await db.WorkTaskParticipants.AsNoTracking().Where(p=>ids.Contains(p.WorkTaskId)).Select(p=>new{p.WorkTaskId,p.EmployeeId,p.Role,Name=p.Employee.LastName+" "+p.Employee.FirstName}).ToListAsync(ct);
        foreach(var g in people.GroupBy(p=>p.WorkTaskId)){map[g.Key].Collaborators=string.Join(", ",g.Where(p=>p.Role==WorkTaskParticipantRole.Collaborator).Select(p=>p.Name));map[g.Key].Followers=string.Join(", ",g.Where(p=>p.Role==WorkTaskParticipantRole.Follower).Select(p=>p.Name));}
        var fields=await db.WorkTaskFieldValues.AsNoTracking().Where(v=>ids.Contains(v.WorkTaskId)).ToListAsync(ct);
        var optionIds=fields.SelectMany(v=>v.OptionIdsJson==null?[]:JsonSerializer.Deserialize<int[]>(v.OptionIdsJson)??[]).Distinct().ToArray();
        var options=await db.WorkCustomFieldOptions.AsNoTracking().Where(o=>optionIds.Contains(o.Id)).ToDictionaryAsync(o=>o.Id,o=>o.Name,ct);
        var employeeIds=fields.Where(v=>v.EmployeeId!=null).Select(v=>v.EmployeeId!.Value).Distinct().ToArray();
        var employees=await db.Employees.AsNoTracking().Where(e=>employeeIds.Contains(e.EmployeeID)).ToDictionaryAsync(e=>e.EmployeeID,e=>e.LastName+" "+e.FirstName,ct);
        foreach(var v in fields)map[v.WorkTaskId].Fields["field_"+v.FieldId]=v.TextValue??v.NumberValue?.ToString("N2",CultureInfo.GetCultureInfo("vi-VN"))??v.DateValue?.ToString("dd-MM-yyyy HH:mm")??(v.BooleanValue.HasValue?v.BooleanValue.Value?"Có":"Không":null)??(v.EmployeeId.HasValue?employees.GetValueOrDefault(v.EmployeeId.Value,"Nhân viên"):null)??string.Join(", ",(JsonSerializer.Deserialize<int[]>(v.OptionIdsJson??"[]")??[]).Select(id=>options.GetValueOrDefault(id,"Lựa chọn cũ")));
        var rights=new Dictionary<string,bool>();
        foreach(var action in new[]{"View","SharedView","Edit","Create","Progress","Review"})rights[action]=await permissions.AllowsAsync(user,"PersonalWorkTasks."+action,new(model.Actor),ct);
        var deletion=await permissions.GetScopeAsync(user,"WorkManagement.Delete",ct);
        var spaceIds=map.Values.Where(t=>t.WorkspaceId!=null).Select(t=>t.WorkspaceId!.Value).Distinct().ToArray();
        var spaces=await WorkWorkspaceAccess.Memberships(db,model.Actor).AsNoTracking().Where(w=>spaceIds.Contains(w.Id)).Include(w=>w.Members).Include(w=>w.Settings).AsSplitQuery().ToDictionaryAsync(w=>w.Id,ct);
        foreach(var row in map.Values){
            var source=row.WorkspaceId.HasValue?spaces.GetValueOrDefault(row.WorkspaceId.Value):null;
            var readable=rights["View"] && (row.WorkspaceId==null || rights["SharedView"]);
            var candidate=new WorkTask{Id=row.Id,WorkspaceId=row.WorkspaceId,CreatedByEmployeeId=row.CreatorId,AssignedToEmployeeId=row.AssigneeId,IsArchived=row.Archived,
                Participants=people.Where(p=>p.WorkTaskId==row.Id && p.EmployeeId==model.Actor).Select(p=>new WorkTaskParticipant{EmployeeId=p.EmployeeId,Role=p.Role}).ToList()};
            row.CanEdit=readable && rights["Edit"] && !row.SourceArchived && WorkTaskEditingPolicy.CanEdit(candidate,model.Actor,source);
            row.CanCopy=readable && rights["Create"];
            row.CanChangeStatus=readable && !row.Archived && !row.SourceArchived && (rights["Progress"] && (row.AssigneeId==model.Actor || row.CreatorId==model.Actor) && row.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview) || rights["Review"] && row.ReviewerId==model.Actor && row.Status==WorkTaskStatus.PendingReview);
            row.CanArchive=model.Actor>0 && !row.Archived && !row.SourceArchived && deletion?.Allows(model.Actor,row.BranchId,row.DepartmentId,row.CreatorId)==true && (source==null || WorkWorkspaceConfigurationPolicy.Allows(source,model.Actor,"Delete"));
        }
    }
    private async Task Options(IQueryable<WorkTask> allowed,WorkAnalyticsPage model,CancellationToken ct)
    {
        model.Options["BranchIds"]=await allowed.Select(t=>new{Id=t.BranchId??0,Name=t.Branch==null?"Chưa xác định chi nhánh":t.Branch.BranchName}).Distinct().OrderBy(x=>x.Name).Select(x=>new WorkAnalyticsOption(x.Id,x.Name)).ToListAsync(ct);
        model.Options["DepartmentIds"]=await allowed.Select(t=>new{Id=t.DepartmentId??0,Name=t.Department==null?"Chưa có phòng ban":t.Department.DepartmentName}).Distinct().OrderBy(x=>x.Name).Select(x=>new WorkAnalyticsOption(x.Id,x.Name)).ToListAsync(ct);
        model.Options["PositionIds"]=await allowed.Select(t=>new{Id=t.AssignedToEmployee.PositionID??0,Name=t.AssignedToEmployee.Position==null?"Chưa có chức vụ":t.AssignedToEmployee.Position.PositionName}).Distinct().OrderBy(x=>x.Name).Select(x=>new WorkAnalyticsOption(x.Id,x.Name)).ToListAsync(ct);
        model.Options["WorkspaceIds"]=await allowed.Select(t=>new{Id=t.WorkspaceId??0,Name=t.Workspace==null?"Công việc cá nhân":t.Workspace.Name}).Distinct().OrderBy(x=>x.Name).Select(x=>new WorkAnalyticsOption(x.Id,x.Name)).ToListAsync(ct);
        model.Options["GroupIds"]=await allowed.Select(t=>new{Id=t.WorkspaceId!=null && t.Group!=null && t.Group.WorkspaceId==t.WorkspaceId?t.WorkGroupId??0:0,Name=t.WorkspaceId!=null && t.Group!=null && t.Group.WorkspaceId==t.WorkspaceId?t.Group.Name:"Chưa phân nhóm"}).Distinct().OrderBy(x=>x.Name).Select(x=>new WorkAnalyticsOption(x.Id,x.Name)).ToListAsync(ct);
        var people=await allowed.Select(t=>t.AssignedToEmployeeId).Union(allowed.Where(t=>t.CreatedByEmployeeId!=null).Select(t=>t.CreatedByEmployeeId!.Value)).Union(allowed.SelectMany(t=>t.Participants.Select(p=>p.EmployeeId))).Union(allowed.Where(t=>t.ReviewerEmployeeId!=null).Select(t=>t.ReviewerEmployeeId!.Value)).ToListAsync(ct);
        model.Options["EmployeeIds"]=await db.Employees.AsNoTracking().Where(e=>people.Contains(e.EmployeeID)).OrderBy(e=>e.FirstName).Select(e=>new WorkAnalyticsOption(e.EmployeeID,e.LastName+" "+e.FirstName+" · "+e.EmployeeCode)).ToListAsync(ct);
        foreach(var key in new[]{"CreatorIds","ParticipantIds","FollowerIds","PersonId"})model.Options[key]=model.Options["EmployeeIds"];
        var spaces=allowed.Where(t=>t.WorkspaceId!=null).Select(t=>t.WorkspaceId!.Value).Distinct();
        model.CustomStatuses=await db.WorkWorkspaceStatuses.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
        model.CustomPriorities=await db.WorkWorkspacePriorities.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
        model.Options["CustomStatusIds"]=model.CustomStatuses.Select(s=>new WorkAnalyticsOption(s.Id,s.Name)).ToList();
        var labelIds=db.WorkTaskLabels.Where(l=>allowed.Any(t=>t.Id==l.WorkTaskId)).Select(l=>l.LabelId);
        model.Options["LabelIds"]=await db.WorkWorkspaceLabels.AsNoTracking().Where(l=>labelIds.Contains(l.Id)).OrderBy(l=>l.Name).Select(l=>new WorkAnalyticsOption(l.Id,l.Name)).ToListAsync(ct);
        model.FieldNames=await db.WorkCustomFieldDefinitions.AsNoTracking().Where(d=>spaces.Contains(d.WorkspaceId) && !d.IsArchived).ToDictionaryAsync(d=>"field_"+d.Id,d=>d.Name,ct);
        model.Layout.Columns=model.Layout.Columns.Concat(model.FieldNames.Keys.Where(k=>model.Layout.Columns.All(c=>c.Id!=k)).Select(k=>new WorkTableColumn(k,160,false))).ToArray();
    }
    private static IQueryable<WorkAnalyticsGroup> EmployeeQuery(IQueryable<WorkTask> q,string role,DateTime utc)
    {
        var keys=role switch{
            "creator"=>q.Select(t=>new{Id=(int?)t.CreatedByEmployeeId,Name=t.CreatedByEmployee==null?"Hệ thống":t.CreatedByEmployee.LastName+" "+t.CreatedByEmployee.FirstName,Task=t}),
            "reviewer"=>q.Where(t=>t.ReviewerEmployeeId!=null).Select(t=>new{Id=t.ReviewerEmployeeId,Name=t.ReviewerEmployee!.LastName+" "+t.ReviewerEmployee.FirstName,Task=t})
                .Concat(q.SelectMany(t=>t.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Reviewer && p.EmployeeId!=t.ReviewerEmployeeId).Select(p=>new{Id=(int?)p.EmployeeId,Name=p.Employee.LastName+" "+p.Employee.FirstName,Task=t}))),
            "collaborator"=>q.SelectMany(t=>t.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Collaborator).Select(p=>new{Id=(int?)p.EmployeeId,Name=p.Employee.LastName+" "+p.Employee.FirstName,Task=t})),
            "follower"=>q.SelectMany(t=>t.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Follower).Select(p=>new{Id=(int?)p.EmployeeId,Name=p.Employee.LastName+" "+p.Employee.FirstName,Task=t})),
            _=>q.Select(t=>new{Id=(int?)t.AssignedToEmployeeId,Name=t.AssignedToEmployee.LastName+" "+t.AssignedToEmployee.FirstName,Task=t})};
        var now=utc.AddHours(7);
        return keys.GroupBy(k=>new{k.Id,k.Name}).Select(g=>new WorkAnalyticsGroup{Id=g.Key.Id,Name=g.Key.Name,Total=g.Count(),OverdueTodo=g.Count(t=>t.Task.Status==WorkTaskStatus.Todo && t.Task.DueAt<now),OverdueInProgress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress && t.Task.DueAt<now),Todo=g.Count(t=>t.Task.Status==WorkTaskStatus.Todo),InProgress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress),Completed=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed),
            Overdue=g.Count(t=>t.Task.DueAt<now && t.Task.Status!=WorkTaskStatus.Completed && t.Task.Status!=WorkTaskStatus.Cancelled),AverageProgress=g.Average(t=>t.Task.Progress),
            OnTime=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed && t.Task.CompletedAt!=null && t.Task.CompletedDueAt!=null && t.Task.CompletedAt.Value.AddHours(7)<=t.Task.CompletedDueAt)});
    }
    private static Task<List<WorkAnalyticsGroup>> EmployeeGroups(IQueryable<WorkTask> q,WorkAnalyticsFilter f,CancellationToken ct)=>OrderGroups(EmployeeQuery(q,f.Role,f.AsOf!.Value),f.Sort).Take(25).ToListAsync(ct);
    private async Task EmployeeMetadata(List<WorkAnalyticsGroup> groups,CancellationToken ct)
    {
        var ids=groups.Select(g=>g.Id!.Value).ToArray();
        var employees=await db.Employees.AsNoTracking().Where(e=>ids.Contains(e.EmployeeID)).Select(e=>new{e.EmployeeID,e.EmployeeCode,e.BranchID,Branch=e.Branch==null?null:e.Branch.BranchName,Department=e.Department==null?null:e.Department.DepartmentName}).ToListAsync(ct);
        foreach(var g in groups){var e=employees.Single(p=>p.EmployeeID==g.Id);g.Code=e.EmployeeCode;g.BranchId=e.BranchID;g.Branch=e.Branch;g.Department=e.Department;}
    }
    private async Task<List<WorkAnalyticsPoint>> Timeline(IQueryable<WorkTask> q,WorkAnalyticsFilter f,CancellationToken ct)
    {
        var start=f.FromDate??DateOnly.FromDateTime((await q.MinAsync(t=>(DateTime?)t.CreatedAtUtc,ct)??f.AsOf!.Value).AddHours(7));
        var end=f.ToDate??DateOnly.FromDateTime(f.AsOf!.Value.AddHours(7));
        var from=start.ToDateTime(TimeOnly.MinValue);var until=end.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var created=await q.Where(t=>t.CreatedAtUtc>=from.AddHours(-7) && t.CreatedAtUtc<until.AddHours(-7)).GroupBy(t=>t.CreatedAtUtc.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToListAsync(ct);
        var due=await q.Where(t=>t.DueAt>=from && t.DueAt<until).GroupBy(t=>t.DueAt!.Value.Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToListAsync(ct);
        var completed=await q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt>=from.AddHours(-7) && t.CompletedAt<until.AddHours(-7)).GroupBy(t=>t.CompletedAt!.Value.AddHours(7).Date)
            .Select(g=>new{Day=g.Key,Count=g.Count(),OnTime=g.Count(t=>t.CompletedDueAt!=null && t.CompletedAt!.Value.AddHours(7)<=t.CompletedDueAt),Late=g.Count(t=>t.CompletedDueAt!=null && t.CompletedAt!.Value.AddHours(7)>t.CompletedDueAt)}).ToListAsync(ct);
        var result=new List<WorkAnalyticsPoint>();
        foreach(var bucket in WorkAnalyticsCalendar.Buckets(start,end,f.Resolution)){
            var cursor=bucket.From;var last=bucket.To;var a=cursor.ToDateTime(TimeOnly.MinValue);var b=last.AddDays(1).ToDateTime(TimeOnly.MinValue);
            result.Add(new(cursor,last,bucket.Label,
                created.Where(t=>t.Day>=a && t.Day<b).Sum(t=>t.Count),completed.Where(t=>t.Day>=a && t.Day<b).Sum(t=>t.Count),due.Where(t=>t.Day>=a && t.Day<b).Sum(t=>t.Count),completed.Where(t=>t.Day>=a && t.Day<b).Sum(t=>t.OnTime),completed.Where(t=>t.Day>=a && t.Day<b).Sum(t=>t.Late)));
        }
        return result;
    }
}
