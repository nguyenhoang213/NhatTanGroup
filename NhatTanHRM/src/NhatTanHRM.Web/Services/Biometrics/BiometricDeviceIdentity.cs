using System.Collections.Concurrent;
using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

/// <summary>Worker-only reservation and ownership checks. Never releases an ID after a failed sync.</summary>
public sealed class BiometricDeviceIdentity(ApplicationDbContext db,IBiometricDeviceTransport transport)
{
    private static readonly ConcurrentDictionary<int,SemaphoreSlim> gates=new();

    public async Task<AttendanceDeviceEmployeeMapping> Existing(Employee employee,AttendanceDevice device,long generation,string actor,CancellationToken ct)
    {
        var binding=await db.AttendanceDeviceEmployeeMappings.SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.EmployeeId==employee.EmployeeID,ct);
        if(binding!=null)
        {
            await Verify(binding,device,generation,ct);
            if(transport.ReadUser(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode)==null)
                throw new RequestRuleException("ID đã liên kết không còn trên máy; không tạo ID hoặc nhân viên mới khi lấy dữ liệu.");
            return binding;
        }
        var now=DateTimeOffset.UtcNow;
        var legacy=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId==employee.EmployeeID&&x.IsActive&&
            x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).ToArrayAsync(ct);
        if(legacy.Length>1)throw new RequestRuleException("Nhân viên có nhiều ID chung đang hiệu lực. Cần đối chiếu trước khi lấy dữ liệu.");
        var names=await LegacyNames(employee,legacy.SingleOrDefault()?.DeviceEmployeeCode??"",ct);
        var users=transport.ListUsers(device.IsupDeviceId!,generation);
        if(transport.Generation(device.IsupDeviceId!)!=generation)throw new RequestRuleException("Máy đã đổi phiên kết nối; đọc lại danh sách trước khi lấy dữ liệu.");
        DeviceUser? user=null;
        if(legacy.Length==1&&BiometricIdentity.TryId(legacy[0].DeviceEmployeeCode,out var numeric))
        {
            var preferred=users.Where(x=>BiometricIdentity.TryId(x.Code,out var n)&&n==numeric).ToArray();
            if(preferred.Length>1)throw new RequestRuleException("Máy có nhiều biểu diễn của cùng ID; dừng lấy dữ liệu.");
            user=preferred.SingleOrDefault();
            if(user!=null&&!names.Contains(BiometricIdentity.Normalize(user.Name)))throw new RequestRuleException("ID chung trên máy có tên khác. Mở nhập toàn bộ để đối chiếu và xác nhận đúng người.");
        }
        if(user==null)
        {
            var matching=users.Where(x=>names.Contains(BiometricIdentity.Normalize(x.Name))).ToArray();
            var allNames=await db.Employees.AsNoTracking().Select(x=>x.LastName+" "+x.FirstName).ToArrayAsync(ct);
            if(matching.Length!=1||allNames.Count(x=>BiometricIdentity.Normalize(x)==BiometricIdentity.Normalize(employee.LastName+" "+employee.FirstName)||BiometricIdentity.Normalize(BiometricIdentity.Name(x))==BiometricIdentity.Normalize(BiometricIdentity.Name(employee)))>1&&
                BiometricIdentity.Normalize(matching[0].Name)!=BiometricIdentity.Normalize(BiometricIdentity.LegacyName(employee)))
                throw new RequestRuleException("Chưa tìm được duy nhất nhân viên này trên máy. Mở nhập toàn bộ để đối chiếu; không tự cấp ID mới.");
            user=matching[0];
        }
        binding=await BiometricImportIdentity.Bind(db,employee,device,user,actor,true,ct);
        await Verify(binding,device,generation,ct);return binding;
    }

    public async Task<AttendanceDeviceEmployeeMapping> Reserve(Employee employee,AttendanceDevice device,long generation,CancellationToken ct)
    {
        var gate=gates.GetOrAdd(device.Id,_=>new(1));
        await gate.WaitAsync(ct);
        AttendanceDeviceEmployeeMapping binding;
        try
        {
            // The exclusive device application lock serializes allocation across Workers;
            // UNIQUE constraints are the final guard. Serializable also range-locks the
            // shared attendance history while reading occupied IDs, blocking live ingestion
            // and unrelated devices during batch sync. Those reads need no retained locks.
            await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct):null;
            if(db.Database.IsSqlServer())
            {
                var resource="Biometrics.DeviceIdentity."+device.Id;
                await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000; IF @result<0 THROW 51110,'Device ID allocation is busy.',1;",ct);
            }
            binding=await db.AttendanceDeviceEmployeeMappings.SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.EmployeeId==employee.EmployeeID,ct) ?? null!;
            if(binding==null)
            {
                var now=DateTimeOffset.UtcNow;
                var legacy=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId==employee.EmployeeID&&x.IsActive&&
                    x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).ToListAsync(ct);
                if(legacy.Count>1)throw new RequestRuleException("Nhân viên có nhiều ID chung đang hiệu lực. Cần xử lý xung đột trước khi đồng bộ.");
                var users=transport.ListUsers(device.IsupDeviceId!,generation);
                if(transport.Generation(device.IsupDeviceId!)!=generation)throw new RequestRuleException("Máy đã kết nối lại trong khi kiểm tra ID; chưa cấp ID.");
                var occupied=users.Where(x=>BiometricIdentity.TryId(x.Code,out _)).Select(x=>int.Parse(x.Code,System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
                var bindings=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().Where(x=>x.DeviceId==device.Id).ToArrayAsync(ct);
                var reserved=bindings.Select(x=>x.NumericId).ToList();
                occupied.UnionWith(reserved);
                // Never reuse an ID present in database history or in a global binding.
                var historical=await db.AttendanceEvents.AsNoTracking().Where(x=>x.DeviceId==device.Id&&x.DeviceEmployeeCode!=null).Select(x=>x.DeviceEmployeeCode!).Distinct().ToListAsync(ct);
                historical.AddRange(await db.AttendanceEmployeeMappings.AsNoTracking().Select(x=>x.DeviceEmployeeCode).ToListAsync(ct));
                foreach(var code in historical)if(BiometricIdentity.TryId(code,out var value))occupied.Add(value);
                var preferred=legacy.SingleOrDefault()?.DeviceEmployeeCode;
                if(device.IsupDeviceId=="MCCTEST"&&preferred==null)
                {
                    var productionCodes=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId==employee.EmployeeID&&x.DeviceId!=device.Id&&x.State=="UserVerified")
                        .Select(x=>x.DeviceEmployeeCode).Distinct().ToArrayAsync(ct);
                    if(productionCodes.Length!=1)throw new RequestRuleException("Chờ xác nhận ID chung trên máy thật trước khi đồng bộ MCCTEST; không tự cấp ID riêng cho máy test.");
                    preferred=productionCodes[0];
                }
                int numeric;
                string codeToUse;
                string? legacyName=null;
                var names=await LegacyNames(employee,preferred??"",ct);
                // A verified ID belonging to another employee is occupied, even when the
                // display name is identical. Never adopt it for this employee. Unknown or
                // conflicting homonyms remain candidates so ambiguity still blocks writes.
                var namedUsers=users.Where(u=>names.Contains(BiometricIdentity.Normalize(u.Name))&&
                    !bindings.Any(b=>b.EmployeeId!=employee.EmployeeID&&b.State=="UserVerified"&&BiometricIdentity.Owns(b,u))).ToArray();
                var preferredPresent=preferred!=null&&BiometricIdentity.TryId(preferred,out var preferredNumber)&&users.Any(u=>BiometricIdentity.TryId(u.Code,out var n)&&n==preferredNumber);
                if(device.IsupDeviceId=="MCCTEST"&&preferred!=null)
                {
                    if(!BiometricIdentity.TryId(preferred,out var commonNumber))throw new RequestRuleException("ID chung không hợp lệ; chưa cấp ID cho máy test.");
                    if(namedUsers.Any(x=>!BiometricIdentity.TryId(x.Code,out var candidate)||candidate!=commonNumber))
                        throw new RequestRuleException("Nhân viên trên máy test đang dùng ID khác ID chung; dừng để đối chiếu, không tự nhận ID cũ.");
                }
                if(!preferredPresent&&namedUsers.Length>0)
                {
                    var allNames=await db.Employees.AsNoTracking().Select(x=>x.LastName+" "+x.FirstName).ToListAsync(ct);
                    var homonyms=allNames.Count(n=>BiometricIdentity.Normalize(n)==BiometricIdentity.Normalize(employee.LastName+" "+employee.FirstName)||BiometricIdentity.Normalize(BiometricIdentity.Name(n))==BiometricIdentity.Normalize(BiometricIdentity.Name(employee)));
                    if(namedUsers.Length!=1||!BiometricIdentity.TryId(namedUsers[0].Code,out numeric)||reserved.Contains(numeric)||
                        homonyms>1&&BiometricIdentity.Normalize(namedUsers[0].Name)!=BiometricIdentity.Normalize(BiometricIdentity.LegacyName(employee)))
                        throw new RequestRuleException("Tên/ID trên máy chưa xác định được duy nhất hoặc đã thuộc nhân viên khác trong database. Dừng, không tự chọn hoặc ghi đè.");
                    codeToUse=namedUsers[0].Code;legacyName=namedUsers[0].Name;
                }
                else if(preferred!=null)
                {
                    if(!BiometricIdentity.TryId(preferred,out numeric))throw new RequestRuleException("ID đã ánh xạ không hợp lệ. Không tự thay hoặc cấp lại ID.");
                    if(reserved.Contains(numeric))throw new RequestRuleException("ID đã được giữ cho nhân viên khác trên máy này. Không ghi đè.");
                    var otherGlobalIds=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId!=employee.EmployeeID&&x.IsActive&&
                        x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).Select(x=>x.DeviceEmployeeCode).ToListAsync(ct);
                    if(otherGlobalIds.Any(x=>BiometricIdentity.TryId(x,out var otherId)&&otherId==numeric))throw new RequestRuleException("ID chung trùng nhân viên khác, kể cả biểu diễn có số 0 ở đầu. Dừng đồng bộ.");
                    var remote=users.Where(x=>BiometricIdentity.TryId(x.Code,out var n)&&n==numeric).ToList();
                    if(remote.Count>1)throw new RequestRuleException("Máy có nhiều biểu diễn của cùng ID. Cần xử lý trùng ID trước.");
                    if(remote.Count==1&&names.Contains(BiometricIdentity.Normalize(remote[0].Name)))legacyName=remote[0].Name;
                    codeToUse=remote.Count==1?remote[0].Code:preferred;
                }
                else
                {
                    numeric=BiometricIdentity.NextId(occupied);
                    codeToUse=numeric.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    // A final point lookup closes stale/incomplete-list races before reservation.
                    if(transport.ReadUser(device.IsupDeviceId!,generation,codeToUse)!=null)
                        throw new RequestRuleException("ID vừa chọn đã tồn tại trên máy. Dừng cấp ID để đối chiếu, không ghi đè.");
                }
                binding=new(){DeviceId=device.Id,EmployeeId=employee.EmployeeID,DeviceEmployeeCode=codeToUse,NumericId=numeric,
                    IdentityName=BiometricIdentity.Name(employee),AcceptedLegacyName=legacyName,FromLegacyMapping=preferred!=null,
                    EffectiveFrom=legacyName!=null&&legacy.Count==1&&BiometricIdentity.TryId(preferred,out var priorId)&&priorId==numeric?legacy[0].EffectiveFrom:now};
                db.AttendanceDeviceEmployeeMappings.Add(binding);
                await db.SaveChangesAsync(ct);
            }
            if(tx!=null)await tx.CommitAsync(ct);
        }
        finally{gate.Release();}
        // Reservation was committed first; ownership conflicts and timeouts retain it for retry.
        await Verify(binding,device,generation,ct);
        return binding;
    }

    public async Task Verify(AttendanceDeviceEmployeeMapping binding,AttendanceDevice device,long generation,CancellationToken ct)
    {
        if(binding.State=="Cleared")throw new RequestRuleException("Máy test đã được xóa ID theo yêu cầu; liên kết cũ chỉ giữ cho lịch sử. Cần đối chiếu ID chung trước khi tạo lại.");
        var user=transport.ReadUser(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode);
        if(user!=null&&!BiometricIdentity.Owns(binding,user)&&binding.FromLegacyMapping)
        {
            var employee=await db.Employees.AsNoTracking().SingleAsync(x=>x.EmployeeID==binding.EmployeeId,ct);
            var current=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId==binding.EmployeeId&&x.IsActive&&
                x.EffectiveFrom<=DateTimeOffset.UtcNow&&(x.EffectiveTo==null||x.EffectiveTo>DateTimeOffset.UtcNow)).Select(x=>x.DeviceEmployeeCode).ToListAsync(ct);
            if(current.Count==1&&BiometricIdentity.TryId(current[0],out var number)&&number==binding.NumericId&&
                (await LegacyNames(employee,current[0],ct)).Contains(BiometricIdentity.Normalize(user.Name)))
                binding.AcceptedLegacyName=user.Name;
        }
        if(user!=null&&!BiometricIdentity.Owns(binding,user))
        {
            binding.State="Conflict";binding.Message="ID "+binding.DeviceEmployeeCode+" trên máy có tên \""+user.Name[..Math.Min(user.Name.Length,100)]+"\" chưa khớp hồ sơ hoặc chưa xác minh được chủ sở hữu. Không ghi đè, kể cả khi đã chọn thay mẫu.";
            await db.SaveChangesAsync(ct);
            throw new RequestRuleException(binding.Message);
        }
        if(user!=null)
        {
            binding.State="UserVerified";binding.VerifiedAt=DateTimeOffset.UtcNow;binding.Message="Đã xác minh nhân viên và ID trên thiết bị.";
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task EnsureUser(AttendanceDeviceEmployeeMapping binding,AttendanceDevice device,long generation,CancellationToken ct)
    {
        await Verify(binding,device,generation,ct);
        if(transport.ReadUser(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode)==null)
        {
            var employee=await db.Employees.AsNoTracking().SingleAsync(x=>x.EmployeeID==binding.EmployeeId,ct);
            binding.IdentityName=BiometricIdentity.Name(employee);await db.SaveChangesAsync(ct);
            transport.EnsureUser(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode,binding.IdentityName);
        }
        await Verify(binding,device,generation,ct);
        if(transport.ReadUser(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode)==null)
            throw new RequestRuleException("Chưa xác nhận tạo nhân viên trên máy. ID đã cấp vẫn được giữ để thử lại.");
    }

    private async Task<HashSet<string>> LegacyNames(Employee employee,string code,CancellationToken ct)
    {
        var names=new HashSet<string>(StringComparer.Ordinal){BiometricIdentity.Normalize(employee.LastName+" "+employee.FirstName),BiometricIdentity.Normalize(BiometricIdentity.Name(employee)),BiometricIdentity.Normalize(BiometricIdentity.LegacyName(employee))};
        // Retain the name aliases explicitly confirmed during the user's roster import.
        var audits=await db.AuditLogs.AsNoTracking().Where(x=>x.EntityName=="AttendanceMappingImport"&&x.NewValues!=null).OrderByDescending(x=>x.AuditLogID).Take(20).Select(x=>x.NewValues!).ToListAsync(ct);
        foreach(var audit in audits)
        {
            try
            {
                using var doc=JsonDocument.Parse(audit);
                if(!doc.RootElement.TryGetProperty("SourceAssignments",out var rows))continue;
                foreach(var row in rows.EnumerateArray())
                    if(row.TryGetProperty("Code",out var id)&&id.GetString()==code&&row.TryGetProperty("EmployeeId",out var person)&&person.GetInt32()==employee.EmployeeID&&
                        row.TryGetProperty("MatchMethod",out var method)&&method.GetString()=="User-confirmed name alias"&&row.TryGetProperty("SourceNames",out var aliases))
                        foreach(var alias in aliases.EnumerateArray())names.Add(BiometricIdentity.Normalize(alias.GetString()));
            }
            catch(JsonException){/* Unrelated historical audits never authorize a name alias. */}
        }
        return names;
    }
}
