using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollBatchService
{
    private async Task ValidateOfficial(PayrollBatch batch, PayrollBatchVersion version, CancellationToken ct)
    {
        if (version.CalculatedAt is null || version.AttendanceVersionId is null) throw new PayrollFormulaException("Bảng lương chưa được tính đầy đủ.");
        var source = await db.AttendanceClosingVersions.AsNoTracking().Include(v => v.Period).SingleOrDefaultAsync(v => v.Id == version.AttendanceVersionId,ct);
        if (source is null || source.Status != AttendanceClosingStatus.Closed || source.Period.Status != AttendanceClosingStatus.Closed || source.Number != source.Period.OfficialVersion || source.Number != source.Period.LatestVersion || source.Period.SourceChanged || source.Period.Revision != version.AttendanceRevision ||
            await db.AttendanceClosingRefreshes.AnyAsync(r => r.PeriodId == source.PeriodId && r.CompletedAt == null,ct))
            throw new PayrollFormulaException("Phiên bản Chốt công đã thay đổi hoặc không còn hợp lệ. Thu hồi/trả lại và tính lại trước khi duyệt.");
        var rows = await db.PayrollEmployeeResults.AsNoTracking().Where(r => r.BatchVersionId == version.Id).ToArrayAsync(ct);
        if (rows.Length == 0 || rows.Any(r => r.Error != null || r.CalculatedAt is null || r.Net < 0 || r.SalaryVersionId is null)) throw new PayrollFormulaException("Còn nhân viên thiếu cấu hình, dữ liệu hoặc có lỗi tính lương.");
        var sourceIds = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.VersionId == source.Id).Select(r => r.EmployeeId).ToArrayAsync(ct);
        if (!sourceIds.Order().SequenceEqual(rows.Select(r => r.EmployeeId).Order())) throw new PayrollFormulaException("Danh sách nhân viên chưa khớp snapshot Chốt công.");
        var ids = rows.Select(r => r.EmployeeId).ToArray(); var monthEnd = batch.Month.AddMonths(1).AddDays(-1);
        var configs = await db.EmployeeSalaryVersions.AsNoTracking().Where(c => ids.Contains(c.EmployeeId) && c.EffectiveFrom <= monthEnd && (c.EffectiveUntil == null || c.EffectiveUntil >= batch.Month)).ToArrayAsync(ct);
        foreach (var row in rows)
        {
            var active = configs.Where(c => c.EmployeeId == row.EmployeeId).ToArray();
            if (active.Length != 1 || active[0].Id != row.SalaryVersionId || active[0].EffectiveFrom > batch.Month || active[0].EffectiveUntil < monthEnd || !active[0].RowVersion.SequenceEqual(row.SalarySourceToken ?? []))
                throw new PayrollFormulaException($"Cấu hình lương {row.EmployeeCode} đã thay đổi hoặc có nhiều khoảng hiệu lực; cần tính lại.");
        }
    }
    private async Task<int> Requester(string user,CancellationToken ct) => await db.Users.AsNoTracking().Where(u => u.Id == user && u.isActive && u.Employee != null && u.Employee.isActive && (u.LockoutEnd == null || u.LockoutEnd <= Now))
        .Select(u => u.EmployeeID).SingleOrDefaultAsync(ct) ?? throw new PayrollFormulaException("Người gửi cần tài khoản liên kết nhân viên đang hoạt động.");
    private async Task<ApprovalInstance> Instance(PayrollBatchVersion version,CancellationToken ct) => await db.ApprovalInstances.Include(i => i.Steps).ThenInclude(s => s.Approvers)
        .SingleAsync(i => i.PayrollBatchVersionId == version.Id,ct);

    private async Task Notify(PayrollBatch batch,PayrollBatchVersion version,string eventName,CancellationToken ct)
    {
        if (batch.Id > int.MaxValue) throw new PayrollFormulaException("Mã bảng lương vượt giới hạn liên kết thông báo.");
        var actors = await db.ApprovalInstances.AsNoTracking().Where(i => i.PayrollBatchVersionId == version.Id).Include(i => i.Steps).ThenInclude(s => s.Approvers).ToArrayAsync(ct);
        var requesters=actors.Select(i=>i.RequesterEmployeeId).ToArray();
        var requesterUsers=await db.Users.AsNoTracking().Where(u=>u.EmployeeID!=null && requesters.Contains(u.EmployeeID.Value)).Select(u=>u.Id).ToArrayAsync(ct);
        var users = actors.SelectMany(i => i.Steps.SelectMany(s => s.Approvers.Select(a => a.UserId))).Append(version.CreatedBy).Concat(requesterUsers).Distinct().ToArray();
        foreach (var user in users)
            if (await CanBranch(user,"View",batch.BranchId,ct)) db.Notifications.Add(new() { UserId = user,Category = NotificationCategory.Payroll,Target = NotificationTarget.PayrollBatch,
                ReferenceId = (int)batch.Id,EventKey = $"Payroll:{version.Id}:{eventName}:{Guid.NewGuid():N}",Title = "Bảng lương có cập nhật",Message = "Vui lòng đăng nhập để kiểm tra bảng lương trong phạm vi được phân công.",SentAtUtc = DateTime.UtcNow,PushEligible = true });
    }

    public async Task Submit(string user,PayrollBatchCommand command,CancellationToken ct)
    {
        await Require(user,"Submit",command.BranchId,ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var (batch,version) = await Current(command,ct); Editable(version);
        if (PayrollSetupService.Today < batch.Month.AddMonths(1)) throw new PayrollFormulaException("Chưa kết thúc tháng dương lịch.");
        await ValidateOfficial(batch,version,ct);
        if (!command.ManualAmountsConfirmed) throw new PayrollFormulaException("HCNS cần xác nhận các khoản thuế, bảo hiểm, thưởng, khấu trừ và cảnh báo trước khi gửi duyệt.");
        var actor = await Requester(user,ct);
        var instance = await workflow.CreateInstanceAsync(ApprovalRequestTypes.Payroll,actor,batch.BranchId,null,null,null,ct,payrollBatchVersionId:version.Id);
        foreach (var approver in instance.Steps.SelectMany(s => s.Approvers))
            if (!await CanBranch(approver.UserId,"View",batch.BranchId,ct) || !await CanBranch(approver.UserId,"Approve",batch.BranchId,ct)) throw new PayrollFormulaException("Người duyệt cần quyền xem/duyệt lương đúng chi nhánh.");
        version.Status = PayrollBatchStatus.PendingLevel1; version.ManualAmountsConfirmed = true; version.FrozenAt = Now; batch.UpdatedAt = Now;
        Audit(user,batch,"Submit",null,new { version.Number,version.AttendanceVersionId }); await db.SaveChangesAsync(ct);
        await Notify(batch,version,"Submit",ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task Decide(string user,PayrollBatchCommand command,bool approve,CancellationToken ct)
    {
        await Require(user,"Approve",command.BranchId,ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var (batch,version) = await Current(command,ct); var instance = await Instance(version,ct);
        if (approve) await ValidateOfficial(batch,version,ct);
        var complete = await workflow.AdvanceAsync(instance,user,approve,command.Reason,() =>
        { version.Status = PayrollBatchStatus.Closed; version.ClosedAt = Now; batch.OfficialVersion = version.Number; return Task.CompletedTask; },
            () => { version.Status = PayrollBatchStatus.Returned; return Task.CompletedTask; },ct);
        if (approve && !complete) version.Status = PayrollBatchStatus.PendingLevel2;
        batch.UpdatedAt = Now; Audit(user,batch,approve ? "Approve" : "Return",null,new { version.Number,version.Status },command.Reason);
        await db.SaveChangesAsync(ct); await Notify(batch,version,approve ? "Approve" : "Return",ct);
        if (!approve) await CloneDraft(user,batch,version,command.Reason ?? "Trả lại",ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task Withdraw(string user,PayrollBatchCommand command,CancellationToken ct)
    {
        await Require(user,"Withdraw",command.BranchId,ct);
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new PayrollFormulaException("Thu hồi phải có lý do.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var (batch,version) = await Current(command,ct); var instance = await Instance(version,ct);
        if (instance.Status != ApprovalInstanceStatus.Pending) throw new PayrollFormulaException("Phiên bản không còn chờ duyệt.");
        var actor = await Requester(user,ct);
        if (instance.CurrentStep == 1 ? instance.RequesterEmployeeId != actor : !instance.Steps.Any(s => s.StepOrder == 1 && s.ProcessedByUserId == user && s.Status == ApprovalStepStatus.Approved)) throw new UnauthorizedAccessException();
        foreach (var step in instance.Steps.Where(s => s.Status is ApprovalStepStatus.Pending or ApprovalStepStatus.Waiting)) { step.Status = ApprovalStepStatus.Skipped; step.CompletedAt = Now; }
        instance.Status = ApprovalInstanceStatus.Cancelled; instance.CompletedAt = Now; version.Status = PayrollBatchStatus.Returned;
        db.ApprovalActionLogs.Add(new() { Instance = instance,StepOrder = instance.CurrentStep,Action = "Withdraw",ActorUserId = user,ActorEmployeeId = actor,PreviousStatus = ApprovalInstanceStatus.Pending,NewStatus = ApprovalInstanceStatus.Cancelled,Note = command.Reason,CreatedAt = Now });
        Audit(user,batch,"Withdraw",null,new { version.Number,instance.CurrentStep },command.Reason);
        await db.SaveChangesAsync(ct); await Notify(batch,version,"Withdraw",ct); await CloneDraft(user,batch,version,command.Reason,ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task Reopen(string user,PayrollBatchCommand command,CancellationToken ct)
    {
        await Require(user,"Reopen",command.BranchId,ct);
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new PayrollFormulaException("Mở lại phải có lý do.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var (batch,version) = await Current(command,ct);
        if (version.Status != PayrollBatchStatus.Closed) throw new PayrollFormulaException("Chỉ được mở lại phiên bản đã chốt.");
        await CloneDraft(user,batch,version,command.Reason,ct);
        Audit(user,batch,"Reopen",new { version.Number },new { batch.LatestVersion },command.Reason); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task CloneDraft(string user,PayrollBatch batch,PayrollBatchVersion original,string reason,CancellationToken ct)
    {
        var draft = new PayrollBatchVersion { BatchId = batch.Id,Number = batch.LatestVersion+1,Status = PayrollBatchStatus.Draft,CreatedBy = user,CreatedAt = Now,Reason = reason,
            AttendanceVersionId = original.AttendanceVersionId,AttendanceRevision = original.AttendanceRevision };
        db.PayrollBatchVersions.Add(draft); await db.SaveChangesAsync(ct);
        var manual = await db.PayrollManualInputs.AsNoTracking().Where(m => m.BatchVersionId == original.Id).ToArrayAsync(ct);
        foreach (var m in manual) db.PayrollManualInputs.Add(new() { BatchVersionId = draft.Id,EmployeeId = m.EmployeeId,Code = m.Code,Value = m.Value,Note = m.Note,UpdatedBy = user,UpdatedAt = Now });
        batch.LatestVersion = draft.Number; batch.UpdatedAt = Now;
        // Keep the sealed result rows intact. A new calculation must use the current official closing source.
    }
}
