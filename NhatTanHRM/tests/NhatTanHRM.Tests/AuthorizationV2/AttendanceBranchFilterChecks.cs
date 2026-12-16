using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class AttendanceBranchFilterChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("attendance-branch-filter-"+Guid.NewGuid()).Options,new Microsoft.AspNetCore.Http.HttpContextAccessor());
        var a=new Branch { BranchId=1,BranchCode="A",BranchName="A" };
        var b=new Branch { BranchId=2,BranchCode="B",BranchName="B" };
        var ea=new Employee { EmployeeID=1,EmployeeCode="A1",LastName="Employee",FirstName="A",Branch=a };
        var eb=new Employee { EmployeeID=2,EmployeeCode="B1",LastName="Employee",FirstName="B",Branch=b };
        var da=new AttendanceDevice { Id=1,Code="DA",Name="Device A",Branch=a };
        var dbDevice=new AttendanceDevice { Id=2,Code="DB",Name="Device B",Branch=b };
        db.AttendanceEvents.AddRange(
            new AttendanceEvent { Id=1,Employee=ea,Device=dbDevice,Branch=b },
            new AttendanceEvent { Id=2,Employee=eb,Device=da,Branch=a },
            new AttendanceEvent { Id=3,Device=da,Branch=a });
        await db.SaveChangesAsync();
        var controller=new AttendanceController(db,null!,new EphemeralDataProtectionProvider());
        var method=typeof(AttendanceController).GetMethod("EventQuery",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var company=new PermissionScopeSnapshot(true,false,new HashSet<int>(),new HashSet<int>(),false,false,new HashSet<int>(),new HashSet<int>());
        IQueryable<AttendanceEventRow> Query(AttendanceFilter filter,PermissionScopeSnapshot scope) =>
            (IQueryable<AttendanceEventRow>)method.Invoke(controller,[filter,scope,null])!;
        var result=await Query(new() { BranchId=1 },company).ToListAsync();
        check("Attendance branch filter follows employee home branch for cross-branch punches",result.Count==1&&result[0].Id==1&&result[0].HomeBranch=="A"&&result[0].Branch=="B");
        check("Attendance branch filter excludes unmapped events",!result.Any(x=>x.Id==3));
        check("Attendance unfiltered query retains unmapped events",await Query(new(),company).CountAsync()==3);
        var restricted=company with { Company=false,BranchIds=new HashSet<int> { 1 } };
        check("Attendance employee branch filter preserves event authorization scope",!await Query(new() { BranchId=1 },restricted).AnyAsync());
        check("Attendance device filter combines with employee branch filter",!await Query(new() { BranchId=1,DeviceId=1 },company).AnyAsync());
    }
}
