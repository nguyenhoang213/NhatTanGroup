using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollBatchService
{
    public async Task Release(string user,PayrollBatchCommand command,CancellationToken ct)
    {
        await Require(user,"Release",command.BranchId,ct);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var (batch,version)=await Current(command,ct);
        if(version.Status!=PayrollBatchStatus.Closed || batch.OfficialVersion!=version.Number) throw new PayrollFormulaException("Chỉ phát hành phiên bản chính thức đã chốt.");
        var rows=await db.PayrollEmployeeResults.Where(r=>r.BatchVersionId==version.Id).ToArrayAsync(ct);
        if(rows.Length==0 || rows.Any(r=>r.Error!=null)) throw new PayrollFormulaException("Phiên bản lương chưa đủ dữ liệu.");
        var ids=rows.Select(r=>r.EmployeeId).ToArray();
        var old=await db.PayrollPayslips.Where(p=>p.Result.BatchVersion.BatchId==batch.Id && ids.Contains(p.Result.EmployeeId)).Include(p=>p.Result).ToListAsync(ct);
        var users=await db.Users.AsNoTracking().Where(u=>u.EmployeeID!=null && ids.Contains(u.EmployeeID.Value)).Select(u=>new{u.Id,u.EmployeeID}).ToArrayAsync(ct);
        var added=new List<(PayrollEmployeeResult Result,PayrollPayslip Slip)>();
        foreach(var row in rows)
        {
            if(old.Any(p=>p.ResultId==row.Id)) continue;
            foreach(var previous in old.Where(p=>p.Result.EmployeeId==row.EmployeeId)) previous.IsSuperseded=true;
            var slip=new PayrollPayslip{ResultId=row.Id,ReleasedBy=user,ReleasedAt=Now};db.PayrollPayslips.Add(slip);
            added.Add((row,slip));
        }
        await db.SaveChangesAsync(ct);
        foreach(var (row,slip) in added)
            foreach(var recipient in users.Where(u=>u.EmployeeID==row.EmployeeId))
                db.Notifications.Add(new(){UserId=recipient.Id,Category=NotificationCategory.Payroll,Target=NotificationTarget.PersonalPayslip,ReferenceId=checked((int)slip.Id),
                    EventKey=$"PayrollPayslip:{slip.Id}:Released",Title="Phiếu lương đã được phát hành",Message="Vui lòng đăng nhập để xem phiếu lương của bạn.",SentAtUtc=DateTime.UtcNow,PushEligible=true});
        batch.UpdatedAt=Now;Audit(user,batch,"Release",null,new{version.Number,Count=rows.Length});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    private async Task<int> OwnEmployee(string user,string action,CancellationToken ct)
    {
        if(!await permissions.AllowsAsync(user,"PersonalPayroll.View",ct:ct) || !await permissions.AllowsAsync(user,"PersonalPayroll."+action,ct:ct)) throw new UnauthorizedAccessException();
        return await db.Users.AsNoTracking().Where(u=>u.Id==user).Select(u=>u.EmployeeID).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
    }
    public async Task<PayrollMyPayslips> MyPayslips(string user,int year,CancellationToken ct)
    {
        var employee=await OwnEmployee(user,"View",ct);if(year is <1901 or >9997) throw new PayrollFormulaException("Năm không hợp lệ.");
        var slips=await db.PayrollPayslips.AsNoTracking().Where(p=>p.Result.EmployeeId==employee && p.Result.BatchVersion.Batch.Month.Year==year)
            .Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).ThenInclude(b=>b.Branch).OrderByDescending(p=>p.Result.BatchVersion.Batch.Month).ThenByDescending(p=>p.ReleasedAt).ToArrayAsync(ct);
        return new(year,slips);
    }
    public async Task<PayrollPayslipDetail> OwnPayslip(string user,long id,string action,CancellationToken ct)
    {
        var employee=await OwnEmployee(user,action,ct);
        var slip=await db.PayrollPayslips.AsNoTracking().Where(p=>p.Id==id && p.Result.EmployeeId==employee)
            .Include(p=>p.Result).ThenInclude(r=>r.Values.Where(v=>v.ShowOnPayslip || v.Group==PayrollValueGroup.Deduction || v.Source==PayrollValueSource.System || v.Code=="LUONG_THEO_CONG"))
            .Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).ThenInclude(b=>b.Branch).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
        var paid=await db.PayrollPayments.AsNoTracking().Where(p=>p.Result.BatchVersion.BatchId==slip.Result.BatchVersion.BatchId && p.Result.EmployeeId==employee && p.Status==PayrollPaymentStatus.Recorded).SumAsync(p=>(decimal?)p.Amount,ct)??0m;
        var inquiries=await db.PayrollPayslipInquiries.AsNoTracking().Where(i=>i.PayslipId==slip.Id).OrderByDescending(i=>i.CreatedAt).ToArrayAsync(ct);
        return new(slip,paid,inquiries);
    }
    public async Task<byte[]> PayslipPdf(string user,long id,PayrollPayslipPdf renderer,CancellationToken ct)
    {
        var detail=await OwnPayslip(user,id,"Download",ct);var bytes=renderer.Create(detail);
        Audit(user,detail.Payslip.Result.BatchVersion.Batch,"PayslipPdf",null,new{employeeId=detail.Payslip.Result.EmployeeId,Payslip=id});await db.SaveChangesAsync(ct);return bytes;
    }
    public async Task Acknowledge(string user,long id,CancellationToken ct)
    {
        var employee=await OwnEmployee(user,"Acknowledge",ct);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var slip=await db.PayrollPayslips.Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).SingleOrDefaultAsync(p=>p.Id==id && p.Result.EmployeeId==employee,ct)??throw new UnauthorizedAccessException();
        if(slip.AcknowledgedAt is null){slip.AcknowledgedAt=Now;Audit(user,slip.Result.BatchVersion.Batch,"Acknowledge",null,new{employeeId=employee,Payslip=id});await db.SaveChangesAsync(ct);}
        await tx.CommitAsync(ct);
    }
    public async Task Ask(string user,PayrollPayslipInquiryForm form,CancellationToken ct)
    {
        var employee=await OwnEmployee(user,"Inquiry",ct);
        if(form.RequestId==Guid.Empty || string.IsNullOrWhiteSpace(form.Question) || form.Question.Length>2000) throw new PayrollFormulaException("Nội dung giải trình bắt buộc, tối đa 2.000 ký tự.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var slip=await db.PayrollPayslips.Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).SingleOrDefaultAsync(p=>p.Id==form.PayslipId && p.Result.EmployeeId==employee,ct)??throw new UnauthorizedAccessException();
        var replay=await db.PayrollPayslipInquiries.SingleOrDefaultAsync(i=>i.PayslipId==slip.Id && i.RequestId==form.RequestId,ct);
        if(replay is not null){if(replay.Question!=form.Question.Trim()||replay.CreatedBy!=user)throw new PayrollFormulaException("Mã thao tác đã dùng cho nội dung khác.");await tx.CommitAsync(ct);return;}
        db.PayrollPayslipInquiries.Add(new(){PayslipId=slip.Id,RequestId=form.RequestId,Question=form.Question.Trim(),CreatedBy=user,CreatedAt=Now});
        Audit(user,slip.Result.BatchVersion.Batch,"PayslipInquiry",null,new{employeeId=employee,form.PayslipId,form.Question});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public async Task<PayrollPaymentPage> PaymentPage(string user,DateOnly month,int? branchId,CancellationToken ct)
    {
        var branches=await db.Branches.AsNoTracking().Select(b=>b.BranchId).ToArrayAsync(ct);var allowed=new List<int>();
        foreach(var branch in branches)if(await CanBranch(user,"View",branch,ct)&&await CanBranch(user,"Payments",branch,ct))allowed.Add(branch);
        if(allowed.Count==0 || branchId.HasValue&&!allowed.Contains(branchId.Value))throw new UnauthorizedAccessException();
        var results=await PayrollBatchQueries.PaymentResults(db.PayrollEmployeeResults.AsNoTracking(),month,allowed.ToArray(),branchId)
            .Include(r=>r.BatchVersion).ThenInclude(v=>v.Batch).ThenInclude(b=>b.Branch).OrderBy(r=>r.EmployeeCode).ToArrayAsync(ct);
        var batchIds=results.Select(r=>r.BatchVersion.BatchId).Distinct().ToArray();
        var payments=await db.PayrollPayments.AsNoTracking().Where(p=>batchIds.Contains(p.Result.BatchVersion.BatchId)).Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).OrderByDescending(p=>p.CreatedAt).ToArrayAsync(ct);
        var ledgers=payments.ToLookup(p=>(p.Result.EmployeeId,p.Result.BatchVersion.BatchId));
        return new(month,results.Select(r=>{var ledger=ledgers[(r.EmployeeId,r.BatchVersion.BatchId)].ToArray();return new PayrollPaymentRow(r,ledger.Where(p=>p.Status==PayrollPaymentStatus.Recorded).Sum(p=>p.Amount),ledger);}).ToArray());
    }
    public async Task<long> Pay(string user,PayrollPaymentForm form,CancellationToken ct)
    {
        if(form.RequestId==Guid.Empty || form.Amount<=0 || form.Amount>PayrollFormulaEngine.MaxValue || decimal.Round(form.Amount,12)!=form.Amount || form.PaidOn==default || form.PaidOn>PayrollSetupService.Today || !Enum.IsDefined(form.Method)||!Enum.IsDefined(form.Status)) throw new PayrollFormulaException("Số tiền, ngày thanh toán hoặc phương thức không hợp lệ.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var result=await db.PayrollEmployeeResults.Include(r=>r.BatchVersion).ThenInclude(v=>v.Batch).SingleOrDefaultAsync(r=>r.Id==form.ResultId,ct)??throw new UnauthorizedAccessException();
        var batch=result.BatchVersion.Batch;await Require(user,"Payments",batch.BranchId,ct);await Lock(batch.BranchId,batch.Month,ct);
        var code=string.IsNullOrWhiteSpace(form.TransactionCode)?null:form.TransactionCode.Trim();
        var replay=await db.PayrollPayments.SingleOrDefaultAsync(p=>p.RequestId==form.RequestId,ct);
        if(replay is not null)
        {if(replay.ResultId!=form.ResultId||replay.Amount!=form.Amount||replay.PaidOn!=form.PaidOn||replay.Method!=form.Method||replay.Status!=form.Status||replay.TransactionCode!=code||replay.Note!=form.Note||replay.CreatedBy!=user||replay.ReconcilesPaymentId!=form.ReconcilesPaymentId)throw new PayrollFormulaException("Mã thao tác đã dùng cho giao dịch khác.");await tx.CommitAsync(ct);return replay.Id;}
        if(result.BatchVersion.Status!=PayrollBatchStatus.Closed || batch.OfficialVersion!=result.BatchVersion.Number || result.Error!=null)throw new PayrollFormulaException("Chỉ ghi thanh toán theo phiên bản lương chính thức hiện tại.");
        if(form.Method==PayrollPaymentMethod.BankTransfer && code is null)throw new PayrollFormulaException("Chuyển khoản cần mã giao dịch thực tế; xuất file chuyển khoản chưa phải thanh toán.");
        if(form.Status==PayrollPaymentStatus.Recorded && code is not null && await db.PayrollPayments.AnyAsync(p=>p.Result.BatchVersion.BatchId==batch.Id && p.Result.EmployeeId==result.EmployeeId && p.TransactionCode==code && p.Status==PayrollPaymentStatus.Recorded,ct))throw new PayrollFormulaException("Mã giao dịch đã ghi cho nhân viên trong kỳ này.");
        if(form.ReconcilesPaymentId.HasValue)
        {
            var old=await db.PayrollPayments.AsNoTracking().Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).SingleOrDefaultAsync(p=>p.Id==form.ReconcilesPaymentId,ct);
            if(old is null||old.Status==PayrollPaymentStatus.Recorded||old.Result.EmployeeId!=result.EmployeeId||old.Result.BatchVersion.BatchId!=batch.Id||form.Status!=PayrollPaymentStatus.Recorded||string.IsNullOrWhiteSpace(form.Note))throw new PayrollFormulaException("Đối soát cần giao dịch lỗi/chờ đối soát của chính nhân viên, ghi nhận thành công và lý do.");
            if(await db.PayrollPayments.AnyAsync(p=>p.ReconcilesPaymentId==old.Id,ct))throw new PayrollFormulaException("Giao dịch đã được đối soát.");
        }
        var paid=await db.PayrollPayments.Where(p=>p.Result.BatchVersion.BatchId==batch.Id && p.Result.EmployeeId==result.EmployeeId && p.Status==PayrollPaymentStatus.Recorded).SumAsync(p=>(decimal?)p.Amount,ct)??0m;
        if(form.Status==PayrollPaymentStatus.Recorded && paid+form.Amount>result.Net)throw new PayrollFormulaException("Số tiền vượt số còn phải trả; cần đối soát chênh lệch, không tự thu hồi tiền.");
        var payment=new PayrollPayment{ResultId=result.Id,RequestId=form.RequestId,Amount=form.Amount,PaidOn=form.PaidOn,Method=form.Method,Status=form.Status,TransactionCode=code,Note=form.Note,CreatedBy=user,CreatedAt=Now,ReconcilesPaymentId=form.ReconcilesPaymentId};db.PayrollPayments.Add(payment);
        Audit(user,batch,"Payment",null,new{employeeId=result.EmployeeId,result.Id,form.Amount,form.PaidOn,form.Method,form.Status,code,form.Note});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return payment.Id;
    }

    private string ReceiptRoot=>Path.GetFullPath(Path.Combine((environment??throw new InvalidOperationException("Thiếu môi trường lưu chứng từ.")).ContentRootPath,"PrivateUploads","payroll-payments"));
    public async Task AttachReceipt(string user,long paymentId,IFormFile file,CancellationToken ct)
    {
        var extension=Path.GetExtension(file.FileName).ToLowerInvariant();
        if(file.Length is <1 or >5*1024*1024 || extension is not (".pdf" or ".png" or ".jpg" or ".jpeg"))throw new PayrollFormulaException("Chứng từ PDF/PNG/JPG tối đa 5 MB.");
        string? saved=null;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var payment=await db.PayrollPayments.Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).SingleOrDefaultAsync(p=>p.Id==paymentId,ct)??throw new UnauthorizedAccessException();
            await Require(user,"Payments",payment.Result.BatchVersion.Batch.BranchId,ct);if(payment.ReceiptFileName is not null)throw new PayrollFormulaException("Giao dịch đã có chứng từ; không ghi đè tệp cũ.");
            using var buffer=new MemoryStream();await file.CopyToAsync(buffer,ct);var data=buffer.ToArray();
            var valid=extension==".pdf"?data.AsSpan().StartsWith("%PDF-"u8):extension==".png"?data.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}):data.AsSpan().StartsWith(new byte[]{255,216,255});
            if(!valid||data.Length>5*1024*1024)throw new PayrollFormulaException("Nội dung chứng từ không khớp loại tệp.");
            Directory.CreateDirectory(ReceiptRoot);var name=Guid.NewGuid().ToString("N")+extension;saved=Path.Combine(ReceiptRoot,name);await File.WriteAllBytesAsync(saved,data,ct);
            payment.ReceiptFileName=name;payment.ReceiptOriginalName=Path.GetFileName(file.FileName);Audit(user,payment.Result.BatchVersion.Batch,"PaymentReceipt",null,new{payment.Id,payment.ReceiptOriginalName});
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);saved=null;
        }
        finally{if(saved is not null && File.Exists(saved))File.Delete(saved);}
    }
    public async Task<(string Path,string Name,string ContentType)> Receipt(string user,long id,CancellationToken ct)
    {
        var payment=await db.PayrollPayments.AsNoTracking().Include(p=>p.Result).ThenInclude(r=>r.BatchVersion).ThenInclude(v=>v.Batch).SingleOrDefaultAsync(p=>p.Id==id,ct)??throw new UnauthorizedAccessException();
        await Require(user,"Payments",payment.Result.BatchVersion.Batch.BranchId,ct);
        var name=payment.ReceiptFileName;if(name is null||Path.GetFileName(name)!=name)throw new PayrollFormulaException("Chưa có chứng từ hợp lệ.");
        var path=Path.GetFullPath(Path.Combine(ReceiptRoot,name));if(!path.StartsWith(ReceiptRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))throw new PayrollFormulaException("Không tìm thấy chứng từ.");
        return(path,payment.ReceiptOriginalName??name,Path.GetExtension(name)==".pdf"?"application/pdf":Path.GetExtension(name)==".png"?"image/png":"image/jpeg");
    }
}
