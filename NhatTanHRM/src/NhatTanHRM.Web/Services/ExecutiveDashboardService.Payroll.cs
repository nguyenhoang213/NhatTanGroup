using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;
namespace NhatTanHRM.Services;

public sealed partial class ExecutiveDashboardService
{
    private async Task<IQueryable<PayrollEmployeeResult>> SalaryResults(string user,ExecutiveFilter f,bool official,CancellationToken ct)
    {
        var source=official?await payrollReporting.Results(user,"Report",ct):db.PayrollEmployeeResults.AsNoTracking();
        var q=Apply(source,await Scopes(user,"payroll","Payroll.Report",ct),r=>r.EmployeeId,r=>r.BatchVersion.Batch.BranchId,r=>r.DepartmentId)
            .Where(r=>(f.BranchId==null||r.BatchVersion.Batch.BranchId==f.BranchId)&&(f.DepartmentId==null||r.DepartmentId==f.DepartmentId));
        return q.Where(r=>r.Error==null&&r.CalculatedAt!=null&&(official?r.BatchVersion.Status==PayrollBatchStatus.Closed&&r.BatchVersion.Number==r.BatchVersion.Batch.OfficialVersion:r.BatchVersion.Number==r.BatchVersion.Batch.LatestVersion));
    }
    private async Task<ExecutiveBlock> Payroll(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var block=New("payroll",f);var latest=await SalaryResults(user,f,false,ct);var official=await SalaryResults(user,f,true,ct);
        var first=Month(f.From!.Value);var last=Month(f.To!.Value);var current=latest.Where(r=>r.BatchVersion.Batch.Month>=first&&r.BatchVersion.Batch.Month<=last);
        var income=await current.SumAsync(r=>(decimal?)r.TotalIncome,ct);var count=await current.CountAsync(ct);
        block.Metrics.Add(new("payroll","Quỹ lương dự kiến",count==0?null:income,"VNĐ","Tổng thu nhập từ kết quả đã tính hợp lệ của phiên bản mới nhất trong kỳ. Không tự lấy lương tháng thay bảng lương và không tự tính lại."));
        var months=Enumerable.Range(0,6).Select(i=>last.AddMonths(i-5)).ToArray();var earliest=months[0];
        var history=await official.Where(r=>r.BatchVersion.Batch.Month>=earliest&&r.BatchVersion.Batch.Month<=last).GroupBy(r=>r.BatchVersion.Batch.Month)
            .Select(g=>new{Month=g.Key,Income=g.Sum(r=>r.TotalIncome),Deductions=g.Sum(r=>r.TotalDeductions)}).ToArrayAsync(ct);
        block.Charts.Add(new("payroll-history","Quỹ lương chính thức 6 tháng","line",months.Select(m=>m.ToString("MM/yyyy")).ToArray(),
            [new("Thu nhập",months.Select(m=>(decimal?)history.SingleOrDefault(h=>h.Month==m)?.Income).ToArray()),
             new("Khấu trừ",months.Select(m=>(decimal?)history.SingleOrDefault(h=>h.Month==m)?.Deductions).ToArray())],"Theo bảng lương chính thức đã chốt; tháng chưa chốt để trống."));
        var branches=await current.GroupBy(r=>new{Id=r.BatchVersion.Batch.BranchId,Name=r.BatchVersion.Batch.Branch.BranchName}).Select(g=>new{g.Key.Id,g.Key.Name,Income=g.Sum(r=>r.TotalIncome)}).OrderBy(g=>g.Id).ToArrayAsync(ct);
        block.Branches.AddRange(branches.Select(b=>new ExecutiveBranchFacts(b.Id){Payroll=b.Income}));
        block.Charts.Add(Chart("payroll-branches","Chi phí lương dự kiến giữa cơ sở","bar",branches.Select(b=>b.Name),"VNĐ",branches.Select(b=>(decimal?)b.Income)));
        var components=await db.PayrollEmployeeValues.AsNoTracking().Where(v=>current.Any(r=>r.Id==v.ResultId)&&(v.Group==PayrollValueGroup.Income||v.Group==PayrollValueGroup.Deduction))
            .GroupBy(v=>new{v.Code,v.Name,v.Group}).Select(g=>new{g.Key.Code,g.Key.Name,g.Key.Group,Value=g.Sum(v=>v.Value)}).OrderBy(g=>g.Code).ToArrayAsync(ct);
        block.Items.AddRange(components.Select(c=>new ExecutiveItem(c.Name,$"{c.Code} · {PayrollDisplay.Group(c.Group)}",null,null,c.Value)));
        block.Items.Insert(0,new("Tổng khấu trừ dự kiến",count==0?"Chưa có kết quả lương đã tính.":"VNĐ · theo bảng lương trong kỳ",null,null,count==0?null:await current.SumAsync(r=>(decimal?)r.TotalDeductions,ct)));
        block.Items.Add(new("Tổng thưởng và tăng ca","Chưa có dữ liệu phân loại riêng để tổng hợp chính xác."));
        block.Notes.Add($"{count} kết quả nhân viên/kỳ đã tính hợp lệ. Thiếu kết quả không tự xem là lương bằng 0; kỳ có lỗi/chưa tính không được cộng vào dự kiến.");
        block.Notes.Add("Chưa tách riêng được tổng thưởng và tăng ca. Các khoản hiện có được hiển thị theo danh mục và kết quả lương đã tính.");
        block.Notes.Add("Phòng ban theo snapshot của kết quả lương. Tổng khấu trừ lấy kết quả hiện có; không tính lại thuế, bảo hiểm hoặc tăng ca.");return block;
    }
}
