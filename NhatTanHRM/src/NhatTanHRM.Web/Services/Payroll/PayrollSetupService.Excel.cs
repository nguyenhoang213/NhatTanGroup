using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollSetupService
{
    private ITimeLimitedDataProtector ImportProtector => (protection ?? throw new InvalidOperationException("Thiếu DataProtection."))
        .CreateProtector("QuanLyNhanSu.Payroll.SalaryImport.v1").ToTimeLimitedDataProtector();
    private sealed record SalaryImportPayload(string User, SalaryVersionForm[] Rows);

    public async Task<byte[]> ExportSalaries(string user, DateOnly on, string? search, int? branchId, int? departmentId,
        int? positionId, long? templateId, bool missingOnly, CancellationToken ct)
    {
        var scope = await Scope(user, "SalarySettings.View", ct); var exportScope = await Scope(user, "SalarySettings.Export", ct);
        var query = db.Employees.AsNoTracking()
            .Where(scope.V2Scope!.Predicate<Employee>(e => e.EmployeeID, e => e.BranchID, e => e.DepartmentID))
            .Where(exportScope.V2Scope!.Predicate<Employee>(e => e.EmployeeID, e => e.BranchID, e => e.DepartmentID));
        if (branchId.HasValue) query = query.Where(e => e.BranchID == branchId);
        if (departmentId.HasValue) query = query.Where(e => e.DepartmentID == departmentId);
        if (positionId.HasValue) query = query.Where(e => e.PositionID == positionId);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim(); query = query.Where(e => e.EmployeeCode.Contains(term) || (e.LastName + " " + e.FirstName).Contains(term)); }
        var effective = db.EmployeeSalaryVersions.AsNoTracking().Where(v => v.EffectiveFrom <= on && (v.EffectiveUntil == null || v.EffectiveUntil >= on));
        if (missingOnly) query = query.Where(e => !effective.Any(v => v.EmployeeId == e.EmployeeID));
        if (templateId.HasValue) query = query.Where(e => effective.Any(v => v.EmployeeId == e.EmployeeID && v.TemplateVersion.TemplateId == templateId));
        var people = await query.OrderBy(e => e.EmployeeCode).Select(e => new { e.EmployeeID, e.EmployeeCode }).Take(5001).ToArrayAsync(ct);
        if (people.Length > 5000) Fail("Phạm vi xuất vượt 5.000 nhân viên. Thu hẹp bộ lọc.");
        var ids = people.Select(e => e.EmployeeID).ToArray();
        var configs = await effective.Where(v => ids.Contains(v.EmployeeId)).Include(v => v.Parameters)
            .Include(v => v.TemplateVersion).ThenInclude(v => v.Template).ToDictionaryAsync(v => v.EmployeeId, ct);
        var rows = people.Select(e =>
        {
            var v = configs.GetValueOrDefault(e.EmployeeID);
            return new PayrollSalaryExcelRow(0, e.EmployeeCode, v?.MonthlySalary, v?.RequiredDays, v?.TemplateVersion.Template.Code ?? "",
                v?.TemplateVersion.Number, v?.EffectiveFrom, v?.EffectiveUntil, "", v?.Note,
                v?.Parameters.ToDictionary(p => p.Code, p => p.Value) ?? [], []);
        }).ToArray();
        var parameters = configs.Values.SelectMany(v => v.Parameters).Select(p => p.Code).Distinct().Order().ToArray();
        var bytes = PayrollSalaryExcel.Write(rows, parameters);
        Audit(user, "SalarySettingsExport", on.ToString("yyyy-MM-dd"), "Export", null, new { on, search, branchId, departmentId, positionId, templateId, missingOnly, Count = rows.Length });
        await db.SaveChangesAsync(ct); return bytes;
    }

    public async Task<object> PreviewSalaryImport(string user, IFormFile file, CancellationToken ct)
    {
        await Scope(user, "SalarySettings.View", ct); await Scope(user, "SalarySettings.Import", ct);
        if (file is null || file.Length > 5 * 1024 * 1024 || !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase)) Fail("Chọn file .xlsx không quá 5 MB.");
        using var stream = new MemoryStream(); await file!.CopyToAsync(stream, ct);
        var rows = PayrollSalaryExcel.Read(stream.ToArray()); var codes = rows.Select(r => r.EmployeeCode).ToArray();
        var employees = await db.Employees.AsNoTracking().Where(e => codes.Contains(e.EmployeeCode)).ToArrayAsync(ct);
        var ids = employees.Select(e => e.EmployeeID).ToArray();
        var versions = await db.EmployeeSalaryVersions.AsNoTracking().Where(v => ids.Contains(v.EmployeeId)).ToArrayAsync(ct);
        var templateCodes = rows.Select(r => r.TemplateCode).ToArray();
        var templates = await db.PayrollTemplateVersions.AsNoTracking().Where(t => templateCodes.Contains(t.Template.Code) && t.Template.IsActive)
            .Include(t => t.Template).Include(t => t.Components).ToArrayAsync(ct);
        var valid = new List<SalaryVersionForm>(); var preview = new List<object>(); var anyError = false;
        foreach (var row in rows)
        {
            var errors = row.Errors.ToList();
            var employee = employees.SingleOrDefault(e => e.EmployeeCode.Equals(row.EmployeeCode, StringComparison.OrdinalIgnoreCase));
            var template = templates.SingleOrDefault(t => t.Template.Code.Equals(row.TemplateCode, StringComparison.OrdinalIgnoreCase) && t.Number == row.TemplateVersion);
            if (employee is null) errors.Add("Nhân viên không tồn tại hoặc ngoài phạm vi quyền.");
            else
            {
                try { await RequireEmployee(user, "Import", employee, ct); }
                catch (UnauthorizedAccessException) { errors.Add("Nhân viên không tồn tại hoặc ngoài phạm vi quyền."); employee = null; }
            }
            if (template is null) errors.Add("Mẫu/phiên bản không tồn tại hoặc ngừng sử dụng.");
            if (errors.Count == 0 && employee is not null && template is not null)
            {
                try
                {
                    Exact(row.MonthlySalary!.Value, 6); Exact(row.RequiredDays!.Value);
                    if (template.EffectiveFrom > row.EffectiveFrom) Fail("Mẫu chưa có hiệu lực tại ngày đã nhập.");
                    _ = calculator.ValidateTemplate(template.Components.Select(ToCalculation).ToArray());
                    var personal = template.Components.Where(c => c.Source == PayrollValueSource.Personal).ToDictionary(c => c.Code);
                    foreach (var p in row.Parameters)
                    {
                        if (!personal.ContainsKey(p.Key)) Fail($"{p.Key} không phải tham số cá nhân của mẫu.");
                        Exact(p.Value); if (personal[p.Key].Group == PayrollValueGroup.Deduction && p.Value < 0) Fail("Khấu trừ không được âm.");
                    }
                    foreach (var p in personal.Values)
                        if (!row.Parameters.ContainsKey(p.Code))
                        {
                            if (p.DefaultValue.HasValue) row.Parameters.Add(p.Code, p.DefaultValue.Value);
                            else if (p.Required) Fail($"Thiếu tham số {p.DisplayName}.");
                        }
                    var history = versions.Where(v => v.EmployeeId == employee.EmployeeID).ToArray();
                    var overlap = history.Where(v => v.EffectiveFrom <= (row.EffectiveUntil ?? DateOnly.MaxValue) && (v.EffectiveUntil is null || v.EffectiveUntil >= row.EffectiveFrom)).ToArray();
                    if (overlap.Length > 1 || overlap.Any(v => v.EffectiveFrom >= row.EffectiveFrom || v.EffectiveUntil.HasValue)) Fail("Ngày hiệu lực chồng lấn với phiên bản đã lưu.");
                    valid.Add(new() { EmployeeId = employee.EmployeeID, RequestId = Guid.NewGuid(), ExpectedVersionId = history.MaxBy(v => v.EffectiveFrom)?.Id,
                        TemplateVersionId = template.Id, MonthlySalary = row.MonthlySalary.Value, RequiredDays = row.RequiredDays.Value,
                        EffectiveFrom = row.EffectiveFrom!.Value, EffectiveUntil = row.EffectiveUntil, Reason = row.Reason, Note = row.Note, Parameters = row.Parameters });
                }
                catch (PayrollFormulaException e) { errors.Add(e.Message); }
            }
            anyError |= errors.Count > 0;
            preview.Add(new { row.Row, row.EmployeeCode, MonthlySalary = row.MonthlySalary?.ToString(System.Globalization.CultureInfo.InvariantCulture), RequiredDays = row.RequiredDays?.ToString(System.Globalization.CultureInfo.InvariantCulture), row.TemplateCode, row.TemplateVersion, row.EffectiveFrom, Errors = errors });
        }
        var token = anyError ? null : ImportProtector.Protect(JsonSerializer.Serialize(new SalaryImportPayload(user, valid.ToArray())), TimeSpan.FromMinutes(15));
        return new { rows = preview, token, valid = !anyError, count = rows.Count };
    }

    public async Task ConfirmSalaryImport(string user, string token, CancellationToken ct)
    {
        SalaryImportPayload payload;
        try { payload = JsonSerializer.Deserialize<SalaryImportPayload>(ImportProtector.Unprotect(token, out _)) ?? throw new System.Security.Cryptography.CryptographicException(); }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or JsonException) { throw new PayrollFormulaException("Kết quả xem trước đã hết hạn hoặc không hợp lệ. Tải file lên lại."); }
        if (payload.User != user || payload.Rows.Length is < 1 or > 500) throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var ids = payload.Rows.Select(r => r.EmployeeId).ToArray();
        var employees = await db.Employees.Where(e => ids.Contains(e.EmployeeID)).ToDictionaryAsync(e => e.EmployeeID, ct);
        if (employees.Count != ids.Length) throw new UnauthorizedAccessException();
        foreach (var employee in employees.Values) await RequireEmployee(user, "Import", employee, ct);
        var versions = await db.EmployeeSalaryVersions.Where(v => ids.Contains(v.EmployeeId)).Include(v => v.Parameters).ToListAsync(ct);
        var templateIds = payload.Rows.Select(r => r.TemplateVersionId).ToArray();
        var templates = await db.PayrollTemplateVersions.Where(v => templateIds.Contains(v.Id)).Include(v => v.Template).Include(v => v.Components).ToDictionaryAsync(v => v.Id, ct);
        foreach (var row in payload.Rows)
        {
            if (!templates.TryGetValue(row.TemplateVersionId, out var template)) Fail("Mẫu không còn tồn tại.");
            await SaveSalaryCore(user, employees[row.EmployeeId], row, ct, versions.Where(v => v.EmployeeId == row.EmployeeId).ToList(), template);
        }
        Audit(user, "SalarySettingsImport", payload.Rows[0].RequestId.ToString(), "Import", null, new { Count = payload.Rows.Length });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
