using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class AccountRoleAcceptance
{
    public static async Task Run(BusinessFixture fixture,BusinessHost host,Dictionary<string,HttpClient> clients,string output,string password)
    {
        var checks=new List<string>();
        void Check(string name,bool ok){if(!ok)throw new Exception("FAIL: "+name);checks.Add(name);Console.WriteLine("PASS: "+name);File.WriteAllText(Path.Combine(output,"account-roles.json"),JsonSerializer.Serialize(new{count=checks.Count,checks},new JsonSerializerOptions{WriteIndented=true}));}
        async Task<string> Token(HttpClient client)=>JsonSerializer.Deserialize<string>(await client.GetStringAsync("/__fixture/token"))!;
        using var admin=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=true}){BaseAddress=host.Client.BaseAddress};
        using(var request=new HttpRequestMessage(HttpMethod.Post,"/Account/Login"){Content=BusinessHost.Form(("userName","super"),("password",password))}){request.Headers.Add("RequestVerificationToken",await Token(admin));using var login=await admin.SendAsync(request);Check("Verified SuperAdmin login",login.StatusCode==HttpStatusCode.Redirect);}
        var suffix=Guid.NewGuid().ToString("N")[..8];var roleName="AccountRole_"+suffix;var inactiveName="InactiveRole_"+suffix;
        int employeeId;
        await using(var db=fixture.Db()){
            db.Roles.AddRange(new IdentityRole{Id=roleName,Name=roleName,NormalizedName=roleName.ToUpperInvariant()},new IdentityRole{Id=inactiveName,Name=inactiveName,NormalizedName=inactiveName.ToUpperInvariant()});
            db.RoleMetadata.Add(new(){RoleId=inactiveName,Code="INACTIVE_"+suffix,IsActive=false});
            db.AuthV2RoleGrants.Add(new(){RoleId=roleName,PermissionId=PermissionCatalogV2.Find("Employees.View")!.Id,ActorUserId="super"});
            var employee=new Employee{EmployeeCode="AR-"+suffix,FirstName="Role test",LastName="Synthetic",BranchID=fixture.BranchA,isActive=true};db.Employees.Add(employee);await db.SaveChangesAsync();employeeId=employee.EmployeeID;
        }
        var form=await admin.GetStringAsync("/AccountManagement/Create");
        Check("Create form offers active custom role and editable selector",form.Contains("value=\""+roleName+"\"") && !System.Text.RegularExpressions.Regex.IsMatch(form,"<select[^>]*name=\"Role\"[^>]*disabled"));
        Check("Inactive and SuperAdmin roles are absent",!form.Contains("value=\""+inactiveName+"\"") && !form.Contains("value=\"SuperAdmin\""));
        async Task<(HttpStatusCode Status,string Body)> Send(HttpClient client,string role,string name,string? suppliedPassword=null,bool csrf=true){using var request=new HttpRequestMessage(HttpMethod.Post,"/AccountManagement/Create"){Content=BusinessHost.Form(("EmployeeID",employeeId),("UserName",name),("Password",suppliedPassword??password),("ConfirmPassword",suppliedPassword??password),("Role",role))};request.Headers.Add("X-Requested-With","XMLHttpRequest");if(csrf)request.Headers.Add("RequestVerificationToken",await Token(client));using var result=await client.SendAsync(request);return(result.StatusCode,await result.Content.ReadAsStringAsync());}
        Check("Forged SuperAdmin selection is rejected",(await Send(admin,"SuperAdmin","ar_sa_"+suffix)).Status==HttpStatusCode.OK);
        Check("Inactive role selection is rejected",(await Send(admin,inactiveName,"ar_inactive_"+suffix)).Status==HttpStatusCode.OK);
        await using(var db=fixture.Db())Check("Rejected selections create no partial account",!await db.Users.AnyAsync(u=>u.EmployeeID==employeeId));
        Check("Ordinary account creator cannot grant an administrative/custom role",(await Send(clients["manager"],roleName,"ar_escalate_"+suffix)).Status==HttpStatusCode.Forbidden);
        Check("Role assignment keeps CSRF enforcement",(await Send(admin,roleName,"ar_csrf_"+suffix,csrf:false)).Status==HttpStatusCode.BadRequest);
        var invalid=await Send(admin,roleName,"ar_password_"+suffix,"weak");
        Check("Validation failure retains selected role",invalid.Status==HttpStatusCode.OK && invalid.Body.Contains("value=\""+roleName+"\" selected=\"selected\""));
        var created=await Send(admin,roleName,"ar_success_"+suffix);Check("SuperAdmin creates account directly with chosen role",created.Status==HttpStatusCode.Redirect);
        await using(var db=fixture.Db()){
            var user=await db.Users.SingleAsync(u=>u.EmployeeID==employeeId);
            Check("SQL membership uses chosen role rather than forced Employee",await db.UserRoles.CountAsync(r=>r.UserId==user.Id)==1 && await db.UserRoles.AnyAsync(r=>r.UserId==user.Id && r.RoleId==roleName));
            Check("New account retains Self scope",await db.AuthV2UserScopes.AnyAsync(s=>s.UserId==user.Id && s.Kind==DataScopeV2.Self));
            Check("Account creation audit records assigned role",await db.AuthV2AuditLogs.AnyAsync(a=>a.EntityKey.Contains(user.Id) && a.AfterJson!=null && a.AfterJson.Contains(roleName)));
        }
        await File.WriteAllTextAsync(Path.Combine(output,"account-role-context.json"),JsonSerializer.Serialize(new{roleName,inactiveName}));
        var processInfo=new System.Diagnostics.ProcessStartInfo("python","tests/NhatTanHRM.Tests/WorkAcceptance/browser-account-roles.py"){UseShellExecute=false};processInfo.Environment["WORK_ACCEPTANCE_URL"]=host.Client.BaseAddress!.ToString();processInfo.Environment["WORK_ACCEPTANCE_PASSWORD"]=password;using var process=System.Diagnostics.Process.Start(processInfo)!;await process.WaitForExitAsync();if(process.ExitCode!=0)throw new Exception("Account roles browser acceptance failed.");
    }
}
