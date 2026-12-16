using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollSetupService
{
    private async Task<List<PayrollTemplateVersion>> AvailableTemplates(CancellationToken ct) =>
        await db.PayrollTemplateVersions.AsNoTracking().Include(v => v.Template).Include(v => v.Components)
            .Where(v => v.Template.IsActive && v.Number == v.Template.LatestVersion).OrderBy(v => v.Template.Code).ToListAsync(ct);

    public async Task<SalarySettingsPage> SalaryPage(string user, DateOnly on, string? search, int? branchId,
        int? departmentId, int? positionId, long? templateId, bool missingOnly, int page, CancellationToken ct)
    {
        var scope = await Scope(user, "SalarySettings.View", ct);
        var query = db.Employees.AsNoTracking().Where(scope.V2Scope!.Predicate<Employee>(e => e.EmployeeID, e => e.BranchID, e => e.DepartmentID));
        var branches = await query.Where(e => e.BranchID != null).Select(e => new { Id = e.BranchID!.Value, Name = e.Branch.BranchName, e.Branch.SortOrder })
            .Distinct().OrderBy(e => e.SortOrder).ThenBy(e => e.Id).ToArrayAsync(ct);
        var departments = await PayrollSetupQueries.Departments(query).ToArrayAsync(ct);
        var positions = await PayrollSetupQueries.Positions(query).ToArrayAsync(ct);
        if (branchId.HasValue) query = query.Where(e => e.BranchID == branchId);
        if (departmentId.HasValue) query = query.Where(e => e.DepartmentID == departmentId);
        if (positionId.HasValue) query = query.Where(e => e.PositionID == positionId);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim(); query = query.Where(e => e.EmployeeCode.Contains(term) || (e.LastName + " " + e.FirstName).Contains(term)); }
        var effective = db.EmployeeSalaryVersions.AsNoTracking().Where(v => v.EffectiveFrom <= on && (v.EffectiveUntil == null || v.EffectiveUntil >= on));
        if (missingOnly) query = query.Where(e => !effective.Any(v => v.EmployeeId == e.EmployeeID));
        if (templateId.HasValue) query = query.Where(e => effective.Any(v => v.EmployeeId == e.EmployeeID && v.TemplateVersion.TemplateId == templateId));
        var total = await query.CountAsync(ct); page = Math.Clamp(page, 1, Math.Max(1, (total + 99) / 100));
        var people = await query.OrderBy(e => e.Branch == null ? int.MaxValue : e.Branch.SortOrder).ThenBy(e => e.BranchID).ThenBy(e => e.EmployeeCode)
            .Skip((page - 1) * 100).Take(100).Select(e => new { Id = e.EmployeeID, e.EmployeeCode, Name = e.LastName + " " + e.FirstName,
                e.BranchID, Branch = e.Branch == null ? "Chưa có chi nhánh" : e.Branch.BranchName, e.DepartmentID,
                Department = e.Department == null ? null : e.Department.DepartmentName, e.PositionID,
                Position = e.Position == null ? null : e.Position.PositionName }).ToArrayAsync(ct);
        var ids = people.Select(e => e.Id).ToArray();
        var configs = await effective.Where(v => ids.Contains(v.EmployeeId)).Include(v => v.Parameters).Include(v => v.TemplateVersion).ThenInclude(v => v.Template).ToDictionaryAsync(v => v.EmployeeId, ct);
        return new(on, search, branchId, missingOnly, people.Select(e => new SalaryEmployeeRow(e.Id, e.EmployeeCode, e.Name, e.BranchID,
            e.Branch, e.DepartmentID, e.Department, e.PositionID, e.Position, configs.GetValueOrDefault(e.Id))).ToArray(),
            await AvailableTemplates(ct), await permissions.AllowsAsync(user, "SalarySettings.Edit", ct: ct),
            await permissions.AllowsAsync(user, "SalarySettings.Bulk", ct: ct), await permissions.AllowsAsync(user, "SalarySettings.Export", ct: ct), page, total)
        { BranchOptions = branches.Select(b => new SalaryFilterOption(b.Id,b.Name)).ToArray(), DepartmentOptions = departments, PositionOptions = positions };
    }

    public async Task<SalaryEmployeeDetail> SalaryDetail(string user, int employeeId, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.EmployeeID == employeeId, ct) ?? throw new UnauthorizedAccessException();
        await RequireEmployee(user, "View", employee, ct);
        var versions = await db.EmployeeSalaryVersions.AsNoTracking().Where(v => v.EmployeeId == employeeId)
            .Include(v => v.Parameters).Include(v => v.TemplateVersion).ThenInclude(v => v.Template)
            .Include(v => v.TemplateVersion).ThenInclude(v => v.Components).OrderByDescending(v => v.EffectiveFrom).ToArrayAsync(ct);
        var history = await permissions.AllowsAsync(user, "SalarySettings.History", new(employeeId, employee.BranchID, employee.DepartmentID), ct);
        var templates = (await AvailableTemplates(ct)).Concat(versions.Take(1).Select(v => v.TemplateVersion)).DistinctBy(v => v.Id).ToArray();
        return new(employeeId, employee.EmployeeCode, employee.LastName + " " + employee.FirstName, history ? versions : versions.Take(1).ToArray(), templates,
            await permissions.AllowsAsync(user, "SalarySettings.Edit", new(employeeId, employee.BranchID, employee.DepartmentID), ct));
    }

    public async Task SaveSalary(string user, SalaryVersionForm form, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.EmployeeID == form.EmployeeId, ct) ?? throw new UnauthorizedAccessException();
        await RequireEmployee(user, "Edit", employee, ct);
        await SaveSalaryCore(user, employee, form, ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task SaveSalaryCore(string user, Employee employee, SalaryVersionForm form, CancellationToken ct,
        List<EmployeeSalaryVersion>? loaded = null, PayrollTemplateVersion? loadedTemplate = null, string? bulkRequestJson = null)
    {
        if (form.RequestId == Guid.Empty || form.EffectiveFrom == default || string.IsNullOrWhiteSpace(form.Reason) || form.Reason.Length > 500 ||
            form.MonthlySalary < 0 || form.RequiredDays <= 0 || form.EffectiveUntil < form.EffectiveFrom) Fail("Ngày hiệu lực, lương, công yêu cầu và lý do thay đổi không hợp lệ.");
        Exact(form.MonthlySalary, 6); Exact(form.RequiredDays);
        var requestJson = bulkRequestJson ?? System.Text.Json.JsonSerializer.Serialize(new { Kind = "Single", form.EmployeeId, form.TemplateVersionId,
            form.MonthlySalary, form.RequiredDays, form.EffectiveFrom, form.EffectiveUntil, Reason = form.Reason.Trim(), form.Note,
            Parameters = form.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal).ToArray() });
        var versions = loaded ?? await db.EmployeeSalaryVersions.Where(v => v.EmployeeId == employee.EmployeeID).Include(v => v.Parameters).OrderBy(v => v.EffectiveFrom).ToListAsync(ct);
        var replay = versions.SingleOrDefault(v => v.RequestId == form.RequestId);
        if (replay is not null)
        {
            if (replay.RequestPayloadJson != requestJson || replay.CreatedBy != user) Fail("Mã thao tác đã được dùng cho nội dung khác.");
            return;
        }
        var latest = versions.MaxBy(v => v.EffectiveFrom);
        if (latest?.Id != form.ExpectedVersionId) throw new DbUpdateConcurrencyException();
        var template = loadedTemplate ?? await db.PayrollTemplateVersions.Include(v => v.Template).Include(v => v.Components)
            .SingleOrDefaultAsync(v => v.Id == form.TemplateVersionId, ct) ?? throw new PayrollFormulaException("Chưa chọn mẫu lương hợp lệ.");
        if (!template.Template.IsActive || template.EffectiveFrom > form.EffectiveFrom) Fail("Mẫu ngừng sử dụng hoặc chưa đến ngày hiệu lực.");
        _ = calculator.ValidateTemplate(template.Components.Select(ToCalculation).ToArray());
        if (form.Parameters.Count > 256) Fail("Quá nhiều tham số cá nhân.");
        var personal = template.Components.Where(c => c.Source == PayrollValueSource.Personal).ToDictionary(c => c.Code);
        foreach (var pair in form.Parameters)
        {
            if (!personal.ContainsKey(pair.Key)) Fail($"Tham số {pair.Key} không thuộc mẫu.");
            Exact(pair.Value);
            if (personal[pair.Key].Group == PayrollValueGroup.Deduction && pair.Value < 0) Fail("Khấu trừ không được âm.");
        }
        foreach (var parameter in personal.Values)
            if (!form.Parameters.ContainsKey(parameter.Code))
            {
                if (parameter.DefaultValue.HasValue) form.Parameters.Add(parameter.Code, parameter.DefaultValue.Value);
                else if (parameter.Required) Fail($"Thiếu tham số cá nhân {parameter.DisplayName}.");
            }
        // Close only the previous open interval. Never rewrite salary, parameters, or a bounded historical interval.
        var overlapping = versions.Where(v => v.EffectiveFrom <= (form.EffectiveUntil ?? DateOnly.MaxValue) &&
            (v.EffectiveUntil is null || v.EffectiveUntil >= form.EffectiveFrom)).ToArray();
        if (overlapping.Any(v => v.EffectiveFrom >= form.EffectiveFrom || v.EffectiveUntil.HasValue) || overlapping.Length > 1)
            Fail("Khoảng hiệu lực chồng lấn. Không được ghi đè phiên bản cũ hoặc cấu hình tương lai đã lưu.");
        if (overlapping.SingleOrDefault() is { } previous) previous.EffectiveUntil = form.EffectiveFrom.AddDays(-1);
        var row = new EmployeeSalaryVersion { EmployeeId = employee.EmployeeID, TemplateVersionId = form.TemplateVersionId,
            MonthlySalary = form.MonthlySalary, RequiredDays = form.RequiredDays, EffectiveFrom = form.EffectiveFrom,
            EffectiveUntil = form.EffectiveUntil, Note = form.Note, Reason = form.Reason.Trim(), RequestId = form.RequestId, RequestPayloadJson = requestJson, CreatedAt = Now, CreatedBy = user,
            Parameters = form.Parameters.Select(p => new EmployeeSalaryParameter { Code = p.Key, Value = p.Value }).ToList() };
        db.EmployeeSalaryVersions.Add(row);
        Audit(user, "EmployeeSalaryVersion", employee.EmployeeID.ToString(), "Create", latest is null ? null : new { latest.Id, latest.MonthlySalary, latest.RequiredDays, latest.TemplateVersionId },
            new { form.MonthlySalary, form.RequiredDays, form.TemplateVersionId, form.EffectiveFrom, form.EffectiveUntil, form.Parameters, form.RequestId }, form.Reason, employee.EmployeeID);
    }

    public async Task SaveBulk(string user, SalaryBulkForm form, CancellationToken ct)
    {
        if (form.EmployeeIds.Length is < 1 or > 500 || form.EmployeeIds.Distinct().Count() != form.EmployeeIds.Length ||
            form.RequiredDays is null && form.TemplateVersionId is null && form.SalaryAdjustment is null) Fail("Chọn nhân viên và ít nhất một thay đổi hàng loạt.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var employees = await db.Employees.Where(e => form.EmployeeIds.Contains(e.EmployeeID)).ToArrayAsync(ct);
        if (employees.Length != form.EmployeeIds.Length) throw new UnauthorizedAccessException();
        foreach (var employee in employees) await RequireEmployee(user, "Bulk", employee, ct);
        var versions = await db.EmployeeSalaryVersions.Where(v => form.EmployeeIds.Contains(v.EmployeeId)).Include(v => v.Parameters).OrderBy(v => v.EffectiveFrom).ToListAsync(ct);
        var templateIds = versions.Select(v => v.TemplateVersionId).Append(form.TemplateVersionId ?? 0).Distinct().ToArray();
        var templates = await db.PayrollTemplateVersions.Where(v => templateIds.Contains(v.Id)).Include(v => v.Template).Include(v => v.Components).ToDictionaryAsync(v => v.Id, ct);
        var requestJson = System.Text.Json.JsonSerializer.Serialize(new { Employees = form.EmployeeIds.Order().ToArray(), form.RequiredDays, form.TemplateVersionId,
            form.SalaryAdjustment, form.AdjustmentIsPercent, form.EffectiveFrom, form.Reason, Expected = form.ExpectedVersions.OrderBy(p => p.Key).ToArray() });
        foreach (var employee in employees)
        {
            var history = versions.Where(v => v.EmployeeId == employee.EmployeeID).ToList();
            if (history.SingleOrDefault(v => v.RequestId == form.RequestId) is { } replay)
            {
                if (replay.RequestPayloadJson != requestJson || replay.CreatedBy != user) Fail("Mã thao tác đã được dùng cho nội dung khác.");
                continue;
            }
            var previous = history.Where(v => v.EffectiveFrom <= form.EffectiveFrom && (v.EffectiveUntil is null || v.EffectiveUntil >= form.EffectiveFrom)).MaxBy(v => v.EffectiveFrom)
                ?? throw new PayrollFormulaException($"Nhân viên {employee.EmployeeCode} chưa có cấu hình tại ngày hiệu lực. Thiết lập riêng trước khi điều chỉnh hàng loạt.");
            var salary = previous.MonthlySalary;
            if (form.SalaryAdjustment.HasValue)
            {
                Exact(form.SalaryAdjustment.Value);
                try { salary += form.AdjustmentIsPercent ? salary * form.SalaryAdjustment.Value / 100m : form.SalaryAdjustment.Value; }
                catch (OverflowException) { throw new PayrollFormulaException("Điều chỉnh lương vượt giới hạn decimal."); }
            }
            if (!templates.TryGetValue(form.TemplateVersionId ?? previous.TemplateVersionId, out var targetTemplate)) throw new PayrollFormulaException("Không tìm thấy mẫu lương.");
            var personalCodes = targetTemplate.Components.Where(c => c.Source == PayrollValueSource.Personal).Select(c => c.Code).ToHashSet();
            await SaveSalaryCore(user, employee, new() { EmployeeId = employee.EmployeeID, RequestId = form.RequestId,
                ExpectedVersionId = form.ExpectedVersions.GetValueOrDefault(employee.EmployeeID), TemplateVersionId = targetTemplate.Id,
                MonthlySalary = salary, RequiredDays = form.RequiredDays ?? previous.RequiredDays, EffectiveFrom = form.EffectiveFrom, Reason = form.Reason,
                Parameters = previous.Parameters.Where(p => personalCodes.Contains(p.Code)).ToDictionary(p => p.Code, p => p.Value) }, ct, history, targetTemplate, requestJson);
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
