using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class DashboardPendingChecks
{
    public static void Run(Action<string,bool> check)
    {
        var forms=(from person in new[]{1,2} from kind in Enum.GetValues<WorkRequestKind>() from status in Enum.GetValues<WorkRequestStatus>()
                   select new WorkRequest{EmployeeId=person,Kind=kind,Status=status}).AsQueryable();
        var mine=DashboardRequestQueries.Forms(forms,1,true,true,true).ToArray();
        check("Dashboard combines all three own pending application kinds",mine.Length==3 && mine.All(r=>r.EmployeeId==1 && r.Status==WorkRequestStatus.Pending));
        check("Dashboard hides unpermitted form modules",DashboardRequestQueries.Forms(forms,1,false,true,false).Single().Kind==WorkRequestKind.Overtime);
        check("Dashboard with no form rights has no form data",!DashboardRequestQueries.Forms(forms,1,false,false,false).Any());
        var task=new WorkTask{Id=1,Status=WorkTaskStatus.PendingReview};var readable=new[]{task}.AsQueryable();
        var requests=(from person in new[]{1,2} from id in new[]{1,2} from status in Enum.GetValues<WorkOperationalStatus>()
                      select new WorkTaskOperationalRequest{RequestedByEmployeeId=person,WorkTaskId=id,Status=status}).AsQueryable();
        var operation=DashboardRequestQueries.Operations(requests,readable,1).Single();
        check("Dashboard pending operations require both owner and readable task",operation.RequestedByEmployeeId==1 && operation.WorkTaskId==1 && operation.Status==WorkOperationalStatus.Pending);
        var reviews=new[]{new WorkTaskReview{Task=task,WorkTaskId=1,SubmittedByEmployeeId=1},
            new WorkTaskReview{Task=task,WorkTaskId=1,SubmittedByEmployeeId=2},
            new WorkTaskReview{Task=task,WorkTaskId=1,SubmittedByEmployeeId=1,ReviewedAtUtc=DateTime.UtcNow}}.AsQueryable();
        check("Dashboard shows only own unresolved review submissions",DashboardRequestQueries.Reviews(reviews,readable,1).Count()==1);
        task.Status=WorkTaskStatus.InProgress;
        check("Returned or reopened tasks leave pending review list",!DashboardRequestQueries.Reviews(reviews,readable,1).Any());
        using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=offline;Database=HRM_DB;Integrated Security=true;TrustServerCertificate=true").Options,new Microsoft.AspNetCore.Http.HttpContextAccessor());
        check("Pending application query translates ownership and status to SQL",DashboardRequestQueries.Forms(db.WorkRequests,1,true,false,true).ToQueryString().Contains("EmployeeId"));
        check("Pending task requests translate readable ACL into SQL",DashboardRequestQueries.Operations(db.WorkTaskOperationalRequests,WorkWorkspaceAccess.Readable(db,1),1).ToQueryString().Contains("EXISTS"));
        check("Pending reviews translate without database connection",DashboardRequestQueries.Reviews(db.WorkTaskReviews,WorkWorkspaceAccess.Readable(db,1),1).ToQueryString().Contains("ReviewedAtUtc"));
        var notices=WorkTaskNotices.Filter(db,db.Notifications,false).ToQueryString();
        check("Approval requests remain in inbox despite optional workflow notice setting",notices.Contains("WorkTask.Workflow:request:"));
    }
}
