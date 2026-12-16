using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollSetupService(ApplicationDbContext db, PermissionService permissions,
    PayrollFormulaEngine formulas, PayrollCalculationService calculator, Microsoft.AspNetCore.DataProtection.IDataProtectionProvider? protection = null)
{
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;
    public static DateOnly Today => DateOnly.FromDateTime(Now.ToOffset(TimeSpan.FromHours(7)).DateTime);
    private static void Fail(string message) => throw new PayrollFormulaException(message);
    private static void Exact(decimal value, int digits = 10)
    {
        PayrollFormulaEngine.Checked(value);
        if (decimal.Round(value, digits) != value) Fail($"Giá trị chỉ được có tối đa {digits} chữ số thập phân.");
    }
    private static void CheckToken(byte[] token, string? supplied)
    {
        if (Convert.ToBase64String(token) != supplied) throw new DbUpdateConcurrencyException("Dữ liệu vừa được thay đổi.");
    }
    private readonly Dictionary<string, PermissionScopeSnapshot> scopes = new(StringComparer.Ordinal);
    private async Task<PermissionScopeSnapshot> Scope(string user, string code, CancellationToken ct)
    {
        var key = user + ":" + code;
        if (scopes.TryGetValue(key, out var scope)) return scope;
        scope = await permissions.GetScopeAsync(user, code, ct) ?? throw new UnauthorizedAccessException();
        scopes.Add(key, scope); return scope;
    }
    private async Task RequireCompany(string user, string module, string action, CancellationToken ct)
    {
        if (!(await Scope(user, module + ".View", ct)).Company || !(await Scope(user, module + "." + action, ct)).Company)
            throw new UnauthorizedAccessException("Danh mục lương dùng chung yêu cầu phạm vi toàn công ty.");
    }
    private async Task RequireEmployee(string user, string action, Employee employee, CancellationToken ct)
    {
        foreach (var permission in new[] { "SalarySettings.View", "SalarySettings." + action }.Distinct())
            if (!(await Scope(user, permission, ct)).Allows(null, employee.BranchID, employee.DepartmentID, employee.EmployeeID))
                throw new UnauthorizedAccessException();
    }
    private void Audit(string user, string entity, string id, string action, object? before, object? after,
        string? reason = null, int? employee = null) => db.AuditLogs.Add(new AuditLog
        {
            UserID = user, EmployeeID = employee, EntityName = entity, EntityID = id, Action = action,
            OldValues = before is null ? null : JsonSerializer.Serialize(before),
            NewValues = after is null ? null : JsonSerializer.Serialize(after), Description = reason, CreatedAt = DateTime.UtcNow
        });

    public async Task<PayrollComponent[]> Components(string user, CancellationToken ct)
    {
        await RequireCompany(user, "PayrollComponents", "View", ct);
        return await db.PayrollComponents.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Code).ToArrayAsync(ct);
    }
    public async Task<PayrollComponentForm> ComponentEditor(string user, long? id, CancellationToken ct, bool readOnly = false)
    {
        await RequireCompany(user, "PayrollComponents", readOnly ? "View" : "Manage", ct);
        if (id is not > 0) return new() { Group = (PayrollValueGroup)1, Source = (PayrollValueSource)2 };
        var row = await db.PayrollComponents.AsNoTracking().SingleOrDefaultAsync(component => component.Id == id, ct)
            ?? throw new PayrollFormulaException("Không tìm thấy thành phần lương.");
        return new() { Id = row.Id, Code = row.Code, Name = row.Name, Group = row.Group, Source = row.Source, Unit = row.Unit,
            DefaultValue = row.DefaultValue, Formula = row.Formula, RoundingDigits = row.RoundingDigits, Required = row.Required,
            ShowOnPayslip = row.ShowOnPayslip, SortOrder = row.SortOrder, Description = row.Description, IsActive = row.IsActive,
            RowVersion = Convert.ToBase64String(row.RowVersion) };
    }

    public async Task<long> SaveComponent(string user, PayrollComponentForm form, CancellationToken ct)
    {
        await RequireCompany(user, "PayrollComponents", "Manage", ct);
        if (!System.Text.RegularExpressions.Regex.IsMatch(form.Code, "^[A-Z][A-Z0-9_]{0,63}$") || string.IsNullOrWhiteSpace(form.Name) ||
            form.Name.Length > 150 || form.Unit.Length > 30 || !Enum.IsDefined(form.Group) || !Enum.IsDefined(form.Source)) Fail("Thành phần lương không hợp lệ.");
        if (PayrollCalculationService.SystemCodes.Contains(form.Code) || form.Code == "HE_SO_CONG_VUOT") Fail("Không được tạo hoặc sửa mã biến hệ thống.");
        if (form.RoundingDigits is < 0 or > 12) Fail("Số chữ số làm tròn từ 0 đến 12.");
        if (form.Source == PayrollValueSource.System || form.Source == PayrollValueSource.Attendance) Fail("Nguồn hệ thống/Chốt công được bảo vệ; dùng trực tiếp biến nguồn trong công thức.");
        if (form.Source == PayrollValueSource.Formula) { await RequireCompany(user, "PayrollTemplates", "Formula", ct); _ = formulas.Compile(form.Formula ?? ""); }
        else if (!string.IsNullOrWhiteSpace(form.Formula)) Fail("Chỉ phương thức công thức được lưu biểu thức.");
        if (form.DefaultValue.HasValue)
        {
            Exact(form.DefaultValue.Value);
            if (form.Group == PayrollValueGroup.Deduction && form.DefaultValue < 0) Fail("Khấu trừ không được âm.");
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (await db.PayrollComponents.AnyAsync(c => c.Id != form.Id && (c.Code == form.Code || c.Name == form.Name.Trim()), ct))
            Fail("Mã hoặc tên thành phần lương đã tồn tại.");
        var row = form.Id == 0 ? new PayrollComponent() : await db.PayrollComponents.SingleOrDefaultAsync(c => c.Id == form.Id, ct) ?? throw new PayrollFormulaException("Không tìm thấy thành phần.");
        object? before = form.Id == 0 ? null : new { row.Code, row.Name, row.Group, row.Source, row.DefaultValue, row.Formula, row.IsActive };
        if (form.Id != 0)
        {
            CheckToken(row.RowVersion, form.RowVersion);
            if (row.Code != form.Code) Fail("Mã biến đã tạo không được thay đổi.");
            if (row.Group != form.Group && await db.PayrollTemplateComponents.AnyAsync(c => c.ComponentId == row.Id, ct)) Fail("Không đổi nhóm của thành phần đã dùng trong mẫu. Tạo thành phần mới.");
        }
        else db.PayrollComponents.Add(row);
        row.Code = form.Code; row.Name = form.Name.Trim(); row.Group = form.Group; row.Source = form.Source;
        row.Unit = form.Unit.Trim(); row.DefaultValue = form.DefaultValue; row.Formula = form.Formula;
        row.Required = form.Required; row.ShowOnPayslip = form.ShowOnPayslip; row.RoundingDigits = form.RoundingDigits;
        row.SortOrder = form.SortOrder; row.Description = form.Description; row.IsActive = form.IsActive;
        row.UpdatedAt = Now; row.UpdatedBy = user;
        await db.SaveChangesAsync(ct);
        Audit(user, "PayrollComponent", row.Id.ToString(), before is null ? "Create" : "Update", before, form);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return row.Id;
    }

    public async Task<PayrollTemplate[]> Templates(string user, CancellationToken ct)
    {
        await RequireCompany(user, "PayrollTemplates", "View", ct);
        return await db.PayrollTemplates.AsNoTracking().Include(t => t.Versions.OrderByDescending(v => v.Number))
            .OrderBy(t => t.Code).ToArrayAsync(ct);
    }
    public async Task<PayrollTemplateEditor> TemplateEditor(string user, long? id, bool copy, CancellationToken ct, bool readOnly = false)
    {
        await RequireCompany(user, "PayrollTemplates", readOnly ? "View" : "Manage", ct);
        var components = await db.PayrollComponents.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Code).ToArrayAsync(ct);
        var form = new PayrollTemplateForm { EffectiveFrom = Today };
        if (id is > 0)
        {
            var row = await db.PayrollTemplates.AsNoTracking().Include(t => t.Versions).ThenInclude(v => v.Components)
                .SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new PayrollFormulaException("Không tìm thấy mẫu.");
            var version = row.Versions.MaxBy(v => v.Number)!;
            form = new() { Id = copy ? 0 : row.Id, Code = copy ? "" : row.Code, Name = copy ? row.Name + " (bản sao)" : row.Name,
                Description = row.Description, IsActive = row.IsActive, RowVersion = copy ? "" : Convert.ToBase64String(row.RowVersion),
                EffectiveFrom = readOnly ? version.EffectiveFrom : Today, Shortfall = version.ShortfallPolicy, Excess = version.ExcessPolicy, ExcessFactor = version.ExcessFactor,
                TotalRoundingDigits = version.TotalRoundingDigits,
                FixedSalaryCondition = version.FixedSalaryCondition, CustomBaseFormula = version.CustomBaseFormula, CustomExcessFormula = version.CustomExcessFormula,
                CustomOverlapReviewed = false,
                Lines = version.Components.Where(c => !PayrollCalculationService.SystemCodes.Contains(c.Code) && c.Code != "HE_SO_CONG_VUOT")
                    .OrderBy(c => c.SortOrder).Select(c => new PayrollTemplateLineForm { ComponentId = c.ComponentId, DisplayName = c.DisplayName,
                        Source = c.Source, Formula = c.Formula, DefaultValue = c.DefaultValue, RoundingDigits = c.RoundingDigits, Required = c.Required,
                        ShowOnPayslip = c.ShowOnPayslip, ShowInTable = c.ShowInTable, SortOrder = c.SortOrder }).ToList() };
        }
        return new(form, components);
    }

    public static PayrollCalculationComponent ToCalculation(PayrollTemplateComponent c) => new(c.Code, c.Group, c.Source, c.Formula, c.DefaultValue, c.Required, c.RoundingDigits);
    public async Task<long> SaveTemplate(string user, PayrollTemplateForm form, CancellationToken ct)
    {
        await RequireCompany(user, "PayrollTemplates", "Manage", ct);
        await RequireCompany(user, "PayrollTemplates", "Formula", ct);
        if (!System.Text.RegularExpressions.Regex.IsMatch(form.Code, "^[A-Z][A-Z0-9_]{0,63}$") || string.IsNullOrWhiteSpace(form.Name) || form.Name.Length > 150 || form.EffectiveFrom == default) Fail("Thông tin mẫu không hợp lệ.");
        if(form.TotalRoundingDigits is <0 or >12)Fail("Làm tròn tổng từ 0 đến 12 chữ số.");
        if(form.ExcessFactor.HasValue)Exact(form.ExcessFactor.Value);
        if (form.Lines.Count > 250 || form.Lines.Select(l => l.ComponentId).Distinct().Count() != form.Lines.Count) Fail("Thành phần trùng hoặc vượt giới hạn.");
        var policy = new PayrollWorkCreditPolicy(form.Shortfall, form.Excess, form.ExcessFactor, form.FixedSalaryCondition,
            form.CustomBaseFormula, form.CustomExcessFormula, form.CustomOverlapReviewed);
        var generated = PayrollWorkCreditPolicyCompiler.Compile(policy, formulas);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var ids = form.Lines.Select(l => l.ComponentId).ToArray();
        var components = await db.PayrollComponents.Where(c => ids.Contains(c.Id) && c.IsActive).ToDictionaryAsync(c => c.Id, ct);
        if (components.Count != ids.Length) Fail("Thành phần không tồn tại hoặc đã ngừng sử dụng.");
        var lines = new List<PayrollTemplateComponent>();
        foreach (var line in form.Lines)
        {
            var c = components[line.ComponentId];
            if (c.Code == "HE_SO_CONG_VUOT") Fail("HE_SO_CONG_VUOT dành cho chính sách công vượt.");
            if (line.Source is PayrollValueSource.System or PayrollValueSource.Attendance) Fail("Dùng biến Chốt công trực tiếp trong công thức.");
            if (string.IsNullOrWhiteSpace(line.DisplayName)) Fail("Tên hiển thị không được trống.");
            if (line.DefaultValue.HasValue) Exact(line.DefaultValue.Value);
            lines.Add(new() { ComponentId = c.Id, Code = c.Code, DisplayName = line.DisplayName.Trim(), Group = c.Group, Unit = c.Unit,
                Source = line.Source, Formula = line.Formula, DefaultValue = line.DefaultValue, Required = line.Required,
                RoundingDigits = line.RoundingDigits, ShowOnPayslip = line.ShowOnPayslip, ShowInTable = line.ShowInTable, SortOrder = line.SortOrder });
        }
        // Generated system components have a catalog identity but cannot be edited through the catalog controller.
        foreach (var definition in generated)
        {
            var system = await db.PayrollComponents.SingleOrDefaultAsync(c => c.Code == definition.Code, ct);
            if (system is null)
            {
                system = new() { Code = definition.Code, Name = definition.Code switch { "LUONG_THEO_CONG" => "Lương theo công", "TIEN_CONG_VUOT" => "Tiền công vượt", _ => "Hệ số công vượt" },
                    Group = definition.Group, Source = definition.Source, Unit = definition.Code == "HE_SO_CONG_VUOT" ? "hệ số" : "đồng", UpdatedAt = Now, UpdatedBy = user };
                db.PayrollComponents.Add(system);
            }
            lines.Add(new() { Component = system, Code = definition.Code, DisplayName = system.Name, Group = definition.Group, Source = definition.Source,
                Unit = system.Unit, Formula = definition.Formula, DefaultValue = definition.DefaultValue, RoundingDigits = definition.RoundingDigits,
                Required = true, ShowOnPayslip = definition.Group == PayrollValueGroup.Income, ShowInTable = true, SortOrder = definition.Code == "LUONG_THEO_CONG" ? -2 : -1 });
        }
        _ = calculator.ValidateTemplate(lines.Select(ToCalculation).ToArray());
        if (await db.PayrollTemplates.AnyAsync(t => t.Id != form.Id && (t.Code == form.Code || t.Name == form.Name.Trim()), ct))
            Fail("Mã hoặc tên mẫu lương đã tồn tại.");
        var row = form.Id == 0 ? new PayrollTemplate() : await db.PayrollTemplates.SingleOrDefaultAsync(t => t.Id == form.Id, ct) ?? throw new PayrollFormulaException("Không tìm thấy mẫu.");
        if (form.Id != 0) { CheckToken(row.RowVersion, form.RowVersion); if (row.Code != form.Code) Fail("Không thay mã mẫu đã tạo."); }
        else db.PayrollTemplates.Add(row);
        row.Code = form.Code; row.Name = form.Name.Trim(); row.Description = form.Description; row.IsActive = form.IsActive; row.LatestVersion++;
        var version = new PayrollTemplateVersion { Template = row, Name = row.Name, Description = row.Description, Number = row.LatestVersion, EffectiveFrom = form.EffectiveFrom,
            TotalRoundingDigits = form.TotalRoundingDigits,
            ShortfallPolicy = form.Shortfall, ExcessPolicy = form.Excess, ExcessFactor = form.ExcessFactor, FixedSalaryCondition = form.FixedSalaryCondition,
            CustomBaseFormula = form.CustomBaseFormula, CustomExcessFormula = form.CustomExcessFormula, CustomOverlapReviewed = form.CustomOverlapReviewed,
            CreatedBy = user, CreatedAt = Now, Components = lines };
        db.PayrollTemplateVersions.Add(version); await db.SaveChangesAsync(ct);
        Audit(user, "PayrollTemplateVersion", version.Id.ToString(), "Create", null, form);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return row.Id;
    }

    public async Task<object> PreviewFormula(string user, PayrollFormulaPreviewForm form, CancellationToken ct)
    {
        await RequireCompany(user, "PayrollTemplates", "Formula", ct);
        if (form.Values.Count > 256) Fail("Quá nhiều biến mẫu.");
        var expression = formulas.Compile(form.Formula);
        return new { result = expression.Evaluate(form.Values, ct), variables = expression.Variables.Order().ToArray() };
    }
}
