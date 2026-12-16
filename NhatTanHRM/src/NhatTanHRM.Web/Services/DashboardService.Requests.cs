using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class DashboardService
{
    private async Task<IReadOnlyList<DashboardRequest>> PendingRequests(string userId,int employeeId,CancellationToken ct)
    {
        var rows=new List<DashboardRequest>();
        var person=await db.Employees.AsNoTracking().Where(e=>e.EmployeeID==employeeId).Select(e=>new{e.BranchID,e.DepartmentID}).SingleAsync(ct);
        async Task<bool> May(string code)=>await permissions.AllowsAsync(userId,code,new(employeeId,person.BranchID,person.DepartmentID),ct);
        if(await May("PersonalProfileChanges.View"))
            rows.AddRange(await db.EmployeeChangeRequests.AsNoTracking()
                .Where(r=>r.EmployeeID==employeeId && r.Status=="Pending")
                .Select(r=>new DashboardRequest(r.RequestID,r.RequestDate,"Pending","Thay đổi hồ sơ","MyProfile","RequestDetails",null,null,null)).ToListAsync(ct));
        var leave=await May("PersonalLeave.View");
        var overtime=await May("PersonalOvertime.View");
        var explanation=await May("PersonalAttendanceExplanation.View");
        var forms=await DashboardRequestQueries.Forms(db.WorkRequests.AsNoTracking(),employeeId,leave,overtime,explanation)
            .Select(r=>new{r.Id,r.Kind,r.CreatedAt}).ToListAsync(ct);
        rows.AddRange(forms.Select(r=>new DashboardRequest(r.Id,r.CreatedAt.ToOffset(TimeSpan.FromHours(7)).DateTime,"Pending",
            r.Kind==WorkRequestKind.Leave?"Đơn xin nghỉ":r.Kind==WorkRequestKind.Overtime?"Đơn tăng ca":"Giải trình chấm công",
            r.Kind==WorkRequestKind.AttendanceExplanation?"AttendanceExplanation":"WorkRequests","Details")));
        if(await May("PersonalWorkTasks.View")){
            var shared=await May("PersonalWorkTasks.SharedView");
            var tasks=WorkWorkspaceAccess.Readable(db,employeeId).Where(t=>shared || t.WorkspaceId==null);
            var operations=await DashboardRequestQueries.Operations(db.WorkTaskOperationalRequests.AsNoTracking(),tasks,employeeId)
                .Select(r=>new{r.Id,r.WorkTaskId,r.Kind,r.RequestedAtUtc,r.Task.Title}).ToListAsync(ct);
            rows.AddRange(operations.Select(r=>new DashboardRequest(r.WorkTaskId,r.RequestedAtUtc.AddHours(7),"Pending",
                (r.Kind switch{WorkOperationalKind.Extension=>"Gia hạn",WorkOperationalKind.Transfer=>"Chuyển giao",WorkOperationalKind.Cancel=>"Hủy công việc",_=>"Mở lại"})+": "+r.Title,"MyWork","Details")));
            var reviews=await DashboardRequestQueries.Reviews(db.WorkTaskReviews.AsNoTracking(),tasks,employeeId)
                .Select(r=>new{r.WorkTaskId,r.SubmittedAtUtc,r.Task.Title}).ToListAsync(ct);
            rows.AddRange(reviews.Select(r=>new DashboardRequest(r.WorkTaskId,r.SubmittedAtUtc.AddHours(7),"Pending","Nghiệm thu: "+r.Title,"MyWork","Details")));
        }
        // These are submissions by this employee, never the approver's queue or another employee's requests.
        foreach(var type in new[]{ApprovalRequestTypes.AttendanceClosing,ApprovalRequestTypes.Payroll}){
            var scope=await permissions.GetScopeAsync(userId,type==ApprovalRequestTypes.Payroll?"Payroll.View":"AttendanceClosing.View",ct);
            if(scope==null)continue;
            var branches=scope.BranchIds.ToArray();
            var approvals=await db.ApprovalInstances.AsNoTracking().Where(a=>a.RequesterEmployeeId==employeeId && a.RequestTypeCode==type &&
                a.Status==ApprovalInstanceStatus.Pending && (scope.Company || branches.Contains(a.BranchId)))
                .Select(a=>new{a.Id,a.BranchId,a.CreatedAt,a.CurrentStep,
                    Month=a.AttendanceClosingVersion!=null?a.AttendanceClosingVersion.Period.Month:a.PayrollBatchVersion!.Batch.Month}).ToListAsync(ct);
            rows.AddRange(approvals.Where(a=>scope.Allows(null,a.BranchId,null)).Select(a=>new DashboardRequest(a.Id,a.CreatedAt.ToOffset(TimeSpan.FromHours(7)).DateTime,"Pending",
                (type==ApprovalRequestTypes.Payroll?"Bảng lương":"Chốt công")+" "+a.Month.ToString("MM/yyyy")+" · Chờ duyệt cấp "+a.CurrentStep,
                type==ApprovalRequestTypes.Payroll?"Payroll":"AttendanceClosing","Index",a.BranchId,a.Month.Year,a.Month.Month)));
        }
        return rows.OrderByDescending(r=>r.SentAt).ThenBy(r=>r.Controller).ThenByDescending(r=>r.Id).ToArray();
    }
}
