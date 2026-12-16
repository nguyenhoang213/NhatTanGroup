using NhatTanHRM.Tests.Shared;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class WorkAcceptance
{
    public static async Task Run(string connection,string output,bool browserOnly=false,bool settingsOnly=false,bool enhancementsOnly=false)
    {
        IntegrationDatabase.RequireExistingIsolatedDatabase(new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog);
        var checks=new List<string>();
        void Check(string name,bool ok){if(!ok)throw new Exception("FAIL: "+name);checks.Add(name);Console.WriteLine("PASS: "+name);File.WriteAllText(Path.Combine(output,browserOnly?"browser-host-bootstrap.json":"results.json"),JsonSerializer.Serialize(new{database=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog,checks,count=checks.Count},new JsonSerializerOptions{WriteIndented=true}));}
        ApplicationDbContext Open(string cs)=>new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(cs).Options,new HttpContextAccessor());
        await using(var production=Open("Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;ApplicationIntent=ReadOnly")){
            var pending=(await production.Database.GetPendingMigrationsAsync()).ToArray();
            Check("HRM_DB migration check is read-only; new feature migrations are reported, never applied",pending.All(m=>m.EndsWith("_AddStructuredTaskReports",StringComparison.Ordinal) || m.EndsWith("_AddStandaloneRecurringWork",StringComparison.Ordinal) || m.EndsWith("_AddWorkTemplateLibrary",StringComparison.Ordinal) || m.EndsWith("_AddAttendanceClosing",StringComparison.Ordinal) || m.EndsWith("_ProtectAttendanceClosingSnapshotInserts",StringComparison.Ordinal)));
            Check("Current EF model matches migration snapshot; Checklist enum requires no schema change",!production.Database.HasPendingModelChanges());
            var history=(await production.Database.GetAppliedMigrationsAsync()).ToArray();
            await File.WriteAllTextAsync(Path.Combine(output,"migration-status.json"),JsonSerializer.Serialize(new{applied=history.Length,last=history.Last(),pending,modelChanges=false},new JsonSerializerOptions{WriteIndented=true}));
        }
        BusinessFixture f;
        await using(var existing=Open(connection)){
            if(!await existing.Users.AnyAsync())f=await BusinessFixture.CreateAsync(connection);
            else{
                f=new BusinessFixture(connection);
                foreach(var person in await existing.Employees.Where(e=>e.EmployeeCode.StartsWith("P4-")).ToListAsync())f.People[person.EmployeeCode[3..]]=person.EmployeeID;
                if(f.People.Count!=5)throw new Exception("Only this acceptance fixture may be reused; unexpected existing test data.");
                f.BranchA=await existing.Branches.Where(b=>b.BranchCode=="P4-A").Select(b=>b.BranchId).SingleAsync();
                f.BranchB=await existing.Branches.Where(b=>b.BranchCode=="P4-B").Select(b=>b.BranchId).SingleAsync();
            }
        }
        // Synthetic SQL accounts, actual Identity cookies and the normal V2 store/filter/tag helpers.
        var password="WorkAcceptance!"+Guid.NewGuid().ToString("N");
        await using(var db=f.Db()){
            var reviewer=await db.UserRoles.SingleAsync(r=>r.UserId=="second");
            if(reviewer.RoleId!="Employee"){
                db.UserRoles.Remove(reviewer);await db.SaveChangesAsync();
                db.UserRoles.Add(new IdentityUserRole<string>{UserId="second",RoleId="Employee"});
            }
            db.AuthV2UserOverrides.RemoveRange(await db.AuthV2UserOverrides.Where(o=>o.UserId=="owner"||o.UserId=="second"||o.UserId=="outsider").ToListAsync());
            foreach(var code in PermissionCatalogV2.All.Where(p=>p.Code.StartsWith("PersonalWork",StringComparison.Ordinal)||p.Code=="Workspaces.AddMember"||p.Code=="WorkTasks.Assign").Select(p=>p.Code))
                db.AuthV2UserOverrides.Add(new(){UserId="owner",PermissionId=PermissionCatalogV2.Find(code)!.Id,Effect=OverrideEffectV2.Allow,Reason="Synthetic work acceptance owner",ActorUserId="super"});
            foreach(var user in new[]{"second","outsider"})db.AuthV2UserOverrides.Add(new(){UserId=user,PermissionId=PermissionCatalogV2.Find("PersonalWorkTasks.SharedView")!.Id,Effect=OverrideEffectV2.Allow,Reason="Synthetic shared work view",ActorUserId="super"});
            db.AuthV2UserOverrides.Add(new(){UserId="second",PermissionId=PermissionCatalogV2.Find("PersonalWorkTasks.Create")!.Id,Effect=OverrideEffectV2.Deny,Reason="Limited member cannot create",ActorUserId="super"});
            foreach(var user in await db.Users.ToListAsync()){
                user.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(user,password);user.SecurityStamp=Guid.NewGuid().ToString();user.ConcurrencyStamp=Guid.NewGuid().ToString();user.LockoutEnd=null;user.AccessFailedCount=0;
            }
            await db.SaveChangesAsync();
        }
        var fault=new ConversionFailureProbe();
        var recurringProbe=new RecurringSqlProbe();
        await using var host=await BusinessHost.StartAsync(f,realIdentity:true,configure:services=>services.AddDbContext<ApplicationDbContext>(o=>o.AddInterceptors(fault,recurringProbe)));
        var clients=new Dictionary<string,HttpClient>();
        async Task<string> Token(HttpClient client){using var response=await client.GetAsync("/__fixture/token");response.EnsureSuccessStatusCode();return JsonSerializer.Deserialize<string>(await response.Content.ReadAsStringAsync())!;}
        foreach(var actor in new[]{"owner","manager","second","outsider"}){
            var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=true}){BaseAddress=host.Client.BaseAddress};clients.Add(actor,client);
            using var login=new HttpRequestMessage(HttpMethod.Post,"/Account/Login"){Content=BusinessHost.Form(("userName",actor),("password",password))};login.Headers.Add("RequestVerificationToken",await Token(client));
            using var response=await client.SendAsync(login);Check("Actual Identity login: "+actor,response.StatusCode==HttpStatusCode.Redirect && response.Headers.Location?.ToString()=="/");
        }
        if(Environment.GetEnvironmentVariable("ACCOUNT_ROLES_ONLY")=="1"){await AccountRoleAcceptance.Run(f,host,clients,output,password);foreach(var client in clients.Values)client.Dispose();return;}
        if(Environment.GetEnvironmentVariable("WORK_LIBRARY_ONLY")=="1"){await WorkLibraryAcceptance.Run(f,host,clients,output,password);foreach(var client in clients.Values)client.Dispose();return;}
        if(Environment.GetEnvironmentVariable("WORK_RECURRING_ONLY")=="1"){await WorkRecurringAcceptance.Run(f,host,clients,output,password,recurringProbe);foreach(var client in clients.Values)client.Dispose();return;}
        if(enhancementsOnly){await WorkEnhancementAcceptance.Run(f,host,clients,output,password);foreach(var client in clients.Values)client.Dispose();return;}
        async Task<(int Status,string Body)> Send(string actor,string path,(string,object?)[]? fields=null,bool csrf=true){
            var client=clients[actor];using var request=new HttpRequestMessage(fields==null?HttpMethod.Get:HttpMethod.Post,path);
            request.Headers.Add("X-Requested-With","XMLHttpRequest");request.Headers.Add("X-Work-Ajax","1");
            if(fields!=null){request.Content=BusinessHost.Form(fields);if(csrf)request.Headers.Add("RequestVerificationToken",await Token(client));}
            using var response=await client.SendAsync(request);
            // These existing POST actions use Post/Redirect/Get; follow only their same-site detail result.
            if(fields!=null && response.StatusCode==HttpStatusCode.Redirect && response.Headers.Location is {} location && location.ToString().StartsWith("/MyWork/Details",StringComparison.Ordinal)){
                using var detail=await client.GetAsync(location);return ((int)detail.StatusCode,await detail.Content.ReadAsStringAsync());
            }
            return ((int)response.StatusCode,await response.Content.ReadAsStringAsync());
        }
        async Task<string> Http(string name,string actor,string path,int expected=200,params (string,object?)[] fields){
            var response=await Send(actor,path,fields.Length==0?null:fields);
            if(response.Status!=expected){await File.WriteAllTextAsync(Path.Combine(output,"unexpected-response.txt"),response.Body);throw new Exception($"{name}: HTTP {response.Status}, expected {expected}; {response.Body[..Math.Min(500,response.Body.Length)]}");}
            Check(name+" HTTP "+expected,true);return response.Body;
        }
        string prefix="WA-"+Guid.NewGuid().ToString("N")[..8];
        async Task<int> Workspace(string label){
            var body=await Http("Owner creates workspace "+label,"owner","/Workspaces/Create",200,("RequestId",Guid.NewGuid()),("Name",prefix+label),("Color","#dc2626"),("Icon","bi-people"),("Managers",f.People["manager"]),("Members",f.People["second"]),("MembersCanViewAllTasks",true),("MembersCanCreateTasks",true),("MembersCanAssignTasks",true));
            return JsonDocument.Parse(body).RootElement.GetProperty("id").GetInt32();
        }
        if(!browserOnly){
        var workspace=await Workspace("main");
        async Task<WorkTask> TaskRow(int id){await using var db=f.Db();return await db.WorkTasks.AsNoTracking().SingleAsync(t=>t.Id==id);}
        async Task<WorkTaskChecklist> Item(int id){await using var db=f.Db();return await db.WorkTaskChecklists.AsNoTracking().SingleAsync(c=>c.Id==id);}
        async Task<int> Create(string title,WorkTaskProgressMethod method=WorkTaskProgressMethod.Manual,int? parent=null,string actor="owner",string assignee="owner",bool review=false,int? ws=null,WorkTaskPrivacy privacy=WorkTaskPrivacy.Public,decimal weight=1){
            var body=await Http("Create "+title,actor,"/MyWork/Create",200,("RequestId",Guid.NewGuid()),("Title",prefix+title),("AssignedToEmployeeId",f.People[assignee]),("Space","shared"),("WorkspaceId",ws??workspace),("ParentTaskId",parent),("Priority","Normal"),("ProgressMethod",method),("Weight",weight),("RequiresReview",review),("ReviewerEmployeeId",review?f.People["manager"]:null),("Privacy",privacy));
            return JsonDocument.Parse(body).RootElement.GetProperty("id").GetInt32();
        }
        async Task<int> Checklist(int task,string content){
            var row=await TaskRow(task);await Http("Add checklist "+content,"owner","/MyWork/AddChecklist",200,("TaskId",task),("Content",content),("RowVersion",Convert.ToBase64String(row.RowVersion)));
            await using var db=f.Db();return await db.WorkTaskChecklists.Where(c=>c.WorkTaskId==task && c.Content==content).Select(c=>c.Id).SingleAsync();
        }
        async Task Toggle(int task,int item,string actor="owner"){
            var row=await TaskRow(task);await Http("Toggle checklist "+item,actor,"/MyWork/ToggleChecklist",200,("id",item),("rowVersion",Convert.ToBase64String(row.RowVersion)));
        }
        async Task Progress(int id,decimal value,string actor="owner",int expected=200){
            var row=await TaskRow(id);await Http("Progress "+id+" => "+value,actor,"/MyWork/UpdateProgress",expected,("Id",id),("Progress",value),("Report","SQL acceptance"),("RowVersion",Convert.ToBase64String(row.RowVersion)));
        }
        async Task Status(int id,string target,string actor="owner",int expected=200){
            var row=await TaskRow(id);await Http("Status "+id+" => "+target,actor,"/MyWork/ChangeStatus",expected,("Id",id),("Status",target),("Note","SQL acceptance"),("Rating",5),("RowVersion",Convert.ToBase64String(row.RowVersion)));
        }
        // All four methods through real endpoints, with SQL persisted values after commit.
        var manual=await Create("manual");await Progress(manual,37);
        Check("Manual progress persists SQL value without completing task",(await TaskRow(manual)).Progress==37 && (await TaskRow(manual)).Status==WorkTaskStatus.InProgress);
        var checkTask=await Create("checklist",WorkTaskProgressMethod.Checklist);
        Check("Empty checklist method starts at zero",(await TaskRow(checkTask)).Progress==0);
        int checkA=await Checklist(checkTask,"a"),checkB=await Checklist(checkTask,"b");
        var staleVersion=(await TaskRow(checkTask)).RowVersion;
        await Toggle(checkTask,checkA);Check("One of two valid checklist items persists 50%",(await TaskRow(checkTask)).Progress==50);
        await Http("Stale checklist version is rejected","owner","/MyWork/ToggleChecklist",409,("id",checkB),("rowVersion",Convert.ToBase64String(staleVersion)));
        Check("Stale write cannot toggle another item",!(await Item(checkB)).IsCompleted);
        await Progress(checkTask,99,expected:400);
        await Toggle(checkTask,checkB);Check("Checklist at 100% does not auto-complete",(await TaskRow(checkTask)).Progress==100 && (await TaskRow(checkTask)).Status==WorkTaskStatus.Todo);
        // An unrelated child must not be mixed into a checklist-derived parent.
        var unrelated=await Create("checklist-child",parent:checkTask);await Progress(unrelated,10);
        Check("Checklist method ignores child progress",(await TaskRow(checkTask)).Progress==100);
        var average=await Create("average",WorkTaskProgressMethod.ChildrenAverage);
        int avgA=await Create("avg-a",parent:average),avgB=await Create("avg-b",parent:average);
        await Progress(avgA,20);await Progress(avgB,80);
        Check("ChildrenAverage persists 50% from children",(await TaskRow(average)).Progress==50);
        var ignored=await Checklist(average,"ignored-by-child-method");await Toggle(average,ignored);
        Check("ChildrenAverage ignores completed checklist",(await TaskRow(average)).Progress==50);
        await Progress(average,99,expected:400);
        var weighted=await Create("weighted",WorkTaskProgressMethod.WeightedChildren);
        int weightA=await Create("weight-a",parent:weighted,weight:3),weightB=await Create("weight-b",parent:weighted,weight:1);
        await Progress(weightA,20);await Progress(weightB,100);
        Check("WeightedChildren persists 40%, independently of checklist",(await TaskRow(weighted)).Progress==40);
        await Progress(weighted,99,expected:400);
        foreach(var method in new[]{WorkTaskProgressMethod.ChildrenAverage,WorkTaskProgressMethod.WeightedChildren}){
            var empty=await Create("empty-"+method,method);Check("Empty "+method+" stays zero",(await TaskRow(empty)).Progress==0);
        }
        // Five levels, ending with checklist progress, and mixed parent strategies.
        var chain=new List<int>();
        foreach(var method in new[]{WorkTaskProgressMethod.ChildrenAverage,WorkTaskProgressMethod.WeightedChildren,WorkTaskProgressMethod.ChildrenAverage,WorkTaskProgressMethod.WeightedChildren,WorkTaskProgressMethod.Checklist})
            chain.Add(await Create("chain-"+chain.Count,method,parent:chain.LastOrDefault()==0?null:chain.Last()));
        int leafA=await Checklist(chain[^1],"leaf-a"),leafB=await Checklist(chain[^1],"leaf-b");
        await Toggle(chain[^1],leafA);
        foreach(var id in chain)Check("Five-level SQL rollup at 50%, task "+id,(await TaskRow(id)).Progress==50);
        await Toggle(chain[^1],leafB);
        foreach(var id in chain)Check("Five-level 100% keeps unconfirmed status, task "+id,(await TaskRow(id)).Progress==100 && (await TaskRow(id)).Status!=WorkTaskStatus.Completed);
        // Review remains mandatory despite a 100% manual percentage.
        var review=await Create("review",review:true);await Progress(review,100);
        Check("100% still requires an explicit review submission",(await TaskRow(review)).Status==WorkTaskStatus.InProgress);
        await Status(review,"Completed",expected:403);
        var reviewRow=await TaskRow(review);await Http("Save review result","owner","/MyWork/SubmitResult",200,("id",review),("result","Accepted SQL result"),("rowVersion",Convert.ToBase64String(reviewRow.RowVersion)));
        await Status(review,"PendingReview");await Status(review,"Completed","second",403);await Status(review,"Completed","manager");
        Check("Designated manager explicitly reviews and completes",(await TaskRow(review)).Status==WorkTaskStatus.Completed);
        var finish=await Create("finish");await Progress(finish,100);Check("No-review 100% is still InProgress",(await TaskRow(finish)).Status==WorkTaskStatus.InProgress);
        var finishRow=await TaskRow(finish);await Http("Save no-review result","owner","/MyWork/SubmitResult",200,("id",finish),("result","Result"),("rowVersion",Convert.ToBase64String(finishRow.RowVersion)));await Status(finish,"Completed");
        // Limited system grants cannot be broadened by workspace capabilities.
        await Http("Member opens assigned/shared module","second","/MyWork?space=shared&workspaceId="+workspace);
        await Http("Limited member cannot create despite workspace capability","second","/MyWork/Create",403,("RequestId",Guid.NewGuid()),("Title","forbidden"),("AssignedToEmployeeId",f.People["second"]),("Space","shared"),("WorkspaceId",workspace));
        var memberTask=await Create("member-assigned",assignee:"second");await Progress(memberTask,42,"second");await Progress(memberTask,50,"manager",403);
        var noCsrf=await Send("owner","/MyWork/UpdateProgress",[("Id",manual),("Progress",40),("RowVersion",Convert.ToBase64String((await TaskRow(manual)).RowVersion))],csrf:false);Check("Real HTTP antiforgery rejects missing CSRF",noCsrf.Status==400);
        // Conversion uses the real Create action + serializable mutation filter.
        var conversionParent=await Create("conversion");var source=await Checklist(conversionParent,"conversion item");
        await Http("Authorized conversion form is rendered","owner",$"/MyWork/Create?parentTaskId={conversionParent}&workspaceId={workspace}&space=shared&sourceChecklistId={source}");
        (string,object?)[] Conversion(int item,Guid requestId,string title,string version,int assignee)=>[("RequestId",requestId),("Title",title),("AssignedToEmployeeId",assignee),("Space","shared"),("WorkspaceId",workspace),("ParentTaskId",conversionParent),("SourceChecklistId",item),("ChecklistTaskVersion",version),("Priority","Normal"),("Privacy","Public"),("Weight",1)];
        var sourceVersion=Convert.ToBase64String((await TaskRow(conversionParent)).RowVersion);
        var invalid=await Send("owner","/MyWork/Create",Conversion(source,Guid.NewGuid(),"",sourceVersion,f.People["owner"]));Check("Invalid conversion returns validation error",invalid.Status==400);
        Check("Validation failure preserves active checklist",!(await Item(source)).IsArchived);
        var key=Guid.NewGuid();var conversion=Conversion(source,key,prefix+"converted",sourceVersion,f.People["owner"]);
        var success=await Http("Convert checklist atomically","owner","/MyWork/Create",200,conversion);var created=JsonDocument.Parse(success).RootElement.GetProperty("id").GetInt32();
        Check("Conversion commits child and archives original",(await Item(source)).IsArchived && (await TaskRow(created)).ParentTaskId==conversionParent);
        var retry=await Http("Retry identical request is idempotent","owner","/MyWork/Create",200,conversion);
        Check("Retry returns the exact same WorkTaskId",JsonDocument.Parse(retry).RootElement.GetProperty("id").GetInt32()==created);
        var duplicate=await Send("owner","/MyWork/Create",Conversion(source,Guid.NewGuid(),prefix+"duplicate",sourceVersion,f.People["owner"]));Check("Different key cannot reuse converted source",duplicate.Status==409);
        // Concurrent same key: both responses identify one committed child.
        var sameSource=await Checklist(conversionParent,"same-key");var sameKey=Guid.NewGuid();
        var sameForm=Conversion(sameSource,sameKey,prefix+"same-key",Convert.ToBase64String((await TaskRow(conversionParent)).RowVersion),f.People["owner"]);
        var same=await Task.WhenAll(Send("owner","/MyWork/Create",sameForm),Send("owner","/MyWork/Create",sameForm));
        Check("Concurrent identical requests both succeed idempotently",same.All(r=>r.Status==200));
        Check("Concurrent identical requests return one ID",same.Select(r=>JsonDocument.Parse(r.Body).RootElement.GetProperty("id").GetInt32()).Distinct().Count()==1);
        await using(var db=f.Db())Check("Unique request key is persisted exactly once",await db.WorkTasks.CountAsync(t=>t.Code=="CV-"+sameKey.ToString("N").ToUpperInvariant())==1);
        // Concurrent different keys on one source: only one transaction may convert it.
        var raceSource=await Checklist(conversionParent,"different-keys");var raceVersion=Convert.ToBase64String((await TaskRow(conversionParent)).RowVersion);
        var race=await Task.WhenAll(Send("owner","/MyWork/Create",Conversion(raceSource,Guid.NewGuid(),prefix+"race-a",raceVersion,f.People["owner"])),Send("owner","/MyWork/Create",Conversion(raceSource,Guid.NewGuid(),prefix+"race-b",raceVersion,f.People["owner"])));
        Check("Concurrent different keys yield one success and one conflict",race.Count(r=>r.Status==200)==1 && race.Count(r=>r.Status==409)==1);
        await using(var db=f.Db())Check("Concurrent source conversion creates exactly one child",await db.WorkTasks.CountAsync(t=>t.Title==prefix+"race-a"||t.Title==prefix+"race-b")==1);
        // Inject an actual SQL failure after child persistence, during conversion audit insertion.
        var rollbackSource=await Checklist(conversionParent,"rollback");var rollbackVersion=(await TaskRow(conversionParent)).RowVersion;var rollbackKey=Guid.NewGuid();
        fault.ExpectedChildCode="CV-"+rollbackKey.ToString("N").ToUpperInvariant();fault.Enabled=true;
        try{
            var failed=await Send("owner","/MyWork/Create",Conversion(rollbackSource,rollbackKey,prefix+"rollback-child",Convert.ToBase64String(rollbackVersion),f.People["owner"]));
            Check("Injected late SQL error reaches HTTP failure",failed.Status==500 && fault.Executed && fault.ChildWasPersisted);
        }finally{fault.Enabled=false;}
        Check("SQL rollback preserves source checklist",!(await Item(rollbackSource)).IsArchived);
        var afterRollback=await TaskRow(conversionParent);
        Check("SQL rollback preserves parent RowVersion",rollbackVersion.SequenceEqual(afterRollback.RowVersion));
        await using(var db=f.Db())Check("SQL rollback removes child and all conversion audit writes",!await db.WorkTasks.AnyAsync(t=>t.Code=="CV-"+rollbackKey.ToString("N").ToUpperInvariant()) && !await db.WorkTaskHistories.AnyAsync(h=>h.WorkTaskId==conversionParent && h.Action=="ChecklistConverted" && h.BeforeJson!.Contains("\"ChecklistId\":"+rollbackSource+",")));
        await Http("Retry after SQL rollback succeeds with unchanged request","owner","/MyWork/Create",200,Conversion(rollbackSource,rollbackKey,prefix+"rollback-child",Convert.ToBase64String(rollbackVersion),f.People["owner"]));
        // Separate workspace provides exact, readable privacy/count/aggregate assertions.
        var privacyWorkspace=await Workspace("privacy");int group;int privateTask;
        await using(var db=f.Db()){
            var g=new WorkGroup{WorkspaceId=privacyWorkspace,CreatedByEmployeeId=f.People["owner"],Name=prefix+"privacy-group",Color="#dc2626"};db.Add(g);await db.SaveChangesAsync();group=g.Id;
            var secret=new WorkTask{Code="SECRET-"+Guid.NewGuid().ToString("N"),Title=prefix+"PRIVATE-DO-NOT-EXPOSE",WorkspaceId=privacyWorkspace,WorkGroupId=group,CreatedByEmployeeId=f.People["second"],AssignedToEmployeeId=f.People["second"],Privacy=WorkTaskPrivacy.Private,Visibility=WorkTaskVisibility.Private,Progress=90,Status=WorkTaskStatus.InProgress};db.Add(secret);await db.SaveChangesAsync();privateTask=secret.Id;
        }
        var publicTask=await Create("public-progress",ws:privacyWorkspace);await Progress(publicTask,10);
        await using(var db=f.Db()){var task=await db.WorkTasks.SingleAsync(t=>t.Id==publicTask);task.WorkGroupId=group;await db.SaveChangesAsync();}
        foreach(var actor in new[]{"owner","manager","second"}){
            var html=WebUtility.HtmlDecode(await Http("Privacy scoped list "+actor,actor,$"/MyWork?space=shared&workspaceId={privacyWorkspace}"));
            var seesPrivate=actor=="second";
            Check("Private title visibility matches direct assignment for "+actor,html.Contains(prefix+"PRIVATE-DO-NOT-EXPOSE")==seesPrivate);
            var summary=Regex.Match(html,$"data-source-group=\"{group}\".*?<summary>(.*?)</summary>",RegexOptions.Singleline).Groups[1].Value;
            var expected=seesPrivate?"2 · 50%":"1 · 10%";
            Check("Group count/progress cannot reveal private task to "+actor,Regex.Replace(summary,"\\s+"," ").Contains(expected));
            var response=await Send(actor,"/MyWork/Details/"+privateTask);Check("Private details authorization for "+actor,response.Status==(seesPrivate?200:403));
        }
        await Http("Nonmember with module grant cannot open workspace","outsider",$"/MyWork?space=shared&workspaceId={privacyWorkspace}",403);
        // Declared aggregate parents must reject a child with a narrower audience.
        var narrow=await Send("owner","/MyWork/Create",[("RequestId",Guid.NewGuid()),("Title",prefix+"unsafe-private-child"),("AssignedToEmployeeId",f.People["owner"]),("Space","shared"),("WorkspaceId",workspace),("ParentTaskId",average),("Privacy","Private")]);
        Check("Unsafe private child is rejected under public aggregate parent",narrow.Status==400);
        Check("Rejected child cannot change public aggregate",(await TaskRow(average)).Progress==50);
        }
        var start=new System.Diagnostics.ProcessStartInfo("python",settingsOnly?"tests/NhatTanHRM.Tests/WorkAcceptance/browser-settings.py":"tests/NhatTanHRM.Tests/WorkAcceptance/browser-final.py"){UseShellExecute=false};
        start.Environment["WORK_ACCEPTANCE_URL"]=host.Client.BaseAddress!.ToString();
        start.Environment["WORK_ACCEPTANCE_PASSWORD"]=password;
        using(var browser=System.Diagnostics.Process.Start(start)!){await browser.WaitForExitAsync();Check("Focused browser checks against SQL/Identity host",browser.ExitCode==0);}
        if(settingsOnly){
            using var result=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output,"settings-browser.json")));
            var id=result.RootElement.GetProperty("workspaceId").GetInt32();
            await using var db=f.Db();var settings=await db.WorkWorkspaceSettings.AsNoTracking().SingleAsync(s=>s.WorkspaceId==id);
            Check("Settings tabs preserve stored task privacy",settings.DefaultPrivacy==WorkTaskPrivacy.Restricted);
            Check("Mandatory workflow rules cannot be disabled by forged request",settings.RequireCompletedChildren && settings.RequireCancellationReason);
            Check("Permission save retains workflow; workflow save retains permissions",settings.RequireDescription && settings.RequireAcceptance && settings.MembersCanInviteMembers && !settings.MembersCanComment);
        }
        foreach(var client in clients.Values)client.Dispose();
        Console.WriteLine($"PASS: {checks.Count} SQL/HTTP/Identity acceptance checks; isolated database {f.Database}; Production writes=0.");
    }
}
