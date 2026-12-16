using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class ExecutiveDashboardChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        var utc=DateTime.UtcNow;var day=DateOnly.FromDateTime(utc.AddHours(7));
        var f=ExecutiveDashboardService.Normalize(new(),utc);
        bool Invalid(Action action){try{action();return false;}catch(RequestRuleException){return true;}}
        check("Executive defaults to current Vietnam month and all permitted organization",f.From==new DateOnly(day.Year,day.Month,1)&&f.To==f.From.Value.AddMonths(1).AddDays(-1)&&f.BranchId==null&&f.DepartmentId==null);
        check("Executive rejects oversized ranges",Invalid(()=>ExecutiveDashboardService.Normalize(new(){From=day.AddYears(-2),To=day},utc)));
        check("Executive rejects invalid branch and stale snapshot",Invalid(()=>ExecutiveDashboardService.Normalize(new(){BranchId=0},utc))&&Invalid(()=>ExecutiveDashboardService.Normalize(new(){AsOf=utc.AddHours(-3)},utc)));
        check("Executive undefined ratio stays unavailable",ExecutiveDashboardService.Rate(0,0)==null&&ExecutiveDashboardService.Rate(1,2)==50);
        var json=ExecutiveDashboardService.MergePreference("{\"report\":{\"keep\":true},\"widgets\":[]}",["payroll","comparison"]);
        check("Executive preferences preserve existing report and management layout",JsonDocument.Parse(json).RootElement.GetProperty("report").GetProperty("keep").GetBoolean()&&JsonDocument.Parse(json).RootElement.TryGetProperty("widgets",out _));
        check("Executive hidden groups round-trip",ExecutiveDashboardService.Hidden(json).SequenceEqual(new[]{"payroll","comparison"}));
        check("Executive invalid preferences are rejected",Invalid(()=>ExecutiveDashboardService.MergePreference(json,["untrusted"])));
        check("Executive malformed stored layout falls back safely",ExecutiveDashboardService.Hidden("[]").Length==0&&ExecutiveDashboardService.Hidden("{").Length==0);
        var merged=WorkDashboardPreferences.Merge(json,JsonSerializer.Serialize(new WorkAnalyticsLayout()),false);
        check("Saving management layout preserves executive layout",ExecutiveDashboardService.Hidden(merged).SequenceEqual(new[]{"payroll","comparison"}));
        var codes=PermissionCatalogV2.All.Where(p=>p.Code.StartsWith("ExecutiveDashboard.")).ToArray();
        check("Executive has base permission and seven dependent groups",codes.Length==8&&codes.Where(p=>p.Code!="ExecutiveDashboard.View").All(p=>p.Dependencies.Contains("ExecutiveDashboard.View")));
        foreach(var code in codes.Where(p=>p.Code!="ExecutiveDashboard.View"))
        {
            var perms=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
            var account=new AccountStateV2("exec",true,null,1,true,false,42,true,7,3);
            var store=new MemoryStore{State=new(account,new(DataScopeV2.OwnDepartment,42,7,3,new HashSet<int>()),perms,new HashSet<string>{code.Code},new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1)};
            check(code.Code+" requires base grant",!(await new AuthorizationEngineV2(store).CheckAsync("exec",code.Code)).Allowed);
        }
        using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=offline;Database=HRM_DB;Integrated Security=true;TrustServerCertificate=true").Options,new HttpContextAccessor());
        var resolver=new EndpointResourceResolverV2(db);
        var actor=new AccountStateV2("exec",true,null,1,true,false,42,true,7,3);
        var entry=EndpointRegistryV2.Find("ExecutiveDashboard","Block","GET")!;
        var result=await resolver.ResolveAsync(entry,new Dictionary<string,object?>{{"group","payroll"}},actor);
        check("Executive payroll endpoint declares both group and entry permission",result.Permissions.Contains("ExecutiveDashboard.Payroll")&&result.Permissions.Contains("ExecutiveDashboard.View"));
        var denied=await resolver.ResolveAsync(entry,new Dictionary<string,object?>{{"group","untrusted"}},actor);
        check("Executive unknown group fails closed",denied.Guard==false);
        var scope=new PermissionScopeSnapshot(false,false,new HashSet<int>{7},new HashSet<int>{3},false,false,new HashSet<int>(),new HashSet<int>()){EmployeeId=42,V2Scope=new(DataScopeV2.OwnDepartment,42,7,3,new HashSet<int>())};
        var service=new ExecutiveDashboardService(db,null!,new PersonalAttendanceReport(db),null!,new ConfigurationBuilder().Build());
        var people=(IQueryable<Employee>)typeof(ExecutiveDashboardService).GetMethod("People",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(service,[f,new[]{scope}])!;
        var sql=people.ToQueryString();
        check("Executive people scope translates with branch and department intersection",sql.Contains("BranchID")&&sql.Contains("DepartmentID")&&sql.Contains("AND"));
        var allPermissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        var policyStore=new MemoryStore{State=new(actor,scope.V2Scope,allPermissions,allPermissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1)};
        var permissionService=new PermissionService(db,new HttpContextAccessor(),null!,new AuthorizationEngineV2(policyStore));
        service=new(db,permissionService,new PersonalAttendanceReport(db),new NhatTanHRM.Services.Payroll.PayrollReportingService(db,permissionService),new ConfigurationBuilder().Build());
        async Task<IQueryable<T>> Query<T>(string method,params object[] args)=>await (Task<IQueryable<T>>)typeof(ExecutiveDashboardService).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(service,args)!;
        var taskSql=(await Query<WorkTask>("Tasks","exec",f,"work",false,CancellationToken.None)).ToQueryString();
        check("Executive work SQL intersects privacy, memberships and organization",taskSql.Contains("WorkWorkspaceMembers")&&taskSql.Contains("Privacy")&&taskSql.Contains("BranchId")&&taskSql.Contains("DepartmentId"));
        var reports=await Query<WorkTask>("ReportTasks","exec",f,CancellationToken.None);
        var reportFacts=(IQueryable<ExecutiveReportFact>)typeof(ExecutiveDashboardService).GetMethod("ReportFacts",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(service,[reports,f])!;
        var reportSql=reportFacts.ToQueryString();
        check("Executive report SQL selects latest matching schema version without loading contents",reportSql.Contains("SchemaVersion")&&reportSql.Contains("TOP(1)")&&!reportSql.Contains("ValuesJson"));
        var salarySql=(await Query<PayrollEmployeeResult>("SalaryResults","exec",f,true,CancellationToken.None)).ToQueryString();
        check("Executive payroll SQL uses official version and snapshot department",salarySql.Contains("OfficialVersion")&&salarySql.Contains("DepartmentId")&&salarySql.Contains("Status"));
        policyStore.State=policyStore.State! with{RoleGrants=new HashSet<string>{"ExecutiveDashboard.View","ExecutiveDashboard.Payroll"}};
        var forbidden=false;try{await service.Block("exec","payroll",f,CancellationToken.None);}catch(UnauthorizedAccessException){forbidden=true;}
        check("Executive payroll denied when source payroll permission missing",forbidden);
        forbidden=false;try{await service.Block("exec","personnel",f,CancellationToken.None);}catch(UnauthorizedAccessException){forbidden=true;}
        check("Executive group denied when only different group granted",forbidden);
        forbidden=false;try{await service.Page("exec",f with{BranchId=8},CancellationToken.None);}catch(UnauthorizedAccessException){forbidden=true;}
        check("Executive outside branch denied before reading data",forbidden);
        var local=utc.AddHours(7);var date=DateOnly.FromDateTime(local.AddDays(-1));var start=date.ToDateTime(new TimeOnly(8,0));var end=start.AddHours(4);
        var period=new PersonalPeriodResult(0,start,end,start,end,new DateTimeOffset(start,TimeSpan.FromHours(7)),new DateTimeOffset(end,TimeSpan.FromHours(7)),240,240,0,240,0,0,0,0,0,0,false,false);
        IReadOnlyList<ExecutiveAttendanceFact> Facts(params PersonalPeriodResult[] periods)
        {
            var shift=new PersonalShiftResult(1,date,"Ca","08:00","12:00",1,null,null,null,null,null,null,null,null,0,0){Periods=periods};
            var report=new PersonalAttendanceViewModel(new(date.Year,date.Month,1),new Dictionary<DateOnly,IReadOnlyList<WorkSchedule>>(),new Dictionary<DateOnly,IReadOnlyList<DateTimeOffset>>(),new Dictionary<DateOnly,IReadOnlyList<string>>(),new Dictionary<DateOnly,IReadOnlyList<string>>(),new Dictionary<DateOnly,IReadOnlyList<PersonalShiftResult>>{{date,new[]{shift}},{date.AddMonths(-1),new[]{shift}}});
            return ExecutiveDashboardService.AttendanceFacts(42,7,report,date.AddMonths(-1),date,local);
        }
        check("Executive attendance counts employee day once for multiple periods",Facts(period,period).Count==1&&Facts(period)[0].Present);
        check("Executive attendance ignores adjacent month padding to prevent duplicate days",Facts(period).Count==1&&Facts(period)[0].Day==date);
        check("Executive attendance excludes holiday and fully excused periods",Facts(period with{IsHolidayExcused=true},period with{IsFullyExcused=true}).Count==0);
        check("Executive attendance excludes future ended and no punch required periods",Facts(period with{ExpectedEnd=local.AddHours(1)},period with{CheckInRequired=false,CheckOutRequired=false}).Count==0);
        check("Executive attendance does not treat schedule-generated punch as physical presence",!Facts(period with{CheckInFromSchedule=true,CheckOutFromSchedule=true})[0].Present);
        check("Executive attendance preserves simultaneous late and early",Facts(period with{LateViolationMinutes=1,EarlyViolationMinutes=1})[0] is {Late:true,Early:true});
        check("Executive attendance preserves missing punches",Facts(period with{CheckIn=null,CheckOut=null})[0] is {Present:false,Missing:true});
        policyStore.State=policyStore.State! with{RoleGrants=allPermissions.Keys.ToHashSet()};
        await using var ram=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("executive-preference-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        ram.WorkUserPreferences.AddRange(new WorkUserPreference{UserId="exec",ManagementDashboardJson=json,RowVersion=[1]},new WorkUserPreference{UserId="other",ManagementDashboardJson="{}",RowVersion=[2]});
        await ram.SaveChangesAsync();
        var preferences=new ExecutiveDashboardService(ram,permissionService,new PersonalAttendanceReport(ram),null!,new ConfigurationBuilder().Build());
        await preferences.SavePreference("exec",new(){Hidden=["reports"],RowVersion="AQ=="},CancellationToken.None);
        check("Executive save updates only actor preference and preserves report document",ExecutiveDashboardService.Hidden((await ram.WorkUserPreferences.SingleAsync(p=>p.UserId=="exec")).ManagementDashboardJson).SequenceEqual(new[]{"reports"})&&(await ram.WorkUserPreferences.SingleAsync(p=>p.UserId=="other")).ManagementDashboardJson=="{}");
        var conflict=false;try{await preferences.SavePreference("exec",new(){Hidden=[],RowVersion="stale"},CancellationToken.None);}catch(DbUpdateConcurrencyException){conflict=true;}
        check("Executive rejects stale preference revision",conflict);
        await preferences.SavePreference("exec",new(){Hidden=[],RowVersion="AQ=="},CancellationToken.None);
        check("Executive can restore every group to visible",ExecutiveDashboardService.Hidden((await ram.WorkUserPreferences.SingleAsync(p=>p.UserId=="exec")).ManagementDashboardJson).Length==0);
    }
}
