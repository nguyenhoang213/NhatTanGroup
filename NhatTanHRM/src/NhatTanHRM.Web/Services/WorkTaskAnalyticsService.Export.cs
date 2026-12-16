using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;
public sealed partial class WorkTaskAnalyticsService
{
    public async Task<byte[]> Export(string user,WorkAnalyticsFilter filter,CancellationToken ct)
    {
        var scope=await Scope(user,ct);var export=await permissions.GetScopeAsync(user,"WorkReports.Export",ct)??throw new UnauthorizedAccessException();
        if(scope.EmployeeId==null)throw new UnauthorizedAccessException();
        filter=WorkTaskAnalyticsQuery.Normalize(filter,DateTime.UtcNow);
        var archiveScope=filter.IncludeArchived?await permissions.GetScopeAsync(user,"WorkManagement.Delete",ct):null;
        if(filter.IncludeArchived && archiveScope==null)throw new UnauthorizedAccessException();
        var allowed=WorkTaskAnalyticsQuery.Allowed(db,scope,filter.IncludeArchived,archiveScope);
        var q=WorkTaskAnalyticsQuery.Apply(db,allowed,filter);
        var exportable=WorkspaceReportQuery.Scope(q,export).Where(t=>t.WorkspaceId==null || !t.Workspace!.IsArchived && (t.Workspace.OwnerEmployeeId==scope.EmployeeId ||
            t.Workspace.Members.Any(m=>m.EmployeeId==scope.EmployeeId && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || t.Workspace.Settings.MembersCanViewReports && t.Workspace.Settings.MembersCanExport));
        if(await q.AnyAsync(t=>!exportable.Any(e=>e.Id==t.Id),ct))throw new UnauthorizedAccessException();
        if(await q.CountAsync(ct)>10000)throw new RequestRuleException("Chỉ xuất tối đa 10.000 công việc. Hãy thu hẹp bộ lọc.");
        var rows=await Rows(Order(q,filter.Sort),ct);
        var spaces=rows.Where(t=>t.WorkspaceId!=null).Select(t=>t.WorkspaceId!.Value).Distinct().ToArray();
        var statuses=await db.WorkWorkspaceStatuses.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
        var priorities=await db.WorkWorkspacePriorities.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
        using var book=new XLWorkbook();var sheet=book.AddWorksheet("Công việc");
        string[] titles=["Tên công việc","Người phụ trách","Người giao","Không gian","Nhóm","Chi nhánh","Phòng ban","Ưu tiên","Deadline","Tiến độ (%)","Trạng thái","Ngày tạo","Ngày hoàn thành"];
        for(var i=0;i<titles.Length;i++)sheet.Cell(1,i+1).SetValue(titles[i]);
        for(var i=0;i<rows.Count;i++){
            var t=rows[i];string[] values=[t.Title,t.Assignee,t.Creator,t.Workspace??"Cá nhân",t.Group??"",t.Branch??"",t.Department??"",WorkTaskMetadataDisplay.Priority(t.Priority,t.WorkspaceId,priorities),t.DueAt?.ToString("dd-MM-yyyy HH:mm")??"Không hạn",t.Progress.ToString(System.Globalization.CultureInfo.InvariantCulture),WorkTaskMetadataDisplay.Status(t.Status,t.Acceptance,t.CustomStatusId,statuses),t.CreatedAt.AddHours(7).ToString("dd-MM-yyyy HH:mm"),t.CompletedAt?.AddHours(7).ToString("dd-MM-yyyy HH:mm")??""];
            for(var col=0;col<values.Length;col++)sheet.Cell(i+2,col+1).SetValue(values[col]);
        }
        sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);sheet.Columns().Width=22;sheet.Column(1).Width=45;
        sheet.RangeUsed()?.SetAutoFilter();
        var totals=await WorkTaskAnalyticsQuery.Summary(q,filter.AsOf!.Value).SingleOrDefaultAsync(ct)??new();
        var summary=book.AddWorksheet("Tổng hợp");
        (string Name,string Value)[] metrics=[("Tổng công việc",totals.Total.ToString()),("Chưa thực hiện",totals.Todo.ToString()),("Đang thực hiện",totals.InProgress.ToString()),("Hoàn thành",totals.Completed.ToString()),("Đang quá hạn",totals.Overdue.ToString()),("Tỷ lệ hoàn thành",totals.CompletionRate.ToString("0.##")+"%"),("Tiến độ trung bình",totals.AverageProgress.ToString("0.##")+"%"),("Đúng hạn",totals.OnTime.ToString()),("Trễ hạn",totals.Late.ToString()),("Tỷ lệ đúng hạn",totals.OnTimeRate.HasValue?totals.OnTimeRate.Value.ToString("0.##")+"%":"Không có dữ liệu")];
        for(var i=0;i<metrics.Length;i++){summary.Cell(i+1,1).SetValue(metrics[i].Name);summary.Cell(i+1,2).SetValue(metrics[i].Value);}summary.Column(1).Width=28;summary.Column(2).Width=20;
        if(filter.Tab is "groups" or "employees"){
            var groups=filter.Tab=="groups"?await WorkTaskAnalyticsQuery.Groups(q.Where(t=>t.WorkspaceId!=null),"workspace",filter.AsOf!.Value).ToListAsync(ct):await EmployeeQuery(q,filter.Role,filter.AsOf!.Value).ToListAsync(ct);
            var sheetGroups=book.AddWorksheet(filter.Tab=="groups"?"Không gian chung":"Nhân viên");
            string[] headers=["Tên","Tổng","Chưa thực hiện","Đang thực hiện","Hoàn thành","Quá hạn","Đúng hạn","Tỷ lệ hoàn thành (%)","Tiến độ trung bình (%)"];
            for(var c=0;c<headers.Length;c++)sheetGroups.Cell(1,c+1).SetValue(headers[c]);
            for(var i=0;i<groups.Count;i++){var g=groups[i];sheetGroups.Cell(i+2,1).SetValue(g.Name);decimal[] values=[g.Total,g.Todo,g.InProgress,g.Completed,g.Overdue,g.OnTime,g.CompletionRate,g.AverageProgress];for(var c=0;c<values.Length;c++)sheetGroups.Cell(i+2,c+2).SetValue(values[c]);}
            sheetGroups.Columns().Width=22;sheetGroups.Column(1).Width=36;sheetGroups.Row(1).Style.Font.Bold=true;sheetGroups.SheetView.FreezeRows(1);
        }
        var note=book.AddWorksheet("Phạm vi");note.Cell(1,1).SetValue("Dữ liệu trong quyền xem và quyền xuất, mỗi WorkTaskId một lần. Cha và con đều được tính theo chế độ đang chọn.");
        note.Cell(2,1).SetValue("Trạng thái hiện tại, không phải trạng thái lịch sử. Ngày hoàn thành dùng CompletedAt UTC chuyển giờ Việt Nam; deadline dùng giờ Việt Nam.");
        note.Cell(3,1).SetValue($"Cơ sở ngày: {filter.DateBasis}; {filter.FromDate:dd-MM-yyyy} – {filter.ToDate:dd-MM-yyyy}; số dòng: {rows.Count}");
        using var output=new MemoryStream();book.SaveAs(output);
        db.AuditLogs.Add(new(){UserID=user,EmployeeID=scope.EmployeeId,Action="Export",EntityName="WorkTask",EntityID="management",Description="Xuất báo cáo quản lý công việc",NewValues=System.Text.Json.JsonSerializer.Serialize(new{Count=rows.Count,filter.DateBasis,filter.AsOf}),CreatedAt=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);return output.ToArray();
    }
}
