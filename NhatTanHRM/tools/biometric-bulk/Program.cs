using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.Biometrics;

// Explicit operator tool. Never runs on startup, never calls SDK, seeds or changes grants.
Console.OutputEncoding=Encoding.UTF8;
if(args.Length==0)throw new ArgumentException("Modes: model, adopt <checkpoint>, verify [batchId], retry <batchId> <requestId>, status <batchId>");
await using var db=new ApplicationDbContextFactory().CreateDbContext([]);
if(args[0]=="model")
{
    var pending=db.Database.HasPendingModelChanges();Console.WriteLine("PendingModelChanges="+pending);
    if(pending)throw new Exception("Model differs from migration snapshot.");return;
}
var settings=new ConfigurationBuilder().SetBasePath(Path.GetFullPath("src/NhatTanHRM.Web")).AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json",true).AddUserSecrets(typeof(ApplicationDbContext).Assembly,true).AddEnvironmentVariables().Build();
var user=await db.Users.AsNoTracking().SingleAsync(x=>x.NormalizedUserName==settings["AdminAccount:UserName"]!.ToUpper());
if(!user.isActive||user.LockoutEnd>DateTimeOffset.UtcNow||new PasswordHasher<ApplicationUser>().VerifyHashedPassword(user,user.PasswordHash!,settings["AdminAccount:Password"]!)==PasswordVerificationResult.Failed)throw new Exception("Credential precheck failed.");
var access=new BiometricAccess(db);await access.RequireCompany(user.Id,"Biometrics.Sync",default);
var service=new EmployeeBiometricService(db,access,new NoDispatch());
void Print(object value)=>Console.WriteLine(JsonSerializer.Serialize(value));
if(args[0]=="retry-confirmed-replacement-serial")
{
    var results=new List<object>();
    foreach(var deviceId in new[]{9,16})
    {
        await using var gate=await BiometricDeviceCommandLock.Acquire(db,deviceId,default);
        var op=await db.BiometricOperations.Where(x=>x.ActorUserId==user.Id&&x.DeviceId==deviceId&&x.Kind=="ReplaceDeviceUser"&&x.State=="Failed"&&x.ConfirmOverwrite&&
            (x.Message.StartsWith("Serial đọc trực tiếp không khớp")||x.Message.StartsWith("Phiên hoặc serial thiết bị đã thay đổi"))).OrderByDescending(x=>x.CreatedAt).FirstOrDefaultAsync();
        if(op==null)continue;
        foreach(var permission in new[]{"Biometrics.Delete","Biometrics.Sync","Biometrics.Register"})await access.Require(user.Id,op.EmployeeId,permission,op.DeviceId,default);
        var plan=JsonSerializer.Deserialize<DeviceUserReplacementPlan>(op.ResultJson!)!;
        if(plan.Stage!="DeleteRequested"||plan.SourceBindingReleased||await access.DeviceCode(op.EmployeeId,op.DeviceId,default)!=plan.Code)throw new Exception("Replacement state/code changed; inspect before retry.");
        var current=await db.EmployeeBiometricTemplates.Where(x=>x.EmployeeId==op.EmployeeId&&!x.IsDeleted&&!x.DeletionRequested).ToDictionaryAsync(x=>x.FingerSlot,x=>x.Revision);
        if(current.Count!=plan.Versions.Count||current.Any(x=>!plan.Versions.TryGetValue(x.Key,out var revision)||revision!=x.Value))throw new Exception("Central samples changed; fresh consent required.");
        op.State="Queued";op.ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(5);op.NextAttemptAt=DateTimeOffset.UtcNow;
        op.Message="Tiếp tục đúng yêu cầu thay người đã xác nhận sau sửa so khớp serial đầy đủ/rút gọn; đọc lại máy trước khi xóa.";
        EmployeeBiometricService.Audit(db,op);await db.SaveChangesAsync();results.Add(new{op.Id,op.DeviceId,op.EmployeeId,plan.Code,plan.OldName,plan.NewName});
    }
    Print(results);return;
}
if(args[0]=="repair-requested-attendance-ids")
{
    Print(await AttendanceMappingRepair.Run(db,access,user));return;
}
if(args[0]=="nguyet-dong-tru-id")
{
    Print(new{operations=await new BiometricUserIdChange(db,access).Queue(user.Id,1085,13,"206",default),commonId="206"});return;
}
if(args[0]=="discard-nguyet-old-test-id")
{
    var operations=await new BiometricUserIdChange(db,access).Queue(user.Id,1085,13,"206",default,true);
    if(operations.Length==0)
    {
        await access.RequireCompany(user.Id,"Biometrics.Delete",default);
        await using var commandLock=await BiometricDeviceCommandLock.Acquire(db,22,default);
        var cleanup=await db.BiometricOperations.SingleAsync(x=>x.Id==Guid.Parse("1b8aea50-e082-45ba-832d-25a451d7b125")&&x.ActorUserId==user.Id&&x.EmployeeId==1085&&x.DeviceId==22);
        var plan=JsonSerializer.Deserialize<BiometricUserIdChange.Plan>(cleanup.ResultJson!)!;
        if(!plan.DiscardOldTestProfile||!plan.SourceBindingReleased||plan.SourceCode!="23"||plan.TargetCode!="206")throw new Exception("Confirmed cleanup plan changed.");
        cleanup.State="Queued";cleanup.NextAttemptAt=DateTimeOffset.UtcNow;EmployeeBiometricService.Audit(db,cleanup);await db.SaveChangesAsync();operations=[cleanup.Id];
    }
    Print(new{operations,commonId="206",discardOldTestId="23"});return;
}
if(args[0] is "prepare-requested-employee-deletion" or "finish-requested-employee-deletion")
{
    Print(await RequestedEmployeeDeletion.Run(db,access,user,args[0]=="finish-requested-employee-deletion"));return;
}
if(args[0]=="resume-mcctest-sync")
{
    var result=await new BiometricTestUserReset(db,access).Resume(user.Id,Guid.Parse(args[1]),default);
    Print(result);return;
}
if(args[0]=="clear-mcctest-users")
{
    if(args.Length!=2||args[1]!="DELETE-MCCTEST-USERS")throw new ArgumentException("Explicit MCCTEST user deletion confirmation required.");
    var operation=await new BiometricTestUserReset(db,access).Queue(user.Id,Guid.Parse("b4e0c612-cbdf-4bed-a79b-90c29232e1b3"),default);
    Print(new{operationId=operation.Id,state=operation.State,deviceId=operation.DeviceId,centralDataDeleted=false});return;
}
if(args[0]=="adopt-production-common-ids")
{
    var apply=args.Length>1&&args[1]=="apply";
    var employeeFilter=args.Length>2&&args[2]!="all"?int.Parse(args[2]):(int?)null;
    var removeUnused=args.Length>3&&args[3]=="remove-unused";
    var result=await new BiometricCommonIdentity(db,access).AdoptProduction(user.Id,apply,default,employeeFilter,removeUnused,args.Contains("reserve-missing"));
    Print(new{applied=apply,employees=result.Length,added=result.Count(x=>x.Added),removedReservations=result.Sum(x=>x.RemovedReservations),nativeCommands=0,
        maiAnh=result.SingleOrDefault(x=>x.EmployeeCode=="NV000141")});return;
}
if(args[0]=="adopt")
{
    using var source=JsonDocument.Parse(await File.ReadAllTextAsync(args[1]));var root=source.RootElement;
    if(root.GetProperty("Actor").GetString()!=user.Id)throw new Exception("Checkpoint actor differs.");
    var plan=new BiometricBulkPlan{Fingerprints=true,Face=true,Cards=true,Jobs=JsonSerializer.Deserialize<List<BiometricBulkJob>>(root.GetProperty("Jobs").GetRawText())!};
    var hash=SHA256.HashData(Encoding.UTF8.GetBytes("bulk-history|"+user.Id+"|"+string.Join(',',plan.Jobs.Select(x=>x.RequestId))));
    var id=await service.AdoptBulkHistory(user.Id,root.GetProperty("DeviceId").GetInt32(),new Guid(hash.AsSpan(0,16)),plan,default);
    Print(new{batchId=id,nativeCommandsCreated=0});return;
}
if(args[0]=="status")
{
    var status=JsonSerializer.SerializeToElement(await service.BulkStatus(user.Id,Guid.Parse(args[1]),default));
    Print(new{id=status.GetProperty("Id"),state=status.GetProperty("State"),total=status.GetProperty("total"),completed=status.GetProperty("completed"),waiting=status.GetProperty("waiting"),problems=status.GetProperty("problems"),unsupported=status.GetProperty("unsupported")});return;
}
if(args[0]=="resolve-red-river-finger7")
{
    var verified=await db.BiometricOperations.AsNoTracking().SingleAsync(x=>x.Id==Guid.Parse("39277ed7-cfec-47ae-aa6d-d04fdfe61f7e")&&x.ActorUserId==user.Id&&x.EmployeeId==1014&&x.DeviceId==11&&x.Kind=="Sync"&&x.FingerSlot==7&&x.State=="Completed"&&x.ConfirmOverwrite);
    var sample=await db.EmployeeBiometricTemplates.AsNoTracking().SingleAsync(x=>x.EmployeeId==1014&&x.FingerSlot==7&&!x.IsDeleted&&!x.DeletionRequested&&x.Revision==verified.ExpectedRevision);
    if(!await db.BiometricDeviceSyncs.AnyAsync(x=>x.TemplateId==sample.Id&&x.DeviceId==11&&x.DeviceEmployeeCode=="6"&&x.Revision==sample.Revision&&x.State=="Synced"))throw new Exception("Confirmed revision no longer matches device sync.");
    var parent=await db.BiometricOperations.AsNoTracking().Where(x=>x.Kind=="BulkSync"&&x.DeviceId==11&&x.ActorUserId==user.Id).OrderByDescending(x=>x.CreatedAt).FirstAsync();
    if(parent.State=="BatchRunning")throw new Exception("Batch still running; no history changed.");
    var plan=JsonSerializer.Deserialize<BiometricBulkPlan>(parent.ResultJson!)!;
    var job=plan.Jobs.Single(x=>x.Kind=="Sync"&&x.EmployeeId==1014&&x.Slot==7);
    if(job.OperationId==verified.Id){Print(new{batchId=parent.Id,alreadyResolved=true});return;}
    job.RequestId=verified.ClientRequestId;job.OperationId=verified.Id;job.Revision=verified.ExpectedRevision;job.State=verified.State;job.Message=verified.Message;
    var request=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("resolved-red-river-finger7|"+parent.Id+"|"+verified.Id)).AsSpan(0,16));
    var id=await service.AdoptBulkHistory(user.Id,11,request,plan,default);
    Print(new{batchId=id,completed=plan.Jobs.Count(x=>x.State=="Completed"),problems=plan.Jobs.Count(x=>x.State is not ("Completed" or "SkippedIncompatible")),unsupported=plan.Jobs.Count(x=>x.State=="SkippedIncompatible"),newCommands=0});return;
}
using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,ServerCertificateCustomValidationCallback=(m,c,ch,e)=>m.RequestUri!.IsLoopback}){BaseAddress=new("https://localhost:7191"),Timeout=TimeSpan.FromSeconds(45)};
string Token(string html)=>WebUtility.HtmlDecode(Regex.Match(Regex.Match(html,"<input[^>]*name=\"__RequestVerificationToken\"[^>]*>").Value,"value=\"([^\"]+)\"").Groups[1].Value);
var loginHtml=await client.GetStringAsync("/Account/Login");
using var login=await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"userName",settings["AdminAccount:UserName"]!},{"password",settings["AdminAccount:Password"]!},{"__RequestVerificationToken",Token(loginHtml)}}));
if(login.StatusCode!=HttpStatusCode.Redirect)throw new Exception("Login failed.");
var html=await client.GetStringAsync("/EmployeeBiometrics/BulkSync?deviceId=22");
if(args[0]=="sync-quang-profile")
{
    var employee=await db.Employees.SingleAsync(x=>x.EmployeeCode=="NV000143");
    if(employee.LastName!="Nguyễn Văn"||employee.FirstName!="Quang"||!await db.AttendanceEmployeeMappings.AnyAsync(x=>x.EmployeeId==employee.EmployeeID&&x.IsActive&&x.DeviceEmployeeCode=="165"))throw new Exception("Confirmed restaurant employee changed.");
    foreach(var device in await db.AttendanceDevices.Where(x=>x.IsActive&&x.IsRegistered&&x.IsupDeviceId!=null&&x.IsupDeviceId!="MCCTEST").OrderBy(x=>x.Id).ToArrayAsync())
    {
        var request=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("quang-profile-165|"+employee.EmployeeID+"|"+device.Id)).AsSpan(0,16));
        using var submitted=await client.PostAsync("/EmployeeBiometrics/SyncUser",new FormUrlEncodedContent(new Dictionary<string,string>{
            {"employeeId",employee.EmployeeID.ToString()},{"deviceId",device.Id.ToString()},{"fingerSlot","0"},{"clientRequestId",request.ToString()},{"__RequestVerificationToken",Token(html)}}));
        submitted.EnsureSuccessStatusCode();using var result=JsonDocument.Parse(await submitted.Content.ReadAsStringAsync());
        Print(new{deviceId=device.Id,operationId=result.RootElement.GetProperty("id").GetGuid(),employee.EmployeeID});
    }
    return;
}
if(args[0]=="verify")
{
    var devices=await client.GetStringAsync("/Attendance/Index");var script=await client.GetStringAsync("/js/biometric-bulk.js");
    using var csrf=await client.PostAsync("/EmployeeBiometrics/StartBulkSync",new FormUrlEncodedContent(new Dictionary<string,string>()));
    var result=new{bulkPage=html.Contains("data-biometric-bulk"),deviceButton=devices.Contains("Đồng bộ xuống máy"),script=script.Contains("retryIds=new Map()"),csrfRejected=csrf.StatusCode==HttpStatusCode.BadRequest,historyVisible=args.Length<2||html.Contains(args[1])};
    Print(result);if(!result.bulkPage||!result.deviceButton||!result.script||!result.csrfRejected||!result.historyVisible)throw new Exception("Live bulk UI check failed.");return;
}
if(args[0]=="retry")
{
    using var retry=await client.PostAsync("/EmployeeBiometrics/RetryBulkSync",new FormUrlEncodedContent(new Dictionary<string,string>{{"id",Guid.Parse(args[1]).ToString()},{"clientRequestId",Guid.Parse(args[2]).ToString()},{"__RequestVerificationToken",Token(html)}}));
    Print(new{http=(int)retry.StatusCode,result=await retry.Content.ReadAsStringAsync()});retry.EnsureSuccessStatusCode();return;
}
if(args[0]=="verify-pull-auto-distribution")
{
    // Read an existing sample; differing central data is never overwritten.
    var request=Guid.Parse("ef6c4be8-c89a-490f-8372-bbe3f7221c32");
    using var submitted=await client.PostAsync("/EmployeeBiometrics/Pull",new FormUrlEncodedContent(new Dictionary<string,string>{
        {"employeeId","1014"},{"deviceId","11"},{"clientRequestId",request.ToString()},{"fingerprints","true"},{"slots","1"},{"face","false"},{"confirmOverwrite","false"},{"__RequestVerificationToken",Token(html)}}));
    submitted.EnsureSuccessStatusCode();using var result=JsonDocument.Parse(await submitted.Content.ReadAsStringAsync());
    Print(new{operationId=result.RootElement.GetProperty("id").GetGuid(),state=result.RootElement.GetProperty("state").GetString()});return;
}
if(args[0]=="pull-mcctest-confirmed")
{
    // Explicit consent in chat 08/12/2026: terminal is authoritative for these 3 slots.
    // Stable request IDs make an interrupted run safe to replay.
    foreach(var target in new[]{new{Employee=1014,Code="6",Slots=new[]{1},Request=Guid.Parse("19cfa3be-540f-41e6-886b-413cb93327f3")},new{Employee=1039,Code="141",Slots=new[]{6,7},Request=Guid.Parse("93adeae1-1089-442e-b411-656db7fc0342")}})
    {
        var binding=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().SingleAsync(x=>x.DeviceId==22&&x.EmployeeId==target.Employee);
        if(binding.DeviceEmployeeCode!=target.Code)throw new Exception("Confirmed source binding changed.");
        var body=new List<KeyValuePair<string,string>>{new("employeeId",target.Employee.ToString()),new("deviceId","22"),new("clientRequestId",target.Request.ToString()),new("fingerprints","true"),new("face","false"),new("confirmOverwrite","true"),new("__RequestVerificationToken",Token(html))};
        foreach(var slot in target.Slots)body.Add(new("slots",slot.ToString()));
        using var submitted=await client.PostAsync("/EmployeeBiometrics/Pull",new FormUrlEncodedContent(body));
        submitted.EnsureSuccessStatusCode();using var result=JsonDocument.Parse(await submitted.Content.ReadAsStringAsync());
        Print(new{employeeId=target.Employee,slots=target.Slots,operationId=result.RootElement.GetProperty("id").GetGuid(),state=result.RootElement.GetProperty("state").GetString()});
    }
    return;
}
if(args[0]=="reconcile-confirmed-source")
{
    var pulls=new[]{Guid.Parse("4ad74b81-e106-4865-8dc9-60f371d99770"),Guid.Parse("ed199d77-711d-485d-ac82-77b0b533d3fc")};
    if(await db.BiometricOperations.CountAsync(x=>pulls.Contains(x.Id)&&x.ActorUserId==user.Id&&x.DeviceId==22&&x.Kind=="Pull"&&x.State=="Completed"&&x.ConfirmOverwrite)!=2)
        throw new Exception("Confirmed source pulls are not complete.");
    var original=await db.BiometricOperations.AsNoTracking().SingleAsync(x=>x.Id==Guid.Parse("77bc37a7-7e26-4ce8-b77d-fd446f53f263")&&x.ActorUserId==user.Id&&x.DeviceId==22&&x.Kind=="BulkSync");
    var plan=JsonSerializer.Deserialize<BiometricBulkPlan>(original.ResultJson!)!;
    foreach(var job in plan.Jobs.Where(x=>x.Kind=="Sync"&&(x.EmployeeId==1014&&x.Slot==1||x.EmployeeId==1039&&x.Slot is 6 or 7)))
    {
        var sample=await db.EmployeeBiometricTemplates.AsNoTracking().SingleAsync(x=>x.EmployeeId==job.EmployeeId&&x.FingerSlot==job.Slot&&!x.IsDeleted&&!x.DeletionRequested&&x.SourceDeviceId==22);
        var source=await db.BiometricDeviceSyncs.AsNoTracking().SingleAsync(x=>x.TemplateId==sample.Id&&x.DeviceId==22);
        if(source.State!="Synced"||source.Revision!=sample.Revision)throw new Exception("Source revision has not been verified.");
        job.RequestId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("confirmed-mcctest-reconcile|"+job.EmployeeId+"|"+job.Slot+"|"+sample.Revision)).AsSpan(0,16));job.Revision=sample.Revision;
        using var submitted=await client.PostAsync("/EmployeeBiometrics/Sync",new FormUrlEncodedContent(new Dictionary<string,string>{{"employeeId",job.EmployeeId.ToString()},{"deviceId","22"},{"fingerSlot",job.Slot.ToString()},{"expectedRevision",job.Revision.ToString()},{"clientRequestId",job.RequestId.ToString()},{"confirmOverwrite","false"},{"__RequestVerificationToken",Token(html)}}));
        submitted.EnsureSuccessStatusCode();using var result=JsonDocument.Parse(await submitted.Content.ReadAsStringAsync());job.OperationId=result.RootElement.GetProperty("id").GetGuid();
        for(var attempt=0;attempt<20;attempt++)
        {
            var op=await db.BiometricOperations.AsNoTracking().SingleAsync(x=>x.Id==job.OperationId);
            job.State=op.State;job.Message=op.Message;
            if(!BiometricBulkCoordinator.Pending(job.State))
            {
                if(op.State!="Completed"||op.NativeMutationStarted)throw new Exception("Reconciliation did not finish as a read-only verification.");
                break;
            }
            await Task.Delay(1000);
        }
        if(job.State!="Completed")throw new Exception("Reconciliation still pending; replay this mode with the same request IDs.");
    }
    var id=await service.AdoptBulkHistory(user.Id,22,Guid.Parse("fa3c47f0-2227-42f1-8898-e219ab77f756"),plan,default);
    Print(new{batchId=id,profiles=plan.Jobs.Count(x=>x.Kind=="SyncUser"&&x.State=="Completed"),samples=plan.Jobs.Count(x=>x.Kind=="Sync"&&x.State=="Completed"),unsupported=plan.Jobs.Count(x=>x.State=="SkippedIncompatible"),nativeWrites=0});return;
}
throw new ArgumentException("Unknown mode.");
sealed class NoDispatch:IBiometricWorkerClient
{public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>throw new InvalidOperationException("Adoption cannot dispatch.");}
