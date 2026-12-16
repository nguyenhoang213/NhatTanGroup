using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

// All operations retain a WorkTasks root. EXISTS predicates never multiply rows by relations/overlays.
public static class WorkspaceReportQuery
{
    public const int PageSize = 25, ExportLimit = 10000;
    public static WorkspaceReportFilter Normalize(WorkspaceReportFilter f, DateTime now)
    {
        if (f.Mode is not ("personal" or "workspace" or "management") || f.DateBasis is not ("created" or "due" or "completed") ||
            f.Dimension is not ("employee" or "group" or "workspace" or "status" or "priority" or "branch" or "department" or "time") ||
            f.Metric is not ("all" or "leaves" or "openLeaves" or "open" or "cancelled" or "completed" or "overdue" or "dueSoon" or "onTime" or "late" or "unknown" or "duration" or "result" or "noResult" or "reviewed" or "accepted" or "reworked" or "pendingReview" or "rated") ||
            f.Tab is not (null or "overview" or "progress" or "results" or "details" or "employees" or "workspaces" or "groups") || f.Tree is not ("all" or "roots" or "children" or "leaves") ||
            f.ResultState is not ("all" or "with" or "without") || f.ReviewState is not ("all" or "reviewed" or "accepted" or "reworked" or "pendingReview" or "rated") ||
            f.Resolution is not ("auto" or "day" or "week" or "month" or "quarter" or "year") || f.Sort is not ("name" or "total" or "leaves" or "openLeaves" or "completed" or "overdue" or "progress") ||
            f.DrillDimension is not (null or "employee" or "branch" or "department" or "workspace" or "group" or "status" or "priority" or "time") || f.DrillId<0 || f.DrillDimension!=null && f.DrillId==null ||
            f.EventMetric is not (null or "created" or "completed" or "rated") || f.EventMetric!=null && (f.EventFrom==null || f.EventTo==null || f.EventFrom>f.EventTo || f.EventFrom.Value.Year<2000 || f.EventTo.Value.Year>2099) ||
            f.Compare is not ("none" or "month" or "quarter" or "year" or "custom") || f.RatingFrom is <1 or >5 || f.RatingTo is <1 or >5 || f.RatingFrom>f.RatingTo ||
            f.DrillRating is <1 or >5 ||
            f.BranchId<0 || f.DepartmentId<0 || f.CreatorId<=0 || f.LabelId<=0 || f.Keyword?.Length>200 || f.Sheets==null || f.Sheets.Length is <1 or >9 || f.Sheets.Any(s=>!WorkReportAnalysisService.SheetNames.ContainsKey(s)) ||
            f.Status.HasValue && !Enum.IsDefined(f.Status.Value) || f.Priority.HasValue && !Enum.IsDefined(f.Priority.Value) ||
            f.WorkspaceId < 0 || f.EmployeeId <= 0 || f.GroupId < 0 || f.Mode == "workspace" && f.WorkspaceId is not > 0 ||
            f.From?.Year < 2000 || f.To?.Year < 2000 || f.From?.Year > 2099 || f.To?.Year > 2099 || f.From?.Date > f.To?.Date ||
            f.Page is < 1 or > 100000 || f.GroupPage is < 1 or > 100000)
            throw new RequestRuleException("Bộ lọc báo cáo không hợp lệ.");
        var asOf = f.AsOf ?? now;
        if (asOf > now.AddMinutes(1) || asOf < now.AddDays(-1)) throw new RequestRuleException("Mốc báo cáo đã hết hiệu lực. Hãy lọc lại.");
        var preset=f.DatePreset??(f.From.HasValue || f.To.HasValue?"custom":"all");
        if(f.Compare is "month" or "quarter" or "year")preset=f.Compare=="month"?"thisMonth":f.Compare=="quarter"?"thisQuarter":"thisYear";
        var range=WorkTaskDateRange.Resolve(preset,f.From.HasValue?DateOnly.FromDateTime(f.From.Value):null,f.To.HasValue?DateOnly.FromDateTime(f.To.Value):null,DateOnly.FromDateTime(asOf.AddHours(7)));
        if(f.Compare=="custom" && (f.CompareFrom==null || f.CompareTo==null || f.CompareFrom>f.CompareTo) ||
            f.CompareFrom?.Year is <2000 or >2099 || f.CompareTo?.Year is <2000 or >2099)throw new RequestRuleException("Khoảng so sánh không hợp lệ.");
        if(f.DrillDimension=="time" && f.DrillId!=0 && (!DateTime.TryParseExact(f.DrillId?.ToString(),"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var day) || day.Year is <2000 or >2099 || f.DrillTo<day || f.DrillTo?.Year>2099))throw new RequestRuleException("Khoảng tổng hợp không hợp lệ.");
        return f with {Dimension=f.Tab=="employees"?"employee":f.Tab=="workspaces"?"workspace":f.Tab=="groups"?"group":f.Dimension,From=range.From?.ToDateTime(TimeOnly.MinValue),To=range.To?.ToDateTime(TimeOnly.MinValue),DatePreset=preset,AsOf=DateTime.SpecifyKind(asOf,DateTimeKind.Utc),Tree=f.LeavesOnly?"leaves":f.Tree,LeavesOnly=false};
    }
    public static IQueryable<WorkTask> Scope(IQueryable<WorkTask> query, PermissionScopeSnapshot scope)
    {
        if(scope.V2Scope!=null)return query.Where(scope.V2Scope.Predicate<WorkTask>(t=>t.AssignedToEmployeeId,t=>t.BranchId,t=>t.DepartmentId));
        if (scope.Company) return query;
        if (scope.BranchIds.Count > 0) return query.Where(t=>t.BranchId.HasValue && scope.BranchIds.Contains(t.BranchId.Value));
        if (scope.DepartmentIds.Count > 0 && scope.OwnBranchId.HasValue)
            return query.Where(t=>t.BranchId==scope.OwnBranchId && t.DepartmentId.HasValue && scope.DepartmentIds.Contains(t.DepartmentId.Value));
        if (scope.Self && scope.EmployeeId.HasValue) return query.Where(t=>t.AssignedToEmployeeId==scope.EmployeeId);
        return query.Where(t=>false);
    }
    public static IQueryable<WorkTask> Managed(ApplicationDbContext db,PermissionScopeSnapshot scope) =>
        Scope(db.WorkTasks.AsNoTracking().Where(t=>!t.IsArchived),scope);

    public static IQueryable<WorkTask> Authorized(ApplicationDbContext db,int actor,bool shared,bool export)
    {
        var query=WorkWorkspaceAccess.Reportable(db,actor).AsNoTracking();
        if(!shared)query=query.Where(t=>t.WorkspaceId==null);
        if(export)query=query.Where(t=>t.WorkspaceId==null || !t.Workspace!.IsArchived &&
            (t.Workspace.OwnerEmployeeId==actor || t.Workspace.Members.Any(m=>m.EmployeeId==actor && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || t.Workspace.Settings.MembersCanExport));
        return query;
    }
    public static IQueryable<WorkspaceReportFact> Facts(IQueryable<WorkTask> allowed,WorkspaceReportFilter f)
    {
        var now=f.AsOf!.Value.AddHours(7); // DueAt/CompletedDueAt are Vietnam wall time; completion/creation are UTC.
        var soon=now.AddDays(7);
        var ids=allowed.Select(t=>t.Id);
        return WorkTaskTimeStatistics.Project(allowed,f.AsOf!.Value).Select(fact=>new WorkspaceReportFact {
            ParentId=fact.Task.ParentTaskId,CreatorId=fact.Task.CreatedByEmployeeId,BranchId=fact.Task.BranchId,BranchName=fact.Task.Branch==null?"Chưa có chi nhánh":fact.Task.Branch.BranchName,
            DepartmentId=fact.Task.DepartmentId,DepartmentName=fact.Task.Department==null?"Chưa có phòng ban":fact.Task.Department.DepartmentName,
            Avatar=fact.Task.AssignedToEmployee.Profile==null?null:fact.Task.AssignedToEmployee.Profile.AvatarPath,
            StartAt=fact.Task.StartAt,
            CustomStatusId=fact.Task.CustomStatusId,AcceptanceState=fact.Task.AcceptanceState,CreatorName=fact.Task.CreatedByEmployee==null?"Hệ thống":fact.Task.CreatedByEmployee.LastName+" "+fact.Task.CreatedByEmployee.FirstName,
            EventAt=f.DateBasis=="due"?fact.Task.DueAt:f.DateBasis=="completed"?fact.Task.CompletedAt==null?null:fact.Task.CompletedAt.Value.AddHours(7):fact.Task.CreatedAtUtc.AddHours(7),
            Id=fact.Task.Id,Code=fact.Task.Code,Title=fact.Task.Title,EmployeeId=fact.Task.AssignedToEmployeeId,
            EmployeeName=fact.Task.AssignedToEmployee.LastName+" "+fact.Task.AssignedToEmployee.FirstName+" ("+fact.Task.AssignedToEmployee.EmployeeCode+")",
            WorkspaceId=fact.Task.WorkspaceId,WorkspaceName=fact.Task.WorkspaceId==null?"Cá nhân":fact.Task.Workspace!.Name,
            GroupId=fact.Task.Group!=null && fact.Task.WorkspaceId!=null && fact.Task.Group.WorkspaceId==fact.Task.WorkspaceId?fact.Task.WorkGroupId:null,
            GroupName=fact.Task.Group!=null && fact.Task.WorkspaceId!=null && fact.Task.Group.WorkspaceId==fact.Task.WorkspaceId?fact.Task.Group.Name:"Chưa phân nhóm",
            Status=fact.Task.Status,Priority=fact.Task.Priority,Progress=fact.Task.Progress,
            Leaf=!fact.Task.Children.Any(child=>ids.Contains(child.Id)),
            CreatedAtUtc=fact.Task.CreatedAtUtc,DueAt=fact.Task.DueAt,CompletedAt=fact.Task.CompletedAt,CompletedDueAt=fact.Task.CompletedDueAt,Result=fact.Task.Result,
            Overdue=fact.Overdue,
            DueSoon=fact.DueSoon,
            OnTime=fact.OnTime,
            Late=fact.Late,
            DurationMinutes=fact.Task.Status==WorkTaskStatus.Completed && fact.Task.CompletedAt>=fact.Task.CreatedAtUtc ? (double?)EF.Functions.DateDiffMinute(fact.Task.CreatedAtUtc,fact.Task.CompletedAt):null
        });
    }
    public static IQueryable<WorkspaceReportFact> Filter(IQueryable<WorkspaceReportFact> q,WorkspaceReportFilter f)
    {
        if(f.BranchId.HasValue)q=q.Where(t=>(t.BranchId??0)==f.BranchId);
        if(f.DepartmentId.HasValue)q=q.Where(t=>(t.DepartmentId??0)==f.DepartmentId);
        if(f.CreatorId.HasValue)q=q.Where(t=>t.CreatorId==f.CreatorId);
        if(!string.IsNullOrWhiteSpace(f.Keyword)){var keyword=f.Keyword.Trim();q=q.Where(t=>t.Title.Contains(keyword) || t.Code.Contains(keyword) || t.EmployeeName.Contains(keyword));}
        if(f.Tree=="roots")q=q.Where(t=>t.ParentId==null);
        if(f.Tree=="children")q=q.Where(t=>t.ParentId!=null);
        if(f.Tree=="leaves")q=q.Where(t=>t.Leaf);
        if(f.ResultState=="with")q=q.Where(t=>t.Result!=null && t.Result!="");
        if(f.ResultState=="without")q=q.Where(t=>t.Result==null || t.Result=="");
        if(f.Mode=="workspace" || f.WorkspaceId.HasValue)q=f.WorkspaceId==0?q.Where(t=>t.WorkspaceId==null):q.Where(t=>t.WorkspaceId==f.WorkspaceId);
        if(f.EmployeeId.HasValue)q=q.Where(t=>t.EmployeeId==f.EmployeeId);
        if(f.GroupId.HasValue)q=f.GroupId==0?q.Where(t=>t.GroupId==null):q.Where(t=>t.GroupId==f.GroupId);
        if(f.Status.HasValue)q=q.Where(t=>t.Status==f.Status);
        if(f.Priority.HasValue)q=q.Where(t=>t.Priority==f.Priority);
        if(f.LeavesOnly)q=q.Where(t=>t.Leaf);
        var start=f.From;var end=f.To?.AddDays(1);
        if(f.DateBasis!="due"){start=start?.AddHours(-7);end=end?.AddHours(-7);}
        if(start.HasValue)q=f.DateBasis switch {"due"=>q.Where(t=>t.DueAt>=start),"completed"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt>=start),_=>q.Where(t=>t.CreatedAtUtc>=start)};
        if(end.HasValue)q=f.DateBasis switch {"due"=>q.Where(t=>t.DueAt<end),"completed"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt<end),_=>q.Where(t=>t.CreatedAtUtc<end)};
        return q;
    }
    public static IQueryable<WorkspaceReportFact> Metric(ApplicationDbContext db,IQueryable<WorkspaceReportFact> q,string metric) => metric switch {
        "open"=>q.Where(t=>t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled),
        "cancelled"=>q.Where(t=>t.Status==WorkTaskStatus.Cancelled),
        "noResult"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && (t.Result==null || t.Result=="")),
        "leaves"=>q.Where(t=>t.Leaf),"openLeaves"=>q.Where(t=>t.Leaf && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled),
        "completed"=>q.Where(t=>t.Status==WorkTaskStatus.Completed),"overdue"=>q.Where(t=>t.Overdue),"dueSoon"=>q.Where(t=>t.DueSoon),
        "onTime"=>q.Where(t=>t.OnTime),"late"=>q.Where(t=>t.Late),"unknown"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && !t.OnTime && !t.Late),
        "duration"=>q.Where(t=>t.Leaf && t.DurationMinutes!=null),"result"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.Result!=null && t.Result!=""),
        "reviewed"=>q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id)),
        "accepted"=>q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.Accepted==true && r.ReviewedAtUtc!=null)),
        "reworked"=>q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.Accepted==false && r.ReviewedAtUtc!=null)),
        "pendingReview"=>q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.ReviewedAtUtc==null)),
        "rated"=>q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.Accepted==true && r.ReviewedAtUtc!=null && r.Rating>=1 && r.Rating<=5)),_=>q
    };
    public static IQueryable<WorkspaceReportSummary> Summary(IQueryable<WorkspaceReportFact> q)=>q.GroupBy(t=>1).Select(g=>new WorkspaceReportSummary {
        Total=g.Count(),Leaves=g.Count(t=>t.Leaf),OpenLeaves=g.Count(t=>t.Leaf && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled),
        AverageProgress=g.Average(t=>t.Leaf?(decimal?)t.Progress:null),Completed=g.Count(t=>t.Status==WorkTaskStatus.Completed),Overdue=g.Count(t=>t.Overdue),DueSoon=g.Count(t=>t.DueSoon),
        OnTime=g.Count(t=>t.OnTime),Late=g.Count(t=>t.Late),UnknownDeadline=g.Count(t=>t.Status==WorkTaskStatus.Completed && !t.OnTime && !t.Late),
        DurationSamples=g.Count(t=>t.Leaf && t.DurationMinutes!=null),AverageMinutes=g.Average(t=>t.Leaf?t.DurationMinutes:null),WithResult=g.Count(t=>t.Status==WorkTaskStatus.Completed && t.Result!=null && t.Result!="")
    });
    public static IQueryable<WorkspaceReportGroup> Groups(IQueryable<WorkspaceReportFact> q,string dimension)
    {
        var keys=dimension switch {
            "branch"=>q.Select(t=>new {Id=t.BranchId,Name=t.BranchName,Task=t}),
            "department"=>q.Select(t=>new {Id=t.DepartmentId,Name=t.DepartmentName,Task=t}),
            "time"=>q.Select(t=>new {Id=t.EventAt==null?(int?)0:t.EventAt.Value.Year*10000+t.EventAt.Value.Month*100+t.EventAt.Value.Day,Name="",Task=t}),
            "workspace"=>q.Select(t=>new {Id=t.WorkspaceId,Name=t.WorkspaceName,Task=t}),
            "group"=>q.Select(t=>new {Id=t.GroupId,Name=t.GroupName,Task=t}),
            "status"=>q.Select(t=>new {Id=(int?)t.Status,Name="",Task=t}),
            "priority"=>q.Select(t=>new {Id=(int?)t.Priority,Name="",Task=t}),
            _=>q.Select(t=>new {Id=(int?)t.EmployeeId,Name=t.EmployeeName,Task=t})};
        return keys.GroupBy(t=>new{t.Id,t.Name}).Select(g=>new WorkspaceReportGroup{Id=g.Key.Id,Name=g.Key.Name,Total=g.Count(),Leaves=g.Count(t=>t.Task.Leaf),
            OpenLeaves=g.Count(t=>t.Task.Leaf && t.Task.Status!=WorkTaskStatus.Completed && t.Task.Status!=WorkTaskStatus.Cancelled),Progress=g.Average(t=>t.Task.Leaf?(decimal?)t.Task.Progress:null),
            Completed=g.Count(t=>t.Task.Status==WorkTaskStatus.Completed),Overdue=g.Count(t=>t.Task.Overdue),Open=g.Count(t=>t.Task.Status!=WorkTaskStatus.Completed && t.Task.Status!=WorkTaskStatus.Cancelled),Cancelled=g.Count(t=>t.Task.Status==WorkTaskStatus.Cancelled)});
    }
    public static IQueryable<WorkspaceReviewSummary> Reviews(ApplicationDbContext db,IQueryable<WorkspaceReportFact> q)
    {
        var ids=q.Select(t=>t.Id);
        return ReviewSummary(db.WorkTaskReviews.AsNoTracking().Where(r=>ids.Contains(r.WorkTaskId)));
    }
    public static IQueryable<WorkspaceReviewSummary> ReviewSummary(IQueryable<WorkTaskReview> reviews)=>reviews.GroupBy(r=>1).Select(g=>new WorkspaceReviewSummary {
            Submitted=g.Count(),Pending=g.Count(r=>r.ReviewedAtUtc==null),Accepted=g.Count(r=>r.Accepted==true && r.ReviewedAtUtc!=null),Reworked=g.Count(r=>r.Accepted==false && r.ReviewedAtUtc!=null),
            UniqueSubmitted=g.Select(r=>r.WorkTaskId).Distinct().Count(),UniqueAccepted=g.Where(r=>r.Accepted==true && r.ReviewedAtUtc!=null).Select(r=>r.WorkTaskId).Distinct().Count(),
            UniqueReworked=g.Where(r=>r.Accepted==false && r.ReviewedAtUtc!=null).Select(r=>r.WorkTaskId).Distinct().Count(),
            Rated=g.Count(r=>r.Accepted==true && r.ReviewedAtUtc!=null && r.Rating>=1 && r.Rating<=5),AverageRating=g.Average(r=>r.Accepted==true && r.ReviewedAtUtc!=null && r.Rating>=1 && r.Rating<=5?(double?)r.Rating:null)
        });
    public static string GroupName(WorkspaceReportGroup g,string dimension)=>dimension switch {"status"=>WorkTaskStatusText.Get((WorkTaskStatus)g.Id!.Value),"priority"=>PriorityName((WorkTaskPriority)g.Id!.Value),"time" when g.Id>0 && g.Name==""=>$"{g.Id%100:00}/{g.Id/100%100:00}/{g.Id/10000}",_=>g.Name};
    public static string PriorityName(WorkTaskPriority p)=>p switch {WorkTaskPriority.Low=>"Thấp",WorkTaskPriority.Normal=>"Bình thường",WorkTaskPriority.High=>"Cao",_=>"Khẩn cấp"};
}
