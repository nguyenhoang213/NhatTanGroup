using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollBatchService
{
    public async Task<PayrollPayslipInquiry[]> Inquiries(string user,int? branchId,CancellationToken ct)
    {
        var branches=await db.Branches.AsNoTracking().Select(b=>b.BranchId).ToArrayAsync(ct);var allowed=new List<int>();
        foreach(var branch in branches)if(await CanBranch(user,"View",branch,ct)&&await CanBranch(user,"Inquiries",branch,ct))allowed.Add(branch);
        if(allowed.Count==0||branchId.HasValue&&!allowed.Contains(branchId.Value))throw new UnauthorizedAccessException();
        return await db.PayrollPayslipInquiries.AsNoTracking().Where(i=>allowed.Contains(i.Payslip.Result.BatchVersion.Batch.BranchId)&&(!branchId.HasValue||i.Payslip.Result.BatchVersion.Batch.BranchId==branchId))
            .Include(i=>i.Payslip).ThenInclude(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).OrderBy(i=>i.RespondedAt!=null).ThenByDescending(i=>i.CreatedAt).Take(200).ToArrayAsync(ct);
    }
    public async Task Respond(string user,PayrollInquiryResponseForm form,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(form.Response)||form.Response.Length>2000)throw new PayrollFormulaException("Phản hồi bắt buộc, tối đa 2.000 ký tự.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var inquiry=await db.PayrollPayslipInquiries.Include(i=>i.Payslip).ThenInclude(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).SingleOrDefaultAsync(i=>i.Id==form.Id,ct)??throw new UnauthorizedAccessException();
        var batch=inquiry.Payslip.Result.BatchVersion.Batch;await Require(user,"Inquiries",batch.BranchId,ct);
        if(Convert.ToBase64String(inquiry.RowVersion)!=form.RowVersion)throw new DbUpdateConcurrencyException();
        if(inquiry.RespondedAt!=null)throw new PayrollFormulaException("Yêu cầu đã được phản hồi; không ghi đè lịch sử.");
        inquiry.Response=form.Response.Trim();inquiry.RespondedAt=Now;inquiry.RespondedBy=user;
        Audit(user,batch,"PayslipResponse",null,new{employeeId=inquiry.Payslip.Result.EmployeeId,inquiry.Id,inquiry.Response});
        db.Notifications.Add(new(){UserId=inquiry.CreatedBy,Category=NotificationCategory.Payroll,Target=NotificationTarget.PersonalPayslip,ReferenceId=checked((int)inquiry.PayslipId),EventKey=$"PayrollInquiry:{inquiry.Id}:Responded",Title="Yêu cầu giải trình lương đã có phản hồi",Message="Vui lòng đăng nhập để xem phản hồi của HCNS.",SentAtUtc=DateTime.UtcNow,PushEligible=true});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<byte[]> PaymentExport(string user,DateOnly month,int? branchId,CancellationToken ct)
    {
        if(await Scope(user,"Export",ct) is null)throw new UnauthorizedAccessException();
        if(branchId.HasValue)await Require(user,"Export",branchId.Value,ct);
        var page=await PaymentPage(user,month,branchId,ct);
        foreach(var branch in page.Rows.Select(r=>r.Result.BatchVersion.Batch.BranchId).Distinct())await Require(user,"Export",branch,ct);
        var ids=page.Rows.Select(r=>r.Result.EmployeeId).ToArray();
        var banks=await db.EmployeeBankAccounts.AsNoTracking().Where(b=>ids.Contains(b.EmployeeID)&&b.IsActive&&b.IsPrimary).ToArrayAsync(ct);
        using var workbook=new ClosedXML.Excel.XLWorkbook();var sheet=workbook.AddWorksheet("ThanhToanLuong");
        string[] headers=["Chi nhánh","Mã nhân viên","Họ tên","Thực lĩnh","Đã trả","Còn phải trả","Trạng thái","Ngân hàng","Số tài khoản","Chủ tài khoản","Kiểm tra tài khoản"];
        for(var c=0;c<headers.Length;c++)sheet.Cell(1,c+1).Value=headers[c];var n=2;
        foreach(var row in page.Rows)
        {
            var options=banks.Where(b=>b.EmployeeID==row.Result.EmployeeId).ToArray();var bank=options.Length==1?options[0]:null;
            string[] cells=[row.Result.BatchVersion.Batch.Branch.BranchName,row.Result.EmployeeCode,row.Result.EmployeeName,row.Result.Net.ToString(System.Globalization.CultureInfo.InvariantCulture),row.Paid.ToString(System.Globalization.CultureInfo.InvariantCulture),row.Remaining.ToString(System.Globalization.CultureInfo.InvariantCulture),row.Status,bank?.BankName??"",bank?.AccountNumber??"",bank?.AccountHolder??"",options.Length==1?"Đối chiếu với ngân hàng trước khi chuyển":"Chưa xác định duy nhất tài khoản nhận lương"];
            for(var c=0;c<cells.Length;c++)sheet.Cell(n,c+1).Value=cells[c];n++;
        }
        sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);sheet.Columns().Width=24;
        var note=workbook.AddWorksheet("HuongDan");note.Cell(1,1).Value="Danh sách đối soát. Xuất file không thực hiện chuyển tiền và không tạo giao dịch thanh toán.";note.Column(1).Width=120;
        using var stream=new MemoryStream();workbook.SaveAs(stream);
        db.AuditLogs.Add(new(){UserID=user,EntityName="PayrollPaymentsExport",EntityID=month.ToString("yyyy-MM"),Action="Export",NewValues=Write(new{month,branchId,Count=page.Rows.Count}),CreatedAt=DateTime.UtcNow});await db.SaveChangesAsync(ct);return stream.ToArray();
    }
}
