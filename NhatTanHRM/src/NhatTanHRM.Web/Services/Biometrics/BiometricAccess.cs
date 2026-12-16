using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricAccess(ApplicationDbContext db,AuthorizationEngineV2? authorization = null)
{
    private readonly AuthorizationEngineV2 engine = authorization ?? new(new EfAuthorizationStoreV2(db));
    public async Task<bool> AllowsCompany(string actor,string permission,CancellationToken ct)
    {
        foreach(var code in new[]{"Employees.View","Biometrics.View",permission}.Distinct())
        {
            var decision=await engine.CheckAsync(actor,code,ct);
            if(!decision.Allowed||decision.Scope?.Kind!=DataScopeV2.All)return false;
        }
        return true;
    }
    public async Task RequireCompany(string actor,string permission,CancellationToken ct)
    {if(!await AllowsCompany(actor,permission,ct))throw new UnauthorizedAccessException();}
    public async Task<bool> Allows(string actor, string permission, Employee employee, AttendanceDevice? device, CancellationToken ct)
    {
        foreach (var code in new[] {"Employees.View", "Biometrics.View", permission}.Distinct())
        {
            var decision = await engine.CheckAsync(actor, code, ct);
            if (!decision.Allowed || decision.Scope?.Allows(new(employee.EmployeeID, employee.BranchID, employee.DepartmentID)) != true)
                return false;
            if (device is not null && (device.BranchId is null && decision.Scope.Kind!=DataScopeV2.All ||
                decision.Scope.Allows(new(employee.EmployeeID, device.BranchId, employee.DepartmentID)) != true)) return false;
            if (device is not null && decision.Scope.Kind==DataScopeV2.Self && device.BranchId!=employee.BranchID) return false;
        }
        return true;
    }
    public async Task<(Employee Employee,AttendanceDevice? Device)> Require(string actor, int employeeId, string permission, int? deviceId, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(x => x.EmployeeID == employeeId, ct)
            ?? throw new UnauthorizedAccessException();
        var device = deviceId.HasValue ? await db.AttendanceDevices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == deviceId, ct) : null;
        if (deviceId.HasValue && device is null || !await Allows(actor, permission, employee, device, ct)) throw new UnauthorizedAccessException();
        return (employee,device);
    }
    public async Task<string> DeviceCode(int employeeId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var codes = await db.AttendanceEmployeeMappings.AsNoTracking().Where(x => x.EmployeeId == employeeId && x.IsActive &&
            x.EffectiveFrom <= now && (x.EffectiveTo == null || x.EffectiveTo > now)).Select(x => x.DeviceEmployeeCode).Take(2).ToListAsync(ct);
        if (codes.Count != 1 || !System.Text.RegularExpressions.Regex.IsMatch(codes[0], "^[A-Za-z0-9_-]{1,32}$"))
            throw new RequestRuleException("Cần đúng một ánh xạ mã chấm công đang hiệu lực, dài tối đa 32 ký tự.");
        if (await db.AttendanceEmployeeMappings.AnyAsync(x => x.EmployeeId != employeeId && x.DeviceEmployeeCode == codes[0] && x.IsActive &&
            x.EffectiveFrom <= now && (x.EffectiveTo == null || x.EffectiveTo > now), ct))
            throw new RequestRuleException("Mã chấm công đang liên kết nhân viên khác. Không thể ghi sinh trắc học.");
        return codes[0];
    }
    public async Task<string> DeviceCode(int employeeId,int deviceId,CancellationToken ct)
    {
        var binding=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().SingleOrDefaultAsync(x=>x.EmployeeId==employeeId&&x.DeviceId==deviceId,ct);
        if(binding!=null)return binding.DeviceEmployeeCode;
        try{return await DeviceCode(employeeId,ct);}catch(RequestRuleException){return "";}
    }
}
