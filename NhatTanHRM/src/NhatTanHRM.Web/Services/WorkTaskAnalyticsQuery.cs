using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public static class WorkTaskAnalyticsQuery
{
    public static System.Linq.Expressions.Expression<Func<WorkTask,bool>> PublicWork(bool archived=false)=>t=>
        (!t.IsArchived || archived) && t.WorkspaceId!=null && t.Workspace!=null &&
        (t.Privacy==WorkTaskPrivacy.Public || t.Privacy==null && t.Visibility==WorkTaskVisibility.Shared);
    public static WorkAnalyticsFilter Normalize(WorkAnalyticsFilter f,DateTime utc)
    {
        if(f.Tab is not (null or "overview" or "all" or "groups" or "employees") || f.DateBasis is not ("activity" or "created" or "due" or "completed") ||
            f.Tree is not ("all" or "roots" or "children" or "leaves") || f.Role is not ("assignee" or "creator" or "collaborator" or "follower" or "reviewer") ||
            f.Metric is not ("all" or "todo" or "inProgress" or "completed" or "overdue" or "dueSoon" or "dueToday" or "noDeadline" or "onTime" or "late" or "noCompletedDeadline" or "pendingReview" or "unassigned") ||
            f.Resolution is not ("auto" or "day" or "week" or "month" or "quarter" or "year") ||
            f.Sort is not ("name" or "newest" or "due" or "priority" or "total" or "overdue" or "completion") || f.GroupView is not ("list" or "cards") ||
            f.Page is <1 or >100000 || f.Keyword?.Length>200 || f.ProgressFrom is <0 or >100 || f.ProgressTo is <0 or >100 || f.ProgressFrom>f.ProgressTo ||
            f.OverdueBand is <0 or >4 || f.PersonId<=0 || f.ParentId<=0 || f.Statuses.Any(s=>!Enum.IsDefined(s)) || f.Priorities.Any(s=>!Enum.IsDefined(s)))
            throw new RequestRuleException("Bộ lọc quản lý công việc không hợp lệ.");
        foreach(var ids in new[]{f.BranchIds,f.DepartmentIds,f.PositionIds,f.WorkspaceIds,f.GroupIds,f.EmployeeIds,f.CreatorIds,f.ParticipantIds,f.FollowerIds,f.CustomStatusIds,f.LabelIds})
            if(ids.Length>100 || ids.Any(i=>i<0))throw new RequestRuleException("Danh sách bộ lọc không hợp lệ hoặc vượt 100 lựa chọn.");
        var now=f.AsOf??utc;
        if(now>utc.AddMinutes(1) || now<utc.AddDays(-1))now=utc;
        var range=WorkTaskDateRange.Resolve(f.DatePreset,f.FromDate,f.ToDate,DateOnly.FromDateTime(now.AddHours(7)));
        foreach(var d in new[]{range.From,range.To,f.CreatedFrom,f.CreatedTo,f.DueFrom,f.DueTo,f.CompletedFrom,f.CompletedTo})
            if(d.HasValue && d.Value.Year is <2000 or >2099)throw new RequestRuleException("Chọn ngày từ năm 2000 đến 2099.");
        if(f.CreatedFrom>f.CreatedTo || f.DueFrom>f.DueTo || f.CompletedFrom>f.CompletedTo)throw new RequestRuleException("Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.");
        return f with{FromDate=range.From,ToDate=range.To,DatePreset=range.Preset,AsOf=DateTime.SpecifyKind(now,DateTimeKind.Utc)};
    }
    public static IQueryable<WorkTask> Scope(IQueryable<WorkTask> q,PermissionScopeSnapshot scope)
    {
        if(scope.Self && scope.EmployeeId is int actor)return q.Where(t=>t.AssignedToEmployeeId==actor || t.CreatedByEmployeeId==actor);
        return WorkspaceReportQuery.Scope(q,scope);
    }
    public static IQueryable<WorkTask> Allowed(ApplicationDbContext db,PermissionScopeSnapshot scope,bool archived=false,PermissionScopeSnapshot? archiveScope=null)
    {
        var q=Scope(db.WorkTasks.AsNoTracking().Where(scope.SystemWorkObserver?PublicWork(archived):WorkWorkspaceAccess.ReadPredicate(scope.EmployeeId??-1,archived)),scope);
        if(!archived || archiveScope==null)return q.Where(t=>!t.IsArchived && (t.WorkspaceId==null || !t.Workspace!.IsArchived));
        var archivable=archiveScope.Self?q.Where(t=>t.CreatedByEmployeeId==archiveScope.EmployeeId):Scope(q,archiveScope);
        return q.Where(t=>!t.IsArchived && (t.WorkspaceId==null || !t.Workspace!.IsArchived) || archivable.Any(a=>a.Id==t.Id));
    }
    public static IQueryable<WorkTask> Apply(ApplicationDbContext db,IQueryable<WorkTask> q,WorkAnalyticsFilter f,bool dates=true)
    {
        var now=f.AsOf!.Value.AddHours(7);var soon=now.AddDays(7);var today=now.Date;
        if(f.BranchIds.Length>0)q=q.Where(t=>f.BranchIds.Contains(t.BranchId??0));
        if(f.DepartmentIds.Length>0)q=q.Where(t=>f.DepartmentIds.Contains(t.DepartmentId??0));
        if(f.PositionIds.Length>0)q=q.Where(t=>f.PositionIds.Contains(t.AssignedToEmployee.PositionID??0));
        if(f.WorkspaceIds.Length>0)q=q.Where(t=>f.WorkspaceIds.Contains(t.WorkspaceId??0));
        if(f.GroupIds.Length>0)q=q.Where(t=>f.GroupIds.Contains(t.WorkspaceId!=null && t.Group!=null && t.Group.WorkspaceId==t.WorkspaceId?t.WorkGroupId??0:0));
        if(f.EmployeeIds.Length>0)q=q.Where(t=>f.EmployeeIds.Contains(t.AssignedToEmployeeId));
        if(f.CreatorIds.Length>0)q=q.Where(t=>t.CreatedByEmployeeId.HasValue && f.CreatorIds.Contains(t.CreatedByEmployeeId.Value));
        if(f.ParticipantIds.Length>0)q=q.Where(t=>t.Participants.Any(p=>f.ParticipantIds.Contains(p.EmployeeId) && p.Role==WorkTaskParticipantRole.Collaborator));
        if(f.FollowerIds.Length>0)q=q.Where(t=>t.Participants.Any(p=>f.FollowerIds.Contains(p.EmployeeId) && p.Role==WorkTaskParticipantRole.Follower));
        if(f.PersonId.HasValue)q=f.Role switch{
            "creator"=>q.Where(t=>t.CreatedByEmployeeId==f.PersonId),"reviewer"=>q.Where(t=>t.ReviewerEmployeeId==f.PersonId || t.Participants.Any(p=>p.EmployeeId==f.PersonId && p.Role==WorkTaskParticipantRole.Reviewer)),
            "collaborator"=>q.Where(t=>t.Participants.Any(p=>p.EmployeeId==f.PersonId && p.Role==WorkTaskParticipantRole.Collaborator)),"follower"=>q.Where(t=>t.Participants.Any(p=>p.EmployeeId==f.PersonId && p.Role==WorkTaskParticipantRole.Follower)),_=>q.Where(t=>t.AssignedToEmployeeId==f.PersonId)};
        if(f.Statuses.Length>0)q=q.Where(t=>f.Statuses.Contains(t.Status));
        if(f.Priorities.Length>0)q=q.Where(t=>f.Priorities.Contains(t.Priority));
        if(f.CustomStatusIds.Length>0)q=q.Where(t=>f.CustomStatusIds.Contains(t.CustomStatusId??0));
        if(f.LabelIds.Length>0)q=q.Where(t=>db.WorkTaskLabels.Any(l=>l.WorkTaskId==t.Id && f.LabelIds.Contains(l.LabelId)));
        if(f.ParentId.HasValue)q=q.Where(t=>t.ParentTaskId==f.ParentId);
        if(f.Tree=="roots")q=q.Where(t=>t.ParentTaskId==null);
        if(f.Tree=="children")q=q.Where(t=>t.ParentTaskId!=null);
        if(f.Tree=="leaves")q=q.Where(t=>!t.Children.Any(c=>!c.IsArchived));
        if(f.RecurringOnly)q=q.Where(t=>t.RecurringScheduleId!=null);
        if(!string.IsNullOrWhiteSpace(f.Keyword)){var term=f.Keyword.Trim();q=q.Where(t=>t.Title.Contains(term) || (t.AssignedToEmployee.LastName+" "+t.AssignedToEmployee.FirstName).Contains(term) || t.AssignedToEmployee.EmployeeCode.Contains(term));}
        if(f.ProgressFrom.HasValue)q=q.Where(t=>t.Progress>=f.ProgressFrom);
        if(f.ProgressTo.HasValue)q=q.Where(t=>t.Progress<=f.ProgressTo);
        q=f.Metric switch{
            "todo"=>q.Where(t=>t.Status==WorkTaskStatus.Todo),"inProgress"=>q.Where(t=>t.Status==WorkTaskStatus.InProgress),"completed"=>q.Where(t=>t.Status==WorkTaskStatus.Completed),
            "pendingReview"=>q.Where(t=>t.Status==WorkTaskStatus.PendingReview),"noDeadline"=>q.Where(t=>t.DueAt==null),"unassigned"=>q.Where(t=>false),
            "overdue"=>q.Where(t=>t.DueAt<now && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled),
            "dueSoon"=>q.Where(t=>t.DueAt>=now && t.DueAt<=soon && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled),
            "dueToday"=>q.Where(t=>t.DueAt>=today && t.DueAt<today.AddDays(1) && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled),
            "onTime"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt!=null && t.CompletedDueAt!=null && t.CompletedAt.Value.AddHours(7)<=t.CompletedDueAt),
            "late"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt!=null && t.CompletedDueAt!=null && t.CompletedAt.Value.AddHours(7)>t.CompletedDueAt),
            "noCompletedDeadline"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedDueAt==null && t.DueAt==null),_=>q};
        if(f.OverdueBand is int band){int[] min=[0,3,7,14,30];int[] max=[3,7,14,30,int.MaxValue];var lower=now.AddDays(-min[band]);var upper=band==4?DateTime.MinValue:now.AddDays(-max[band]);
            q=q.Where(t=>t.DueAt<lower && t.DueAt>=upper && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled);}
        q=DateFilter(q,f.CreatedFrom,f.CreatedTo,"created",now);
        q=DateFilter(q,f.DueFrom,f.DueTo,"due",now);
        if(f.CompletedFrom.HasValue || f.CompletedTo.HasValue)q=DateFilter(q,f.CompletedFrom,f.CompletedTo,"completed",now);
        return dates?DateFilter(q,f.FromDate,f.ToDate,f.DateBasis,now):q;
    }
    public static IQueryable<WorkTask> DateFilter(IQueryable<WorkTask> q,DateOnly? from,DateOnly? to,string basis,DateTime now)
    {
        var start=from?.ToDateTime(TimeOnly.MinValue);var end=to?.AddDays(1).ToDateTime(TimeOnly.MinValue);
        if(basis=="activity"){
            // All outstanding tasks remain visible even when created before the selected period.
            if(end.HasValue)q=q.Where(t=>t.CreatedAtUtc<end.Value.AddHours(-7));
            if(start.HasValue)q=q.Where(t=>t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled || t.CompletedAt!=null && t.CompletedAt.Value.AddHours(7)>=start || t.DueAt>=start);
            return q;
        }
        if(basis=="due"){if(start.HasValue)q=q.Where(t=>t.DueAt>=start);if(end.HasValue)q=q.Where(t=>t.DueAt<end);}
        else if(basis=="completed"){q=q.Where(t=>t.Status==WorkTaskStatus.Completed);if(start.HasValue)q=q.Where(t=>t.CompletedAt>=start.Value.AddHours(-7));if(end.HasValue)q=q.Where(t=>t.CompletedAt<end.Value.AddHours(-7));}
        else {if(start.HasValue)q=q.Where(t=>t.CreatedAtUtc>=start.Value.AddHours(-7));if(end.HasValue)q=q.Where(t=>t.CreatedAtUtc<end.Value.AddHours(-7));}
        return q;
    }
    public static IQueryable<WorkAnalyticsSummary> Summary(IQueryable<WorkTask> q,DateTime utc)
    {
        var now=utc.AddHours(7);var soon=now.AddDays(7);var day=now.Date;var end=day.AddDays(1);
        return WorkTaskTimeStatistics.Project(q,utc).GroupBy(t=>1).Select(g=>new WorkAnalyticsSummary{Total=g.Count(),Todo=g.Count(t=>t.Task.Status==WorkTaskStatus.Todo),InProgress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress),Completed=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed),
            Overdue=g.Count(t=>t.Overdue),DueSoon=g.Count(t=>t.DueSoon),
            DueToday=g.Count(t=>t.Task.DueAt>=day && t.Task.DueAt<end && t.Task.Status!=WorkTaskStatus.Completed && t.Task.Status!=WorkTaskStatus.Cancelled),PendingReview=g.Count(t=>t.Task.Status==WorkTaskStatus.PendingReview),NoDeadline=g.Count(t=>t.Task.DueAt==null),
            OnTime=g.Count(t=>t.OnTime),Late=g.Count(t=>t.Late),
            CompletedNoDeadline=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed && t.Task.CompletedDueAt==null && t.Task.DueAt==null),UnknownCompletion=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed && (t.Task.CompletedAt==null || t.Task.CompletedDueAt==null && t.Task.DueAt!=null)),AverageProgress=g.Average(t=>t.Task.Progress)});
    }
    public static IQueryable<WorkAnalyticsGroup> Groups(IQueryable<WorkTask> q,string dimension,DateTime utc)
    {
        var now=utc.AddHours(7);
        var keys=dimension switch{
            "branch"=>q.Select(t=>new{Id=t.BranchId,Name=t.Branch==null?"Chưa xác định chi nhánh":t.Branch.BranchName,Task=t}),
            "workspace"=>q.Select(t=>new{Id=t.WorkspaceId,Name=t.Workspace==null?"Công việc cá nhân":t.Workspace.Name,Task=t}),
            "status"=>q.Select(t=>new{Id=t.CustomStatusId,Name=((int)t.Status).ToString(),Task=t}),
            "priority"=>q.Select(t=>new{Id=(int?)t.Priority,Name="",Task=t}),
            _=>q.Select(t=>new{Id=(int?)t.AssignedToEmployeeId,Name=t.AssignedToEmployee.LastName+" "+t.AssignedToEmployee.FirstName,Task=t})};
        return keys.GroupBy(k=>new{k.Id,k.Name}).Select(g=>new WorkAnalyticsGroup{Id=g.Key.Id,Name=g.Key.Name,Total=g.Count(),OverdueTodo=g.Count(t=>t.Task.Status==WorkTaskStatus.Todo && t.Task.DueAt<now),OverdueInProgress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress && t.Task.DueAt<now),Todo=g.Count(t=>t.Task.Status==WorkTaskStatus.Todo),InProgress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress),Completed=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed),
            PendingReview=g.Count(t=>t.Task.Status==WorkTaskStatus.PendingReview),Overdue=g.Count(t=>t.Task.DueAt<now && t.Task.Status!=WorkTaskStatus.Completed && t.Task.Status!=WorkTaskStatus.Cancelled),
            OnTime=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed && t.Task.CompletedAt!=null && t.Task.CompletedDueAt!=null && t.Task.CompletedAt.Value.AddHours(7)<=t.Task.CompletedDueAt),AverageProgress=g.Average(t=>t.Task.Progress)});
    }
}
