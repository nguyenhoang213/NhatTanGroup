using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollBatchService(ApplicationDbContext db, PermissionService permissions,
    PayrollCalculationService calculator, ApprovalWorkflowService workflow, IWebHostEnvironment? environment = null, Microsoft.AspNetCore.DataProtection.IDataProtectionProvider? protection = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;
    private readonly Dictionary<string, PermissionScopeSnapshot?> scopes = new();
    public static string StatusName(PayrollBatchStatus status) => status switch
    { PayrollBatchStatus.PendingLevel1 => "Chờ duyệt cấp 1", PayrollBatchStatus.PendingLevel2 => "Chờ duyệt cấp 2", PayrollBatchStatus.Returned => "Trả lại", PayrollBatchStatus.Closed => "Đã chốt lương", _ => "Đang tính lương" };
    private async Task<PermissionScopeSnapshot?> Scope(string user, string action, CancellationToken ct)
    {
        var key = user + ":" + action;
        if (!scopes.TryGetValue(key, out var scope)) scopes[key] = scope = await permissions.GetScopeAsync(user, "Payroll." + action, ct);
        return scope;
    }
    private async Task<bool> CanBranch(string user, string action, int branch, CancellationToken ct)
    {
        var scope = await Scope(user, action, ct);
        return scope?.V2Scope is { Kind: DataScopeV2.All or DataScopeV2.OwnBranch or DataScopeV2.CustomBranches } && scope.Allows(null, branch, null);
    }
    private async Task Require(string user, string action, int branch, CancellationToken ct)
    {
        if (!await CanBranch(user, "View", branch, ct) || !await CanBranch(user, action, branch, ct)) throw new UnauthorizedAccessException();
    }
    private static DateOnly Selected(PayrollBatchCommand command) => AttendanceClosingService.Month(command.Year, command.Month);
    private void Audit(string user, PayrollBatch batch, string action, object? before, object? after, string? reason = null) => db.AuditLogs.Add(new()
    { UserID = user, EntityName = nameof(PayrollBatch), EntityID = batch.Id.ToString(), Action = action, OldValues = before is null ? null : Write(before), NewValues = after is null ? null : Write(after), Description = reason, CreatedAt = DateTime.UtcNow });

    private async Task Lock(int branch, DateOnly month, CancellationToken ct)
    {
        var key = $"payroll:{branch}:{month:yyyy-MM}";
        await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={key}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51030, 'Bảng lương đang được xử lý.', 1;", ct);
    }
    private async Task<(PayrollBatch Batch, PayrollBatchVersion Version)> Current(PayrollBatchCommand command, CancellationToken ct)
    {
        var month = Selected(command); await Lock(command.BranchId, month, ct);
        var batch = await db.PayrollBatches.SingleOrDefaultAsync(b => b.BranchId == command.BranchId && b.Month == month, ct)
            ?? throw new PayrollFormulaException("Chưa khởi tạo bảng lương.");
        if (Convert.ToBase64String(batch.RowVersion) != command.RowVersion) throw new DbUpdateConcurrencyException();
        return (batch, await db.PayrollBatchVersions.SingleAsync(v => v.BatchId == batch.Id && v.Number == batch.LatestVersion, ct));
    }
    private static void Editable(PayrollBatchVersion version)
    {
        if (version.Status != PayrollBatchStatus.Draft || version.FrozenAt is not null) throw new PayrollFormulaException("Phiên bản đang duyệt hoặc đã khóa; không được thay đổi.");
    }

    public async Task Initialize(string user, PayrollBatchCommand command, CancellationToken ct)
    {
        var month = Selected(command); await Require(user, "Create", command.BranchId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct); await Lock(command.BranchId, month, ct);
        if (await db.PayrollBatches.AnyAsync(b => b.BranchId == command.BranchId && b.Month == month, ct)) { await tx.CommitAsync(ct); return; }
        if (!await db.Branches.AnyAsync(b => b.BranchId == command.BranchId, ct)) throw new UnauthorizedAccessException();
        var batch = new PayrollBatch { BranchId = command.BranchId, Month = month, LatestVersion = 1, UpdatedAt = Now };
        db.PayrollBatches.Add(batch); db.PayrollBatchVersions.Add(new() { Batch = batch, Number = 1, Status = PayrollBatchStatus.Draft, CreatedBy = user, CreatedAt = Now });
        await db.SaveChangesAsync(ct); Audit(user, batch, "Create", null, new { month, batch.BranchId }); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task<PayrollBatchPage> Page(string user, DateOnly month, int? branchId, CancellationToken ct)
    {
        var branches = await db.Branches.AsNoTracking().InDisplayOrder().Select(b => new { b.BranchId,b.BranchName }).ToArrayAsync(ct);
        var allowed = new List<int>(); foreach (var b in branches) if (await CanBranch(user, "View", b.BranchId, ct)) allowed.Add(b.BranchId);
        if (branchId.HasValue && !allowed.Contains(branchId.Value) || allowed.Count == 0) throw new UnauthorizedAccessException();
        if (branchId.HasValue) allowed = [branchId.Value];
        var batches = await db.PayrollBatches.AsNoTracking().Where(b => b.Month == month && allowed.Contains(b.BranchId)).ToArrayAsync(ct);
        var batchIds = batches.Select(b => b.Id).ToArray();
        var versions = await db.PayrollBatchVersions.AsNoTracking().Where(v => batchIds.Contains(v.BatchId) && v.Number == v.Batch.LatestVersion).ToArrayAsync(ct);
        var versionIds = versions.Select(v => v.Id).ToArray();
        var instances=await db.ApprovalInstances.AsNoTracking().Where(i=>i.PayrollBatchVersionId!=null && versionIds.Contains(i.PayrollBatchVersionId.Value)).Include(i=>i.Steps).ThenInclude(s=>s.Approvers).ToArrayAsync(ct);
        var actorEmployee=await db.Users.AsNoTracking().Where(u=>u.Id==user).Select(u=>u.EmployeeID).SingleOrDefaultAsync(ct);
        var results = await PayrollBatchQueries.Grid(db.PayrollEmployeeResults.Where(r=>versionIds.Contains(r.BatchVersionId))).ToArrayAsync(ct);
        var templateIds = results.Where(r => r.TemplateVersionId.HasValue).Select(r => r.TemplateVersionId!.Value).Distinct().ToArray();
        var components = await db.PayrollTemplateComponents.AsNoTracking().Where(c => templateIds.Contains(c.TemplateVersionId) && c.ShowInTable).ToArrayAsync(ct);
        var manual = await db.PayrollManualInputs.AsNoTracking().Where(m => versionIds.Contains(m.BatchVersionId)).ToArrayAsync(ct);
        foreach (var row in results)
            foreach (var entry in manual.Where(m => m.BatchVersionId==row.BatchVersionId && m.EmployeeId==row.EmployeeId && row.Values.All(v=>v.Code!=m.Code)))
            {
                var c=components.SingleOrDefault(c=>c.TemplateVersionId==row.TemplateVersionId && c.Code==entry.Code);
                if(c is not null) row.Values.Add(new(){Code=c.Code,Name=c.DisplayName,Source=c.Source,Group=c.Group,Value=entry.Value,ShowInTable=true,SortOrder=c.SortOrder});
            }
        var sources = await db.AttendanceClosingPeriods.AsNoTracking().Where(p => p.Month == month && allowed.Contains(p.BranchId)).ToArrayAsync(ct);
        var pending = await db.AttendanceClosingRefreshes.AsNoTracking().Where(r => r.CompletedAt == null && r.Period.Month == month && allowed.Contains(r.Period.BranchId)).Select(r => r.PeriodId).Distinct().ToArrayAsync(ct);
        var groups = new List<PayrollBatchBranch>();
        foreach (var branch in branches.Where(b => allowed.Contains(b.BranchId)))
        {
            var batch = batches.SingleOrDefault(b => b.BranchId == branch.BranchId); var version = versions.SingleOrDefault(v => v.BatchId == batch?.Id);
            var source = sources.SingleOrDefault(s => s.BranchId == branch.BranchId);
            var warning = source is null || source.Status != AttendanceClosingStatus.Closed || source.SourceChanged || pending.Contains(source.Id)
                ? "Chốt công chưa hợp lệ hoặc cần cập nhật nguồn." : version?.AttendanceRevision.HasValue == true && version.AttendanceRevision != source.Revision ? "Dữ liệu Chốt công đã thay đổi; cần tính lại hoặc mở lại theo quyền." : null;
            var actions = new HashSet<string>(); foreach (var action in new[] { "Create","Calculate","ManualIncome","ManualDeduction","Submit","Approve","Withdraw","Reopen","Release","Export","Import","Payments","Report" })
                if (await CanBranch(user, action, branch.BranchId, ct)) actions.Add(action);
            var instance=instances.SingleOrDefault(i=>i.PayrollBatchVersionId==version?.Id);
            if(instance is {Status:ApprovalInstanceStatus.Pending})
            {
                var current=instance.Steps.Single(s=>s.StepOrder==instance.CurrentStep);
                if(actions.Contains("Approve") && actorEmployee!=instance.RequesterEmployeeId && current.Approvers.Any(a=>a.UserId==user) && !(instance.CurrentStep==2 && instance.Steps.Any(s=>s.StepOrder==1 && s.ProcessedByUserId==user))) actions.Add("Decide");
                if(actions.Contains("Withdraw") && (instance.CurrentStep==1 && actorEmployee==instance.RequesterEmployeeId || instance.CurrentStep==2 && instance.Steps.Any(s=>s.StepOrder==1 && s.ProcessedByUserId==user))) actions.Add("WithdrawSelf");
            }
            var people=results.Where(r => r.BatchVersionId == version?.Id).ToArray();var peopleTemplates=people.Select(r=>r.TemplateVersionId).ToArray();
            groups.Add(new(branch.BranchId, branch.BranchName, batch, version, people, actions, warning)
            {Columns=components.Where(c=>peopleTemplates.Contains(c.TemplateVersionId)).GroupBy(c=>c.Code).Select(g=>new PayrollGridColumn(g.Key,g.First().DisplayName,g.First().Group,g.First().Source,g.Select(c=>c.TemplateVersionId).ToHashSet(),g.Min(c=>c.SortOrder)){Sources=g.ToDictionary(c=>c.TemplateVersionId,c=>c.Source)}).OrderBy(c=>c.SortOrder).ThenBy(c=>c.Code).ToArray()});
        }
        return new(month, groups);
    }

    public async Task Calculate(string user, PayrollBatchCommand command, CancellationToken ct)
    {
        await Require(user, "Calculate", command.BranchId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var (batch, version) = await Current(command, ct); Editable(version);
        await CalculateCore(user, batch, version, command.EmployeeIds, ct);
        Audit(user, batch, "Calculate", null, new { version.Number, command.EmployeeIds }); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task CalculateCore(string user, PayrollBatch batch, PayrollBatchVersion version, int[] selected, CancellationToken ct)
    {
        var period = await db.AttendanceClosingPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.BranchId == batch.BranchId && p.Month == batch.Month, ct)
            ?? throw new PayrollFormulaException("Chưa có Chốt công; không tạo dữ liệu công thay thế.");
        var sourceVersion = await db.AttendanceClosingVersions.AsNoTracking().SingleOrDefaultAsync(v => v.PeriodId == period.Id && v.Number == period.OfficialVersion, ct)
            ?? throw new PayrollFormulaException("Chốt công chưa có phiên bản chính thức.");
        var approval = await db.ApprovalInstances.AsNoTracking().Include(i => i.Steps).SingleOrDefaultAsync(i => i.AttendanceClosingVersionId == sourceVersion.Id, ct)
            ?? throw new PayrollFormulaException("Chốt công chưa được duyệt.");
        var pending = await db.AttendanceClosingRefreshes.AnyAsync(r => r.PeriodId == period.Id && r.CompletedAt == null, ct);
        var sources = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.VersionId == sourceVersion.Id).ToArrayAsync(ct);
        if (sources.Length == 0) throw new PayrollFormulaException("Snapshot Chốt công chưa có nhân viên.");
        var allIds = sources.Select(r => r.EmployeeId).ToArray();
        if (selected.Any(id => !allIds.Contains(id))) throw new PayrollFormulaException("Nhân viên được chọn không thuộc snapshot Chốt công.");
        // Source identity changes require full recalculation; never silently mix two versions in one batch.
        if (version.AttendanceVersionId != sourceVersion.Id || version.AttendanceRevision != period.Revision) selected = [];
        var ids = selected.Length == 0 ? allIds : selected.Distinct().ToArray();
        var people = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.EmployeeID)).Select(e => new { e.EmployeeID,e.DepartmentID,Department = e.Department == null ? null : e.Department.DepartmentName,e.PositionID,Position = e.Position == null ? null : e.Position.PositionName }).ToDictionaryAsync(e => e.EmployeeID, ct);
        var end = batch.Month.AddMonths(1).AddDays(-1);
        var configs = await db.EmployeeSalaryVersions.AsNoTracking().Where(v => ids.Contains(v.EmployeeId) && v.EffectiveFrom <= end && (v.EffectiveUntil == null || v.EffectiveUntil >= batch.Month)).Include(v => v.Parameters).ToArrayAsync(ct);
        var templateIds = configs.Select(c => c.TemplateVersionId).Distinct().ToArray();
        var templates = await db.PayrollTemplateVersions.AsNoTracking().Where(t => templateIds.Contains(t.Id)).Include(t => t.Components).ToDictionaryAsync(t => t.Id, ct);
        var manual = await db.PayrollManualInputs.AsNoTracking().Where(m => m.BatchVersionId == version.Id && ids.Contains(m.EmployeeId)).ToArrayAsync(ct);
        var rows = await db.PayrollEmployeeResults.Where(r => r.BatchVersionId == version.Id).Include(r => r.Values).ToListAsync(ct);
        if (rows.Any(r => !allIds.Contains(r.EmployeeId))) throw new PayrollFormulaException("Danh sách Chốt công thay đổi và còn nhân viên của nguồn trước. HCNS cần xử lý phân bổ trước khi tính tiếp.");
        var duplicateEmployees = await db.AttendanceClosingResults.AsNoTracking().Where(r => allIds.Contains(r.EmployeeId) && r.Period.Month == batch.Month && r.Period.BranchId != batch.BranchId && r.Version != null && r.Version.Number == r.Period.OfficialVersion && r.Period.Status == AttendanceClosingStatus.Closed).Select(r => r.EmployeeId).Distinct().ToArrayAsync(ct);
        foreach (var source in sources.Where(s => ids.Contains(s.EmployeeId)))
        {
            var row = rows.SingleOrDefault(r => r.EmployeeId == source.EmployeeId);
            if (row is null) { row = new() { BatchVersionId = version.Id, EmployeeId = source.EmployeeId }; db.PayrollEmployeeResults.Add(row); }
            row.EmployeeCode = source.EmployeeCode; row.EmployeeName = source.EmployeeName;
            if (people.TryGetValue(source.EmployeeId, out var person)) { row.DepartmentId = person.DepartmentID; row.DepartmentName = person.Department; row.PositionId = person.PositionID; row.PositionName = person.Position; }
            var before = new { row.TotalIncome,row.TotalDeductions,row.Net,row.Error };
            row.TotalIncome = row.TotalDeductions = row.Net = 0m; row.Error = null;
            row.SalaryVersionId = null; row.TemplateVersionId = null; row.SalarySourceToken = null;
            try
            {
                if (duplicateEmployees.Contains(source.EmployeeId)) throw new PayrollFormulaException("Nhân viên có công ở nhiều chi nhánh; chưa có chính sách phân bổ lương được xác nhận.");
                var attendance = PayrollAttendanceProjection.Official(period, sourceVersion, source, approval, pending);
                var summary=AttendanceClosingProjection.Read<AttendanceClosingSummary>(source.SummaryJson);
                row.DepartmentId=summary.DepartmentId;row.DepartmentName=summary.DepartmentName;
                var available = configs.Where(c => c.EmployeeId == source.EmployeeId).ToArray();
                var effective = PayrollEffectiveConfigurationResolver.RequireFullMonth(source.EmployeeId, batch.Month, available.Select(c => new PayrollEffectiveConfiguration(c.Id,c.EmployeeId,c.TemplateVersionId,c.EffectiveFrom,c.EffectiveUntil,c.MonthlySalary,c.RequiredDays,c.Parameters.ToDictionary(p => p.Code,p => p.Value))).ToArray());
                var config = available.Single(c => c.Id == effective.VersionId); var template = templates[config.TemplateVersionId];
                if (template.EffectiveFrom > batch.Month) throw new PayrollFormulaException("Mẫu chưa hiệu lực đủ tháng.");
                row.SalaryVersionId = config.Id; row.TemplateVersionId = template.Id; row.SalarySourceToken = config.RowVersion;
                row.AttendanceJson = Write(attendance); row.SalaryJson = Write(effective);
                var input = manual.Where(m => m.EmployeeId == row.EmployeeId).ToDictionary(m => m.Code,m => m.Value);
                var result = calculator.Calculate(config.MonthlySalary,config.RequiredDays,template.Components.Select(PayrollSetupService.ToCalculation).ToArray(),attendance.Values,effective.Parameters,input,ct,template.TotalRoundingDigits);
                row.TotalIncome = result.Income; row.TotalDeductions = result.Deductions; row.Net = result.Net;
                row.TraceJson = Write(result);
                var metadata = template.Components.ToDictionary(c => c.Code);
                var obsolete = row.Values.Where(v => !result.Values.ContainsKey(v.Code)).ToArray();
                db.PayrollEmployeeValues.RemoveRange(obsolete); foreach (var old in obsolete) row.Values.Remove(old);
                foreach (var value in result.Values)
                {
                    metadata.TryGetValue(value.Key,out var c);
                    var stored = row.Values.SingleOrDefault(v => v.Code == value.Key);
                    if (stored is null) { stored = new() { Code = value.Key }; row.Values.Add(stored); }
                    stored.Name = c?.DisplayName ?? value.Key; stored.Group = c?.Group ?? PayrollValueGroup.Input; stored.Source = c?.Source ?? PayrollValueSource.System;
                    stored.Value = value.Value; stored.ShowOnPayslip = c?.ShowOnPayslip == true; stored.ShowInTable = c?.ShowInTable == true; stored.SortOrder = c?.SortOrder ?? -10;
                }
            }
            catch (Exception e) when (e is PayrollFormulaException or RequestRuleException or JsonException)
            { row.Error = e.Message.Length <= 2000 ? e.Message : e.Message[..2000]; row.TraceJson = "{}"; db.PayrollEmployeeValues.RemoveRange(row.Values); row.Values.Clear(); }
            row.CalculatedAt = Now;
            Audit(user,batch,"CalculateEmployee",before,new { row.EmployeeId,row.TotalIncome,row.TotalDeductions,row.Net,row.Error });
        }
        version.AttendanceVersionId = sourceVersion.Id; version.AttendanceRevision = period.Revision; version.CalculatedAt = Now; version.ManualAmountsConfirmed = false; batch.UpdatedAt = Now;
    }

    public async Task Manual(string user, PayrollManualCommand command, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var (batch,version) = await Current(command,ct); Editable(version);
        var row = await db.PayrollEmployeeResults.SingleOrDefaultAsync(r => r.BatchVersionId == version.Id && r.EmployeeId == command.EmployeeId,ct) ?? throw new UnauthorizedAccessException();
        var component = await db.PayrollTemplateComponents.AsNoTracking().SingleOrDefaultAsync(c => c.TemplateVersionId == row.TemplateVersionId && c.Code == command.Code,ct) ?? throw new PayrollFormulaException("Thành phần không áp dụng cho nhân viên.");
        if (component.Source != PayrollValueSource.Manual || command.Value < 0 || command.Value > PayrollFormulaEngine.MaxValue || decimal.Round(command.Value,10) != command.Value) throw new PayrollFormulaException("Chỉ nhập số không âm tối đa 10 chữ số thập phân cho thành phần thủ công.");
        await Require(user,component.Group == PayrollValueGroup.Deduction ? "ManualDeduction" : "ManualIncome",batch.BranchId,ct);
        if (component.Group == PayrollValueGroup.Deduction && command.Value > 0 && string.IsNullOrWhiteSpace(command.Note)) throw new PayrollFormulaException("Khoản khấu trừ cần ghi chú căn cứ/lý do.");
        var entry = await db.PayrollManualInputs.SingleOrDefaultAsync(m => m.BatchVersionId == version.Id && m.EmployeeId == row.EmployeeId && m.Code == command.Code,ct);
        var before = entry is null ? null : new { entry.Value,entry.Note };
        if (entry is null) { entry = new() { BatchVersionId = version.Id,EmployeeId = row.EmployeeId,Code = command.Code }; db.PayrollManualInputs.Add(entry); }
        entry.Value = command.Value; entry.Note = command.Note; entry.UpdatedAt = Now; entry.UpdatedBy = user;
        await db.SaveChangesAsync(ct);
        try { await CalculateCore(user,batch,version,[row.EmployeeId],ct); }
        catch(PayrollFormulaException e) { row.Error=e.Message;version.CalculatedAt=null;version.ManualAmountsConfirmed=false;batch.UpdatedAt=Now; }
        Audit(user,batch,component.Group == PayrollValueGroup.Deduction ? "ManualDeduction" : "ManualIncome",before,new { row.EmployeeId,command.Code,command.Value,command.Note });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task<PayrollResultDetail> Detail(string user, long resultId, CancellationToken ct)
    {
        var row = await db.PayrollEmployeeResults.AsNoTracking().Include(r => r.BatchVersion).ThenInclude(v => v.Batch).Include(r => r.Values).SingleOrDefaultAsync(r => r.Id == resultId,ct) ?? throw new UnauthorizedAccessException();
        await Require(user,"View",row.BatchVersion.Batch.BranchId,ct);
        var template = await db.PayrollTemplateVersions.AsNoTracking().Include(t => t.Components).SingleOrDefaultAsync(t => t.Id == row.TemplateVersionId,ct);
        var manual = await db.PayrollManualInputs.AsNoTracking().Where(m => m.BatchVersionId == row.BatchVersionId && m.EmployeeId == row.EmployeeId).ToArrayAsync(ct);
        var editable = row.BatchVersion.Status == PayrollBatchStatus.Draft && row.BatchVersion.FrozenAt is null;
        var employeePrefix="\"employeeId\":"+row.EmployeeId+",";var employeeEnd="\"employeeId\":"+row.EmployeeId+"}";var batchKey=row.BatchVersion.BatchId.ToString();
        var history=await db.AuditLogs.AsNoTracking().Where(a=>a.EntityName==nameof(PayrollBatch) && a.EntityID==batchKey && a.NewValues!=null && (a.NewValues.Contains(employeePrefix)||a.NewValues.Contains(employeeEnd))).OrderByDescending(a=>a.AuditLogID).Take(100).ToArrayAsync(ct);
        return new(row,template,manual,Convert.ToBase64String(row.BatchVersion.Batch.RowVersion),editable && await CanBranch(user,"ManualIncome",row.BatchVersion.Batch.BranchId,ct),editable && await CanBranch(user,"ManualDeduction",row.BatchVersion.Batch.BranchId,ct)){History=history};
    }
}
