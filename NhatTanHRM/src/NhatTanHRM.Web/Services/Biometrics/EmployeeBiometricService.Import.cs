using System.ComponentModel.DataAnnotations;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class EmployeeBiometricService
{
    public async Task<BiometricImportPage> ImportPage(string actor,int? employeeId,int? deviceId,CancellationToken ct)
    {
        if(employeeId==null)
        {
            await access.RequireCompany(actor,"Biometrics.Sync",ct);
            employeeId=await db.Employees.AsNoTracking().OrderBy(x=>x.EmployeeID).Select(x=>(int?)x.EmployeeID).FirstOrDefaultAsync(ct);
        }
        if(employeeId==null)throw new RequestRuleException("Cần có ít nhất một hồ sơ nhân viên để bắt đầu đối chiếu thiết bị.");
        var(person,_)=await access.Require(actor,employeeId.Value,"Biometrics.Sync",deviceId,ct);
        await access.Require(actor,person.EmployeeID,"Biometrics.Register",deviceId,ct);
        var all=await access.AllowsCompany(actor,"Biometrics.Sync",ct)&&await access.AllowsCompany(actor,"Biometrics.Register",ct);
        var people=all?await db.Employees.AsNoTracking().OrderBy(x=>x.EmployeeCode).Select(x=>new BiometricImportEmployee(x.EmployeeID,x.EmployeeCode,x.LastName+" "+x.FirstName)).ToArrayAsync(ct):
            [new BiometricImportEmployee(person.EmployeeID,person.EmployeeCode,person.LastName+" "+person.FirstName)];
        return new(person.EmployeeID,deviceId,all,all&&await access.AllowsCompany(actor,"Employees.Create",ct),people,await Devices(actor,person.EmployeeID,ct));
    }

    public async Task<BiometricOperationView> ReadUsers(string actor,BiometricCommandForm form,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);await access.RequireCompany(actor,"Biometrics.Register",ct);
        form.FingerSlot=0;return await Create(actor,"ReadUsers",form,ct);
    }

    private async Task<BiometricOperation> ImportOperation(string actor,int employeeId,Guid id,string kind,CancellationToken ct)
    {
        var op=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.ActorUserId==actor&&x.EmployeeId==employeeId&&x.Kind==kind,ct)
            ??throw new UnauthorizedAccessException();
        await access.Require(actor,employeeId,"Biometrics.Register",op.DeviceId,ct);
        await access.Require(actor,employeeId,"Biometrics.Sync",op.DeviceId,ct);return op;
    }

    public async Task<BiometricInventoryPerson[]> InventoryPreview(string actor,int employeeId,Guid id,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);await access.RequireCompany(actor,"Biometrics.Register",ct);
        var op=await ImportOperation(actor,employeeId,id,"ReadUsers",ct);
        if(op.State!="Completed"||op.ResultJson==null)throw new RequestRuleException("Danh sách trên máy chưa đọc xong.");
        if(op.CreatedAt<DateTimeOffset.UtcNow.AddMinutes(-10))throw new RequestRuleException("Danh sách đã hết hạn. Đọc lại từ máy trước khi nhập.");
        var users=JsonSerializer.Deserialize<BiometricInventory>(op.ResultJson)!.Users;
        var employees=await db.Employees.AsNoTracking().ToArrayAsync(ct);
        var byId=employees.ToDictionary(x=>x.EmployeeID);
        var bindings=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().Where(x=>x.DeviceId==op.DeviceId).ToDictionaryAsync(x=>x.NumericId,ct);
        var now=DateTimeOffset.UtcNow;
        var globals=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.IsActive&&x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).ToArrayAsync(ct);
        var aliases=new HashSet<string>(StringComparer.Ordinal);
        foreach(var audit in await db.AuditLogs.AsNoTracking().Where(x=>x.EntityName=="AttendanceMappingImport"&&x.NewValues!=null).OrderByDescending(x=>x.AuditLogID).Take(20).Select(x=>x.NewValues!).ToArrayAsync(ct))
        {
            try
            {
                using var document=JsonDocument.Parse(audit);
                if(!document.RootElement.TryGetProperty("SourceAssignments",out var rows))continue;
                foreach(var row in rows.EnumerateArray())
                    if(row.TryGetProperty("MatchMethod",out var method)&&method.GetString()=="User-confirmed name alias"&&row.TryGetProperty("Code",out var code)&&
                        BiometricIdentity.TryId(code.GetString(),out var number)&&row.TryGetProperty("EmployeeId",out var person)&&row.TryGetProperty("SourceNames",out var names))
                        foreach(var name in names.EnumerateArray())aliases.Add(person.GetInt32()+"|"+number+"|"+BiometricIdentity.Normalize(name.GetString()));
            }
            catch(JsonException){ }
        }
        var canCreate=await access.AllowsCompany(actor,"Employees.Create",ct);
        return users.Select(user=>
        {
            if(!BiometricIdentity.TryId(user.Code,out var number)||string.IsNullOrWhiteSpace(user.Name))
                return new BiometricInventoryPerson(user.Code,user.Name,null,"ID hoặc tên chưa hợp lệ; không tự nhập.",false,true);
            var name=BiometricIdentity.Normalize(user.Name);
            if(bindings.TryGetValue(number,out var binding)&&byId.ContainsKey(binding.EmployeeId))
            {
                var owned=BiometricIdentity.Owns(binding,user);
                return new(user.Code,user.Name,binding.EmployeeId,owned?"Đã có liên kết đúng theo thiết bị.":"Tên trên máy đã thay đổi; cần đối chiếu và xác nhận.",false,!owned);
            }
            var global=globals.Where(x=>BiometricIdentity.TryId(x.DeviceEmployeeCode,out var n)&&n==number).Select(x=>x.EmployeeId).Distinct().ToArray();
            if(global.Length==1&&byId.TryGetValue(global[0],out var person)&&
                (name==BiometricIdentity.Normalize(person.LastName+" "+person.FirstName)||name==BiometricIdentity.Normalize(BiometricIdentity.Name(person))||name==BiometricIdentity.Normalize(BiometricIdentity.LegacyName(person))||aliases.Contains(person.EmployeeID+"|"+number+"|"+name)))
                return new(user.Code,user.Name,person.EmployeeID,"Khớp ID và tên hoặc tên đã được xác nhận trước đó.",false);
            var matches=employees.Where(x=>name==BiometricIdentity.Normalize(x.LastName+" "+x.FirstName)||name==BiometricIdentity.Normalize(BiometricIdentity.Name(x))||name==BiometricIdentity.Normalize(BiometricIdentity.LegacyName(x))).ToArray();
            if(matches.Length==1)return new(user.Code,user.Name,matches[0].EmployeeID,"Khớp duy nhất theo tên, đã bỏ dấu khi đối chiếu.",false);
            var duplicated=users.Count(x=>BiometricIdentity.Normalize(x.Name)==name)>1;
            var validNew=canCreate&&!duplicated&&matches.Length==0&&ValidImportName(user.Name);
            return new(user.Code,user.Name,null,validNew?"Chưa có hồ sơ; có thể tạo nhân viên mới sau khi xem lại.":"Cần chọn đúng nhân viên và xác nhận liên kết; không tự ghép tên gần giống.",validNew,true);
        }).ToArray();
    }

    public async Task<BiometricOperationView> Pull(string actor,BiometricPullForm form,CancellationToken ct)
    {
        var(employee,device)=await access.Require(actor,form.EmployeeId,"Biometrics.Register",form.DeviceId,ct);
        await access.Require(actor,form.EmployeeId,"Biometrics.Sync",form.DeviceId,ct);
        return await QueuePull(actor,employee,device!,form,null,ct);
    }
    private async Task<BiometricOperationView> QueuePull(string actor,Employee employee,AttendanceDevice device,BiometricPullForm form,Guid? parent,CancellationToken ct)
    {
        if(!form.Fingerprints&&!form.Face||form.ClientRequestId==Guid.Empty)throw new RequestRuleException("Chọn dữ liệu cần lấy và gửi mã yêu cầu hợp lệ.");
        var slots=Enumerable.Range(form.Face?0:1,form.Fingerprints?(form.Face?11:10):1).ToArray();
        if(form.Slots!=null)
        {
            if(form.Slots.Length is <1 or >11||form.Slots.Distinct().Count()!=form.Slots.Length||form.Slots.Any(x=>!slots.Contains(x)))
                throw new RequestRuleException("Vị trí mẫu được chọn không hợp lệ hoặc không khớp loại dữ liệu cần lấy.");
            slots=form.Slots.Order().ToArray();
        }
        if(!employee.isActive||device is not {IsActive:true,IsRegistered:true}||string.IsNullOrWhiteSpace(device.IsupDeviceId))throw new RequestRuleException("Nhân viên hoặc thiết bị không hoạt động.");
        var previous=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==form.ClientRequestId,ct);
        if(previous!=null)
        {
            if(previous.Kind!="Pull"||previous.EmployeeId!=employee.EmployeeID||previous.DeviceId!=device.Id)throw new RequestRuleException("Mã yêu cầu đã được dùng cho thao tác khác.");
            var priorPlan=previous.ResultJson==null?null:JsonSerializer.Deserialize<BiometricPullPlan>(previous.ResultJson);
            if(previous.ConfirmOverwrite!=form.ConfirmOverwrite||priorPlan==null||!priorPlan.ExpectedRevisions.Keys.Order().SequenceEqual(slots.Order()))
                throw new RequestRuleException("Yêu cầu hoặc danh sách này đã được dùng với lựa chọn khác. Đọc lại từ máy để bắt đầu lượt mới.");
            if(previous.State=="Queued")await worker.Notify(previous.Id,actor,ct);return View(previous);
        }
        var samples=await db.EmployeeBiometricTemplates.AsNoTracking().Where(x=>x.EmployeeId==employee.EmployeeID&&slots.Contains(x.FingerSlot)).ToArrayAsync(ct);
        if(samples.Any(x=>x.DeletionRequested))throw new RequestRuleException("Có mẫu đang được xóa. Hoàn tất xóa trước khi lấy dữ liệu lại từ máy.");
        var plan=new BiometricPullPlan {InventoryId=parent,ExpectedRevisions=slots.ToDictionary(x=>x,x=>samples.SingleOrDefault(s=>s.FingerSlot==x&&!s.IsDeleted)?.Revision??0),
            ExpectedStoredRevisions=slots.ToDictionary(x=>x,x=>samples.SingleOrDefault(s=>s.FingerSlot==x)?.Revision??0)};
        var op=new BiometricOperation {EmployeeId=employee.EmployeeID,DeviceId=device.Id,FingerSlot=0,Kind="Pull",ActorUserId=actor,
            ClientRequestId=form.ClientRequestId,ConfirmOverwrite=form.ConfirmOverwrite,ResultJson=JsonSerializer.Serialize(plan),
            AutoDispatch=true,ExpiresAt=DateTimeOffset.MaxValue,
            DeviceEmployeeCode=await access.DeviceCode(employee.EmployeeID,device.Id,ct),Message="Đang chờ lấy mẫu đã lưu trên máy; không ghi dữ liệu xuống thiết bị."};
        db.BiometricOperations.Add(op);Audit(db,op);await db.SaveChangesAsync(ct);await worker.Notify(op.Id,actor,ct);return View(op);
    }

    public async Task<object> PullResults(string actor,int employeeId,Guid id,CancellationToken ct)
    {
        var op=await ImportOperation(actor,employeeId,id,"Pull",ct);
        var plan=op.ResultJson==null?new BiometricPullPlan():JsonSerializer.Deserialize<BiometricPullPlan>(op.ResultJson)!;
        return new {operation=View(op),results=plan.Results.Values.OrderBy(x=>x.Slot)};
    }

    public async Task<object[]> ImportUsers(string actor,int employeeId,BiometricImportForm form,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);await access.RequireCompany(actor,"Biometrics.Register",ct);
        if(!form.Fingerprints&&!form.Face)throw new RequestRuleException("Chọn vân tay hoặc khuôn mặt cần lấy trước khi nhập nhân viên.");
        if(form.People.Count is <1 or >500||form.People.Select(x=>x.Code).Distinct().Count()!=form.People.Count)
            throw new RequestRuleException("Chọn từ 1 đến 500 ID khác nhau cho mỗi lần nhập.");
        var inventory=await ImportOperation(actor,employeeId,form.InventoryId,"ReadUsers",ct);
        var preview=await InventoryPreview(actor,employeeId,form.InventoryId,ct);
        var device=await db.AttendanceDevices.AsNoTracking().SingleAsync(x=>x.Id==inventory.DeviceId,ct);
        var results=new List<object>();
        foreach(var selection in form.People)
        {
            try
            {
                var source=preview.SingleOrDefault(x=>x.Code==selection.Code)??throw new RequestRuleException("ID không nằm trong danh sách đã đọc từ máy.");
                Employee person;
                if(selection.EmployeeId==-1)
                {
                    await access.RequireCompany(actor,"Employees.Create",ct);
                    if(!selection.ConfirmIdentity)throw new RequestRuleException("Cần xác nhận tạo hồ sơ mới từ ID/tên đã chọn.");
                    person=await CreateImportedEmployee(actor,device,new(source.Code,source.Name),selection.FullName,ct);
                }
                else
                {
                    (person,_)=await access.Require(actor,selection.EmployeeId,"Biometrics.Register",device.Id,ct);
                    await access.Require(actor,person.EmployeeID,"Biometrics.Sync",device.Id,ct);
                }
                var trusted=source.EmployeeId==person.EmployeeID&&!source.RequiresConfirmation;
                if(!trusted&&!selection.ConfirmIdentity)throw new RequestRuleException("Cần xác nhận liên kết giữa ID trên máy và nhân viên đã chọn.");
                await BiometricImportIdentity.Bind(db,person,device,new(source.Code,source.Name),actor,trusted||selection.ConfirmIdentity,ct);
                var op=await QueuePull(actor,person,device,new(){EmployeeId=person.EmployeeID,DeviceId=device.Id,ClientRequestId=ImportRequestId(inventory.Id,person.EmployeeID),
                    Fingerprints=form.Fingerprints,Face=form.Face,ConfirmOverwrite=form.ConfirmOverwrite},inventory.Id,ct);
                results.Add(new {code=selection.Code,employeeId=person.EmployeeID,operation=op,message="Đã đối chiếu nhân viên; đang lấy dữ liệu từ máy."});
            }
            catch(Exception error)when(error is RequestRuleException or UnauthorizedAccessException or DbUpdateException)
            {
                db.ChangeTracker.Clear();
                results.Add(new {code=selection.Code,employeeId=0,operation=(BiometricOperationView?)null,
                    message=error is RequestRuleException rule?rule.Message:error is UnauthorizedAccessException?"Không đủ quyền nhập nhân viên này.":"Dữ liệu hoặc ID đã thay đổi đồng thời. Dừng dòng này để đối chiếu; không ghi đè."});
            }
        }
        return results.ToArray();
    }
    private static bool ValidImportName(string name)
    {
        var parts=name.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return parts.Length>=2&&parts[^1].Length<=50&&string.Join(' ',parts[..^1]).Length<=50;
    }
    private static Guid ImportRequestId(Guid inventory,int employeeId)
    {
        // Stable per reviewed inventory/employee so a lost HTTP response cannot duplicate
        // imports. ParentOperationId retains its existing one-command-per-device meaning.
        Span<byte> input=stackalloc byte[20];inventory.TryWriteBytes(input);BinaryPrimitives.WriteInt32LittleEndian(input[16..],employeeId);
        Span<byte> digest=stackalloc byte[32];SHA256.HashData(input,digest);return new(digest[..16]);
    }
    private async Task<Employee> CreateImportedEmployee(string actor,AttendanceDevice device,DeviceUser source,string? proposedName,CancellationToken ct)
    {
        var name=string.Join(' ',(proposedName??source.Name).Split(' ',StringSplitOptions.RemoveEmptyEntries));
        if(!BiometricIdentity.TryId(source.Code,out var numeric)||!ValidImportName(name))throw new RequestRuleException("Cần nhập đầy đủ họ và tên hợp lệ để tạo nhân viên mới.");
        await using var codeLock=await EmployeeCodeAllocationLock.Acquire(db,ct);
        await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
        // Replay is identified by the device's actual ID, independently of the business code.
        var mapped=await db.AttendanceDeviceEmployeeMappings.SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.NumericId==numeric,ct);
        var existing=mapped==null?null:await db.Employees.SingleAsync(x=>x.EmployeeID==mapped.EmployeeId,ct);
        if(existing!=null)
        {
            if(BiometricIdentity.Normalize(existing.LastName+" "+existing.FirstName)!=BiometricIdentity.Normalize(name)||
                !await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==device.Id&&x.EmployeeId==existing.EmployeeID&&x.NumericId==numeric,ct))
                throw new RequestRuleException("Mã nhập đã tồn tại nhưng chưa khớp hồ sơ; cần chọn nhân viên đã có để đối chiếu.");
            if(tx!=null)await tx.CommitAsync(ct);return existing;
        }
        var names=await db.Employees.AsNoTracking().Select(x=>x.LastName+" "+x.FirstName).ToArrayAsync(ct);
        if(names.Any(x=>BiometricIdentity.Normalize(x)==BiometricIdentity.Normalize(name)))throw new RequestRuleException("Đã có nhân viên cùng tên. Chọn đúng hồ sơ đã có để tránh tạo trùng.");
        var code=await BusinessCodeGenerator.NextAsync(db.Employees.IgnoreQueryFilters().Select(x=>x.EmployeeCode),"NV",6,ct);
        var parts=name.Split(' ');var person=new Employee {EmployeeCode=code,FirstName=parts[^1],LastName=string.Join(' ',parts[..^1]),BranchID=device.BranchId,isActive=true};
        Validator.ValidateObject(person,new ValidationContext(person),true);
        db.Employees.Add(person);await db.SaveChangesAsync(ct);
        await BiometricImportIdentity.Bind(db,person,device,source,actor,true,ct);
        if(tx!=null)await tx.CommitAsync(ct);return person;
    }
}
