using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class DashboardRequestQueries
{
    public static IQueryable<WorkRequest> Forms(IQueryable<WorkRequest> rows,int employee,bool leave,bool overtime,bool explanation)=>
        rows.Where(r=>r.EmployeeId==employee && r.Status==WorkRequestStatus.Pending &&
            (r.Kind==WorkRequestKind.Leave && leave || r.Kind==WorkRequestKind.Overtime && overtime || r.Kind==WorkRequestKind.AttendanceExplanation && explanation));
    public static IQueryable<WorkTaskOperationalRequest> Operations(IQueryable<WorkTaskOperationalRequest> rows,IQueryable<WorkTask> readable,int employee)=>
        rows.Where(r=>r.RequestedByEmployeeId==employee && r.Status==WorkOperationalStatus.Pending && readable.Any(t=>t.Id==r.WorkTaskId));
    public static IQueryable<WorkTaskReview> Reviews(IQueryable<WorkTaskReview> rows,IQueryable<WorkTask> readable,int employee)=>
        rows.Where(r=>r.SubmittedByEmployeeId==employee && r.ReviewedAtUtc==null && r.Task.Status==WorkTaskStatus.PendingReview && readable.Any(t=>t.Id==r.WorkTaskId));
}
