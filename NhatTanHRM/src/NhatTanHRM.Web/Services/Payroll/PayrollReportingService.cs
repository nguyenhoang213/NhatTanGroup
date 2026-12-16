using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed class PayrollReportingService(ApplicationDbContext db,PermissionService permissions)
{
    internal async Task<IQueryable<PayrollEmployeeResult>> Results(string user,string permission,CancellationToken ct)
    {
        var scope=await permissions.GetScopeAsync(user,"Payroll."+permission,ct)??throw new UnauthorizedAccessException();
        return db.PayrollEmployeeResults.AsNoTracking().Where(r=>r.BatchVersion.Number==r.BatchVersion.Batch.OfficialVersion && r.BatchVersion.Status==PayrollBatchStatus.Closed && r.Error==null)
            .Where(scope.V2Scope!.Predicate<PayrollEmployeeResult>(r=>r.EmployeeId,r=>r.BatchVersion.Batch.BranchId,r=>r.DepartmentId));
    }
    public static (DateOnly From,DateOnly Until) Range(PayrollReportFilter filter)
    {
        var today=PayrollSetupService.Today;if(filter.Year==0)filter.Year=today.Year;if(filter.Month==0)filter.Month=today.Month;
        if(filter.Year is <1901 or >9997 || filter.Month is <1 or >12 || filter.Quarter is <1 or >4)throw new PayrollFormulaException("Kỳ báo cáo không hợp lệ.");
        return filter.Period switch
        {
            "month"=>(new(filter.Year,filter.Month,1),new DateOnly(filter.Year,filter.Month,1).AddMonths(1)),
            "quarter"=>(new(filter.Year,(filter.Quarter-1)*3+1,1),new DateOnly(filter.Year,(filter.Quarter-1)*3+1,1).AddMonths(3)),
            "year"=>(new(filter.Year,1,1),new DateOnly(filter.Year+1,1,1)),
            _=>throw new PayrollFormulaException("Chọn báo cáo tháng, quý hoặc năm.")
        };
    }
    private sealed record Ledger(long Id,long BatchId,int EmployeeId,decimal Amount,PayrollPaymentStatus Status,long? Reconciles);
    private async Task<PayrollReportRow[]> Rows(string user,PayrollReportFilter filter,CancellationToken ct)
    {
        var (from,until)=Range(filter);var query=(await Results(user,"Report",ct)).Where(r=>r.BatchVersion.Batch.Month>=from && r.BatchVersion.Batch.Month<until);
        if(filter.BranchId.HasValue)query=query.Where(r=>r.BatchVersion.Batch.BranchId==filter.BranchId);
        if(filter.DepartmentId.HasValue)query=query.Where(r=>r.DepartmentId==filter.DepartmentId);
        if(filter.PositionId.HasValue)query=query.Where(r=>r.PositionId==filter.PositionId);
        if(filter.EmployeeId.HasValue)query=query.Where(r=>r.EmployeeId==filter.EmployeeId);
        if(filter.TemplateId.HasValue)query=query.Where(r=>r.TemplateVersion!.TemplateId==filter.TemplateId);
        if(!string.IsNullOrWhiteSpace(filter.Component))query=query.Where(r=>r.Values.Any(v=>v.Code==filter.Component));
        var rows=await query.OrderBy(r=>r.BatchVersion.Batch.Month).ThenBy(r=>r.EmployeeCode).Select(r=>new PayrollReportRow(r.Id,r.BatchVersion.BatchId,r.BatchVersion.Batch.Month,r.BatchVersion.Batch.BranchId,r.BatchVersion.Batch.Branch.BranchName,r.EmployeeId,r.EmployeeCode,r.EmployeeName,r.DepartmentName,r.PositionName,r.TemplateVersion!.Name,r.TotalIncome,r.TotalDeductions,r.Net,0m,"",r.BatchVersion.Number)
        {MonthlySalary=r.SalaryVersion!.MonthlySalary,RequiredDays=r.SalaryVersion.RequiredDays,PaidDays=r.Values.Where(v=>v.Code=="CONG_HUONG_LUONG").Select(v=>(decimal?)v.Value).SingleOrDefault(),MissingDays=r.Values.Where(v=>v.Code=="CONG_THIEU").Select(v=>(decimal?)v.Value).SingleOrDefault(),ExcessDays=r.Values.Where(v=>v.Code=="CONG_VUOT").Select(v=>(decimal?)v.Value).SingleOrDefault()}).Take(5001).ToArrayAsync(ct);
        if(rows.Length>5000)throw new PayrollFormulaException("Báo cáo vượt 5.000 dòng; thu hẹp tháng/chi nhánh/nhân viên.");
        var ledger=await db.PayrollPayments.AsNoTracking().Where(p=>query.Any(r=>r.BatchVersion.BatchId==p.Result.BatchVersion.BatchId && r.EmployeeId==p.Result.EmployeeId))
            .Select(p=>new Ledger(p.Id,p.Result.BatchVersion.BatchId,p.Result.EmployeeId,p.Amount,p.Status,p.ReconcilesPaymentId)).ToArrayAsync(ct);
        var result=rows.Select(row=>
        {
            var payments=ledger.Where(p=>p.BatchId==row.BatchId && p.EmployeeId==row.EmployeeId).ToArray();var paid=payments.Where(p=>p.Status==PayrollPaymentStatus.Recorded).Sum(p=>p.Amount);
            var unresolved=payments.Where(p=>p.Status!=PayrollPaymentStatus.Recorded && payments.All(n=>n.Reconciles!=p.Id)).ToArray();
            var status=paid>row.Net||unresolved.Any(p=>p.Status==PayrollPaymentStatus.NeedsReconciliation)?"reconcile":paid>=row.Net?"paid":paid>0?"partial":unresolved.Any(p=>p.Status==PayrollPaymentStatus.Failed)?"failed":"unpaid";
            return row with{Paid=paid,PaymentStatus=status};
        });
        if(!string.IsNullOrEmpty(filter.PaymentStatus))
        {
            if(filter.PaymentStatus is not ("reconcile" or "paid" or "partial" or "failed" or "unpaid"))throw new PayrollFormulaException("Trạng thái thanh toán không hợp lệ.");
            result=result.Where(r=>r.PaymentStatus==filter.PaymentStatus);
        }
        return result.ToArray();
    }
    public static string PaymentName(string status)=>status switch{"paid"=>"Đã thanh toán","partial"=>"Thanh toán một phần","failed"=>"Thanh toán lỗi","reconcile"=>"Cần đối soát",_=>"Chưa thanh toán"};
    public async Task<PayrollReportOptions> Options(string user,PayrollReportFilter filter,CancellationToken ct)
    {
        var (from,until)=Range(filter);var query=await Results(user,"Report",ct);
        var items=await query.Where(r=>r.BatchVersion.Batch.Month>=from&&r.BatchVersion.Batch.Month<until).Select(r=>new{r.EmployeeId,r.EmployeeCode,r.EmployeeName,r.DepartmentId,r.DepartmentName,r.PositionId,r.PositionName,r.BatchVersion.Batch.BranchId,Branch=r.BatchVersion.Batch.Branch.BranchName,TemplateId=r.TemplateVersion!.TemplateId,Template=r.TemplateVersion.Name}).Take(20000).ToArrayAsync(ct);
        return new(items.DistinctBy(r=>r.BranchId).OrderBy(r=>r.Branch).Select(r=>new SalaryFilterOption(r.BranchId,r.Branch)).ToArray(),
            items.Where(r=>r.DepartmentId!=null).DistinctBy(r=>r.DepartmentId).OrderBy(r=>r.DepartmentName).Select(r=>new SalaryFilterOption(r.DepartmentId!.Value,r.DepartmentName??"Chưa có tên")).ToArray(),
            items.Where(r=>r.PositionId!=null).DistinctBy(r=>r.PositionId).OrderBy(r=>r.PositionName).Select(r=>new SalaryFilterOption(r.PositionId!.Value,r.PositionName??"Chưa có tên")).ToArray(),
            items.DistinctBy(r=>r.EmployeeId).OrderBy(r=>r.EmployeeCode).Select(r=>new SalaryFilterOption(r.EmployeeId,r.EmployeeCode+" — "+r.EmployeeName)).ToArray(),
            items.DistinctBy(r=>r.TemplateId).OrderBy(r=>r.Template).Select(r=>new PayrollTemplateOption(r.TemplateId,r.Template)).ToArray());
    }
    private async Task<PayrollComponentTotal[]> Components(long[] ids,CancellationToken ct)=>await db.PayrollEmployeeValues.AsNoTracking().Where(v=>ids.Contains(v.ResultId)&&(v.Group==PayrollValueGroup.Income||v.Group==PayrollValueGroup.Deduction))
        .GroupBy(v=>new{v.Code,v.Name,v.Group}).OrderBy(g=>g.Key.Group).ThenBy(g=>g.Key.Code).Select(g=>new PayrollComponentTotal(g.Key.Code,g.Key.Name,g.Key.Group,g.Sum(v=>v.Value))).ToArrayAsync(ct);
    public async Task<PayrollReportPage> Report(string user,PayrollReportFilter filter,CancellationToken ct)
    {
        var rows=await Rows(user,filter,ct);var page=Math.Clamp(filter.Page,1,Math.Max(1,(rows.Length+199)/200));var (from,until)=Range(filter);
        var components=await Components(rows.Select(r=>r.ResultId).ToArray(),ct);if(!string.IsNullOrWhiteSpace(filter.Component))components=components.Where(c=>c.Code==filter.Component).ToArray();
        return new(filter,from,until,rows.Skip((page-1)*200).Take(200).ToArray(),components,rows.Length,page,rows.Sum(r=>r.Income),rows.Sum(r=>r.Deductions),rows.Sum(r=>r.Net),rows.Sum(r=>r.Paid)){Options=await Options(user,filter,ct)};
    }
    public async Task<byte[]> Export(string user,PayrollReportFilter filter,CancellationToken ct)
    {
        var exportScope=await permissions.GetScopeAsync(user,"Payroll.Export",ct)??throw new UnauthorizedAccessException();
        var rows=await Rows(user,filter,ct);if(rows.Any(r=>!exportScope.Allows(null,r.BranchId,null,r.EmployeeId)&&exportScope.V2Scope?.Allows(new(r.EmployeeId,r.BranchId,null))!=true))
        {
            // Account scopes are shared across V2 permissions; reports still explicitly intersect export scope.
            var requested=rows.Select(r=>r.ResultId).ToArray();var permitted=(await Results(user,"Export",ct)).Select(r=>r.Id);var allowed=await permitted.Where(id=>requested.Contains(id)).ToArrayAsync(ct);rows=rows.Where(r=>allowed.Contains(r.ResultId)).ToArray();
        }
        using var workbook=new ClosedXML.Excel.XLWorkbook();var sheet=workbook.AddWorksheet("LuongChinhThuc");
        string[] headers=["Tháng","Chi nhánh","Mã NV","Họ tên","Phòng ban","Chức vụ","Mẫu","Phiên bản","Thu nhập","Khấu trừ","Thực lĩnh","Đã trả","Còn phải trả","Thanh toán","Lương tháng","Công yêu cầu","Công hưởng lương","Công thiếu","Công vượt"];
        for(var c=0;c<headers.Length;c++)sheet.Cell(1,c+1).Value=headers[c];var n=2;
        foreach(var row in rows)
        {
            string[] cells=[row.Month.ToString("MM/yyyy"),row.Branch,row.Code,row.Name,row.Department??"",row.Position??"",row.Template,row.Version.ToString(),row.Income.ToString(CultureInfo.InvariantCulture),row.Deductions.ToString(CultureInfo.InvariantCulture),row.Net.ToString(CultureInfo.InvariantCulture),row.Paid.ToString(CultureInfo.InvariantCulture),row.Remaining.ToString(CultureInfo.InvariantCulture),PaymentName(row.PaymentStatus),row.MonthlySalary.ToString(CultureInfo.InvariantCulture),row.RequiredDays.ToString(CultureInfo.InvariantCulture),row.PaidDays?.ToString(CultureInfo.InvariantCulture)??"Chưa có dữ liệu",row.MissingDays?.ToString(CultureInfo.InvariantCulture)??"Chưa có dữ liệu",row.ExcessDays?.ToString(CultureInfo.InvariantCulture)??"Chưa có dữ liệu"];
            for(var c=0;c<cells.Length;c++)sheet.Cell(n,c+1).Value=cells[c];n++;
        }
        sheet.Row(1).Style.Font.Bold=true;sheet.Columns().Width=22;sheet.SheetView.FreezeRows(1);
        var components=await Components(rows.Select(r=>r.ResultId).ToArray(),ct);var summary=workbook.AddWorksheet("ThanhPhan");summary.Cell(1,1).Value="Mã";summary.Cell(1,2).Value="Tên";summary.Cell(1,3).Value="Nhóm";summary.Cell(1,4).Value="Tổng";n=2;
        foreach(var c in components){summary.Cell(n,1).Value=c.Code;summary.Cell(n,2).Value=c.Name;summary.Cell(n,3).Value=PayrollDisplay.Group(c.Group);summary.Cell(n,4).Value=c.Amount.ToString(CultureInfo.InvariantCulture);n++;}summary.Columns().Width=26;
        var note=workbook.AddWorksheet("GhiChu");note.Cell(1,1).Value="Chỉ dùng phiên bản chính thức đã chốt; mỗi bảng lương chi nhánh/tháng được tính một lần. Xuất file không ghi nhận thanh toán.";note.Column(1).Width=120;
        using var stream=new MemoryStream();workbook.SaveAs(stream);db.AuditLogs.Add(new(){UserID=user,EntityName="PayrollReportExport",Action="Export",NewValues=System.Text.Json.JsonSerializer.Serialize(new{filter,Count=rows.Length}),CreatedAt=DateTime.UtcNow});await db.SaveChangesAsync(ct);return stream.ToArray();
    }
    public async Task<PayrollOverview> Overview(string user,DateOnly month,CancellationToken ct)
    {
        var query=await Results(user,"Overview",ct);var current=query.Where(r=>r.BatchVersion.Batch.Month==month);
        var totals=await current.GroupBy(_=>1).Select(g=>new{Income=g.Sum(r=>r.TotalIncome),Deductions=g.Sum(r=>r.TotalDeductions),Net=g.Sum(r=>r.Net),Employees=g.Count()}).SingleOrDefaultAsync(ct);
        var months=await query.Where(r=>r.BatchVersion.Batch.Month>=month.AddMonths(-11)&&r.BatchVersion.Batch.Month<=month).GroupBy(r=>r.BatchVersion.Batch.Month).OrderBy(g=>g.Key).Select(g=>new PayrollMonthTotal(g.Key,g.Sum(r=>r.TotalIncome),g.Sum(r=>r.TotalDeductions),g.Sum(r=>r.Net),g.Count())).ToArrayAsync(ct);
        var branches=await current.GroupBy(r=>new{r.BatchVersion.Batch.BranchId,r.BatchVersion.Batch.Branch.BranchName}).OrderBy(g=>g.Key.BranchId).Select(g=>new PayrollBranchTotal(g.Key.BranchId,g.Key.BranchName,g.Sum(r=>r.TotalIncome),g.Sum(r=>r.Net))).ToArrayAsync(ct);
        var paid=await db.PayrollPayments.AsNoTracking().Where(p=>p.Status==PayrollPaymentStatus.Recorded&&current.Any(r=>r.BatchVersion.BatchId==p.Result.BatchVersion.BatchId&&r.EmployeeId==p.Result.EmployeeId)).SumAsync(p=>(decimal?)p.Amount,ct)??0m;
        var scope=await permissions.GetScopeAsync(user,"Payroll.Overview",ct)??throw new UnauthorizedAccessException();
        var missing=await db.Employees.AsNoTracking().Where(scope.V2Scope!.Predicate<Employee>(e=>e.EmployeeID,e=>e.BranchID,e=>e.DepartmentID)).CountAsync(e=>!db.EmployeeSalaryVersions.Any(c=>c.EmployeeId==e.EmployeeID&&c.EffectiveFrom<=month&&(c.EffectiveUntil==null||c.EffectiveUntil>=month)),ct);
        var versions=db.PayrollBatchVersions.AsNoTracking().Where(v=>v.Number==v.Batch.LatestVersion && v.Batch.Month==month);
        if(scope.V2Scope!.Kind!=Models.AuthorizationV2.DataScopeV2.All)
        {var readable=db.PayrollEmployeeResults.Where(scope.V2Scope.Predicate<PayrollEmployeeResult>(r=>r.EmployeeId,r=>r.BatchVersion.Batch.BranchId,r=>r.DepartmentId));versions=versions.Where(v=>readable.Any(r=>r.BatchVersionId==v.Id));}
        var counts=await versions.GroupBy(v=>v.Status).Select(g=>new{Status=g.Key,Count=g.Count()}).ToArrayAsync(ct);
        var components=await db.PayrollEmployeeValues.AsNoTracking().Where(v=>current.Any(r=>r.Id==v.ResultId)&&(v.Group==PayrollValueGroup.Income||v.Group==PayrollValueGroup.Deduction)).GroupBy(v=>new{v.Code,v.Name,v.Group}).OrderBy(g=>g.Key.Code).Select(g=>new PayrollComponentTotal(g.Key.Code,g.Key.Name,g.Key.Group,g.Sum(v=>v.Value))).ToArrayAsync(ct);
        return new(month,totals?.Income??0m,totals?.Deductions??0m,totals?.Net??0m,paid,totals?.Employees??0,missing,counts.Where(c=>c.Status==PayrollBatchStatus.Draft).Sum(c=>c.Count),counts.Where(c=>c.Status is PayrollBatchStatus.PendingLevel1 or PayrollBatchStatus.PendingLevel2).Sum(c=>c.Count),counts.Where(c=>c.Status==PayrollBatchStatus.Closed).Sum(c=>c.Count),months,branches,components);
    }
}
