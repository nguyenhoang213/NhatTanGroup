using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Primitives;
using System.Globalization;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

static class SystemWorkAuthorizationChecks
{
    public static async Task Run(Action<string,bool> check)
    {
        var http=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("system-work-"+Guid.NewGuid()).ConfigureWarnings(w=>w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options,http);
        db.Roles.AddRange(new IdentityRole{Id="super-role",Name="SuperAdmin",NormalizedName="SUPERADMIN"},new IdentityRole{Id="review-role",Name="Reviewer",NormalizedName="REVIEWER"});
        db.Users.Add(new(){Id="super",UserName="super",isActive=true});
        db.UserRoles.Add(new(){UserId="super",RoleId="super-role"});
        db.AuthV2SuperAdmin.Add(new(){Slot=1,UserId="super"});
        db.AuthV2PolicyState.Add(new(){Slot=1,Version=1,ActorUserId="super"});
        foreach(var id in new[]{42,43}){
            db.Employees.Add(new(){EmployeeID=id,EmployeeCode="RAM"+id,LastName="RAM",FirstName=id.ToString(),BranchID=1,isActive=true});
            db.Users.Add(new(){Id="review-"+id,UserName="review-"+id,EmployeeID=id,isActive=true});
            db.UserRoles.Add(new(){UserId="review-"+id,RoleId="review-role"});
            db.AuthV2UserScopes.Add(new(){UserId="review-"+id,Kind=DataScopeV2.OwnBranch,ActorUserId="super"});
        }
        foreach(var code in new[]{"Schedules.View","Schedules.Approve","PersonalWorkspaces.Create","PersonalWorkTasks.View","PersonalWorkTasks.SharedView","PersonalWorkGroups.View","PersonalWorkTasks.SavePreference","PersonalWorkTasks.Report","PersonalWorkTasks.Export"}){
            var p=PermissionCatalogV2.Find(code)!;
            db.AuthV2Permissions.Add(new(){Id=p.Id,Code=p.Code,CodeNormalized=p.Code.ToUpperInvariant(),ModuleCode=p.Code.Split('.')[0],ActionCode=p.Code.Split('.')[1],IsActive=true,DefaultEligible=true,Category=p.Category,ActionType=p.ActionType});
            if(code.StartsWith("Schedules."))db.AuthV2RoleGrants.Add(new(){RoleId="review-role",PermissionId=p.Id,ActorUserId="super"});
        }
        var workflow=new ApprovalWorkflow{Id=1,BranchId=1,RequestTypeCode=ApprovalRequestTypes.WorkSchedule,IsActive=true,
            Steps=[new(){StepOrder=1,Approvers=[new(){EmployeeId=43}]},new(){StepOrder=2,Approvers=[new(){EmployeeId=42}]}]};
        db.ApprovalWorkflows.Add(workflow);
        await db.SaveChangesAsync();
        var engine=new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db));
        var permissions=new PermissionService(db,http,null!,engine);
        check("Singleton SuperAdmin works without employee link",await SystemWorkAccess.IsAdmin(db,"super",default));
        check("Ordinary schedule approver cannot enter SystemWork",!await SystemWorkAccess.IsAdmin(db,"review-42",default));
        http.HttpContext.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"review-42")],"RAM"));
        var controller=new SystemWorkController(db,permissions,null!){ControllerContext=new(){HttpContext=http.HttpContext}};
        var bindingServices=new ServiceCollection();
        bindingServices.AddLogging();
        bindingServices.AddControllersWithViews();
        using var bindingProvider=bindingServices.BuildServiceProvider();
        var bindingController=new SystemWorkController(db,permissions,null!){ControllerContext=new(){HttpContext=new DefaultHttpContext{RequestServices=bindingProvider}}};
        var tabOrder=new WorkWorkspaceTabOrder();
        var formValues=new FormCollection(new Dictionary<string,StringValues>{{"item.WorkspaceId","91"},{"item.SortOrder","0"},{"item.IsPinned","false"},{"item.RowVersion",""}});
        var bound=await bindingController.TryUpdateModelAsync(tabOrder,"item",new FormValueProvider(BindingSource.Form,formValues,CultureInfo.InvariantCulture));
        check("Real MVC form binding accepts empty version for first tab save",bound && bindingController.ModelState.IsValid && tabOrder.RowVersion=="");
        check("SystemWork action itself denies non-admin",await controller.Index(null,null,null,null,ct:default) is ForbidResult);
        check("Project tab order denies non-admin",await controller.SaveTabs([],default) is ForbidResult);
        http.HttpContext.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"super")],"RAM"));
        var withoutEmployee=(ViewResult)await controller.Index(null,null,null,null,ct:default);
        check("SystemWork hides workspace creation when no employee can own it",withoutEmployee.ViewData["CanCreateWorkspace"] is false);
        db.WorkWorkspaces.AddRange(new(){Id=91,Name="A project",OwnerEmployeeId=42},new(){Id=92,Name="B project",OwnerEmployeeId=43});
        await db.SaveChangesAsync();
        check("Administrator without employee or membership can save own project order",await controller.SaveTabs([
            new(){WorkspaceId=92,SortOrder=0},new(){WorkspaceId=91,SortOrder=1}],default) is OkObjectResult);
        var reordered=(ViewResult)await controller.Index(null,null,null,null,ct:default);
        check("Reload restores saved project order",((NhatTanHRM.Models.ViewModels.MyWorkViewModel)reordered.Model!).Workspaces.Select(w=>w.Id).SequenceEqual([92,91]));
        check("Project ordering belongs only to current account",await db.WorkWorkspaceUserPreferences.AllAsync(p=>p.UserId=="super"));
        check("Project order rejects duplicate projects",await controller.SaveTabs([new(){WorkspaceId=91},new(){WorkspaceId=91}],default) is BadRequestResult);
        check("Project order rejects missing projects",await controller.SaveTabs([new(){WorkspaceId=999}],default) is BadRequestObjectResult);
        check("Project order rejects stale versions",await controller.SaveTabs([new(){WorkspaceId=91,RowVersion="stale"}],default) is ConflictObjectResult);
        var creator=new Employee{EmployeeID=44,EmployeeCode="RAM44",LastName="RAM",FirstName="Creator",BranchID=1,isActive=true};
        db.Employees.Add(creator);
        (await db.Users.SingleAsync(u=>u.Id=="super")).EmployeeID=44;
        await db.SaveChangesAsync();
        // Linking a profile takes effect on the next request, with a fresh authorization store.
        permissions=new PermissionService(db,http,null!,new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db)));
        controller=new SystemWorkController(db,permissions,null!){ControllerContext=new(){HttpContext=http.HttpContext}};
        var withEmployee=(ViewResult)await controller.Index(null,null,null,null,ct:default);
        check("SystemWork exposes workspace creation for an authorized active owner",withEmployee.ViewData["CanCreateWorkspace"] is true);
        creator.isActive=false;await db.SaveChangesAsync();
        var inactiveOwner=(ViewResult)await controller.Index(null,null,null,null,ct:default);
        check("SystemWork hides workspace creation for an inactive owner",inactiveOwner.ViewData["CanCreateWorkspace"] is false);
        creator.isActive=true;
        var workspace=new WorkWorkspace{Id=90,Name="Shared RAM",OwnerEmployeeId=42,CreatedByEmployeeId=42,
            Members=[new(){EmployeeId=44,Role=WorkWorkspaceRole.Manager,IsActive=true}]};
        db.WorkWorkspaces.Add(workspace);await db.SaveChangesAsync();
        var memberFeatures=(ViewResult)await controller.Index(90,null,null,null,ct:default);
        check("SystemWork reuses workspace tools for an active workspace manager",memberFeatures.ViewData["CanUseWorkspaceFeatures"] is true);
        check("Shared group controls still require their own system permission",memberFeatures.ViewData["CanCreateSharedGroup"] is false);
        db.WorkTasks.AddRange(
            new(){Id=900,Code="RAM-OWN",Title="Own composer",WorkspaceId=90,AssignedToEmployeeId=44,CreatedByEmployeeId=44,Privacy=WorkTaskPrivacy.Private},
            new(){Id=901,Code="RAM-OTHER",Title="Other private",WorkspaceId=90,AssignedToEmployeeId=42,CreatedByEmployeeId=42,Privacy=WorkTaskPrivacy.Private});
        await db.SaveChangesAsync();
        var readable=await SystemWorkAccess.Readable(db,"super").Select(t=>t.Id).ToArrayAsync();
        check("System page retains private tasks created through the reused composer",readable.Contains(900));
        check("Reusing personal workflows does not reveal another employee's private tasks",!readable.Contains(901));
        db.WorkGroups.AddRange(new(){Id=91,WorkspaceId=90,Name="Work RAM",Color="#2563eb"},new(){Id=92,WorkspaceId=90,Name="Empty RAM",Color="#64748b"});
        (await db.WorkTasks.SingleAsync(t=>t.Id==900)).WorkGroupId=91;
        db.WorkTasks.Add(new(){Id=902,Code="RAM-PUBLIC",Title="Public work",WorkspaceId=90,AssignedToEmployeeId=42,CreatedByEmployeeId=42,Privacy=WorkTaskPrivacy.Public});
        await db.SaveChangesAsync();
        var layout=(NhatTanHRM.Models.ViewModels.MyWorkViewModel)((ViewResult)await controller.Index(90,null,null,null,ct:default)).Model!;
        check("Shared layout retains empty groups and counts authorized group work",layout.SharedGroups.Count==2 && layout.SharedGroups.Single(g=>g.Id==91).TaskCount==1 && layout.SharedGroups.Single(g=>g.Id==92).TaskCount==0);
        check("Role tabs count only the administrator's authorized work",layout.TabCounts["all"]==2 && layout.TabCounts["created"]==1 && layout.TabCounts["assigned"]==1);
        var created=(NhatTanHRM.Models.ViewModels.MyWorkViewModel)((ViewResult)await controller.Index(90,null,null,null,tab:"created",ct:default)).Model!;
        check("Role tab filters use the existing personal-work relation rules",created.Tasks.Count==1 && created.Tasks[0].Id==900);
        check("Foreign or missing groups cannot select another workspace",await controller.Index(90,null,null,null,workGroupId:999,ct:default) is BadRequestObjectResult);
        var myWork = new MyWorkController(db, permissions, null!) { ControllerContext = new() { HttpContext = http.HttpContext }, Url = new RamUrls(http.HttpContext) };
        async Task<MyWorkViewModel> Personal(string? keyword=null, string? groupBy=null, int page=1, WorkTaskStatus? status=null) =>
            (MyWorkViewModel)((ViewResult)await myWork.Index(keyword:keyword,datePreset:"all",groupBy:groupBy,page:page,status:status)).Model!;
        var personalModel = await Personal();
        check("Personal defaults to automatic source grouping",personalModel.GroupBy=="source" && personalModel.DisplayGroups.Single().Name==workspace.Name);
        check("Personal role counts match filtered task total",personalModel.Total==personalModel.TabCounts["all"] && personalModel.DisplayGroups.Sum(g=>g.TaskCount)==personalModel.Total);
        var searchModel = await Personal("no-match");
        check("Empty search clears role counts and automatic source groups",searchModel.Total==0 && searchModel.TabCounts.Values.All(n=>n==0) && searchModel.DisplayGroups.Count==0);
        db.WorkPersonalGroups.Add(new(){Id=70,EmployeeId=44,Name="My custom group"});
        db.WorkPersonalGroupTasks.Add(new(){WorkPersonalGroupId=70,WorkTaskId=900});
        await db.SaveChangesAsync();
        var customModel=await Personal();
        check("Explicit personal classification overrides source without changing original group",customModel.DisplayGroups.Single(g=>g.PersonalGroupId==70).TaskCount==1 && (await db.WorkTasks.SingleAsync(t=>t.Id==900)).WorkGroupId==91);
        var preferences = new MyWorkController(db,permissions,null!) { ControllerContext = new() { HttpContext = http.HttpContext } };
        check("Grouping preference saved through existing permission and version flow",await preferences.SavePreference("all","list","{\"groupBy\":\"priority\"}",null,null,null,default) is JsonResult);
        check("Personal grouping restored from current user's preferences",(await Personal()).GroupBy=="priority");
        check("Explicit URL grouping overrides saved preference",(await Personal(groupBy:"none")).GroupBy=="none");
        for(var n=0;n<28;n++)db.WorkTasks.Add(new(){Id=10000+n,Code="PAGE-"+n,Title="Paging test "+n,CreatedByEmployeeId=44,AssignedToEmployeeId=44,Visibility=WorkTaskVisibility.Private});
        await db.SaveChangesAsync();
        var secondPage=await Personal("Paging test",groupBy:"source",page:2);
        check("Filtered role counts and totals remain consistent across pagination",secondPage.Total==28 && secondPage.TabCounts["all"]==28 && secondPage.Tasks.Count==3 && secondPage.DisplayGroups.Single(g=>g.Key=="personal:unassigned").TaskCount==28);
        var emptyStatus=await Personal("Paging test",status:WorkTaskStatus.Completed);
        check("Status filter clears role counts together with the list",emptyStatus.Total==0 && emptyStatus.TabCounts.Values.All(n=>n==0));
        check("Status cards retain the full readable filter scope",emptyStatus.Counters.Total==28 && emptyStatus.Counters.FilteredTotal==0);
        var calendarModel=(MyWorkViewModel)((ViewResult)await myWork.Index(view:"calendar",datePreset:"all",keyword:"Paging test")).Model!;
        check("Calendar role counts match the displayed date scope",calendarModel.TabCounts["all"]==calendarModel.Total);
        var exporter=new SystemWorkController(db,permissions,null!){ControllerContext=new(){HttpContext=http.HttpContext}};
        var taskExport=(FileContentResult)await exporter.Export(90,"Own",null,null,ct:default);
        using(var workbook=new ClosedXML.Excel.XLWorkbook(new MemoryStream(taskExport.FileContents)))
        {
            var names=workbook.Worksheets.First().CellsUsed().Select(c=>c.GetString()).ToArray();
            check("System export uses the same filtered authorized task query",names.Contains("Own composer") && !names.Contains("Other private") && !names.Contains("Public work"));
        }
        await using(var sql=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=RAM_TRANSLATION_ONLY;Integrated Security=True;TrustServerCertificate=True").Options,http))
        {
            var text=SystemWorkAccess.Readable(sql,"super").ToQueryString();
            check("System task ownership filter translates to SQL without opening a connection",
                text.Contains("AspNetUsers") && text.Contains("CreatedByEmployeeId"));
        }
        workspace.Members.Single().IsActive=false;await db.SaveChangesAsync();
        var observerFeatures=(ViewResult)await controller.Index(90,null,null,null,ct:default);
        check("Global observation does not silently grant workspace membership",observerFeatures.ViewData["CanUseWorkspaceFeatures"] is false);
        db.Employees.Add(new(){EmployeeID=45,EmployeeCode=SystemWorkAccess.AdministratorEmployeeCode,
            LastName="System",FirstName="Administrator",isActive=true});await db.SaveChangesAsync();
        var employees=new EmployeeController(db,null!,null!){ControllerContext=new(){HttpContext=http.HttpContext}};
        var employeeList=(ViewResult)await employees.Index();
        check("Technical administrator is excluded from employee lists without hiding real staff",
            ((IEnumerable<Employee>)employeeList.Model!).Select(e=>e.EmployeeID).Order().SequenceEqual(new[]{42,43,44}));
        var systemSearch=(ViewResult)await employees.Index(keyword:SystemWorkAccess.AdministratorEmployeeCode);
        check("Employee search cannot surface the technical administrator",!((IEnumerable<Employee>)systemSearch.Model!).Any());
        var exported=(FileContentResult)await employees.ExportToExcel(null);
        using(var workbook=new ClosedXML.Excel.XLWorkbook(new MemoryStream(exported.FileContents)))
            check("Employee Excel uses the same technical-profile exclusion",
                !workbook.Worksheets.First().CellsUsed().Any(c=>c.GetString()==SystemWorkAccess.AdministratorEmployeeCode));
        http.HttpContext.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"review-42")],"RAM"));
        check("Configured branch level2 is recognized",await SchedulePastEditAccess.IsConfiguredLevel2(db,"review-42",1,default));
        check("Level1 does not inherit level2 editing",!await SchedulePastEditAccess.IsConfiguredLevel2(db,"review-43",1,default));
        check("Level2 from another branch cannot edit",!await SchedulePastEditAccess.IsConfiguredLevel2(db,"review-42",2,default));
        var yesterday=SchedulePastEditAccess.Today.AddDays(-1);
        WorkSchedulePlanner.Change Change(DateOnly date)=>new(null,new(){WorkDate=date,EmployeeId=43,BranchId=1,IsDayOff=true});
        check("Scoped level2 can edit past without global Plan or Save grant",await SchedulePastEditAccess.Allows(db,permissions,"review-42",1,[Change(yesterday)],default));
        check("Scoped level2 cannot use past authority for today",!await SchedulePastEditAccess.Allows(db,permissions,"review-42",1,[Change(SchedulePastEditAccess.Today)],default));
        check("Level1 cannot use past authority",!await SchedulePastEditAccess.Allows(db,permissions,"review-43",1,[Change(yesterday)],default));
        var state=(await new RequestAuthorizationStoreV2(db).LoadAsync("review-42"))!;
        var endpoint=NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find("WorkSchedule","SaveBatch","POST")!;
        var resolver=new NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointResourceResolverV2(db);
        var evaluator=new EndpointAuthorizationEvaluatorV2(engine);
        foreach(var date in new[]{yesterday,SchedulePastEditAccess.Today,SchedulePastEditAccess.Today.AddDays(1)}){
            var edits=new NhatTanHRM.Models.ViewModels.ScheduleBatchEdit[]{new(43,1,date,null,null,null,null,true)};
            var args=new Dictionary<string,object?>{{"edits",edits}};
            var original=await resolver.ResolveAsync(endpoint,args,state.Account,default);
            var runtime=await AuthorizationRuntimePolicyV2.ResolveAsync(db,endpoint,args,state,original,default);
            check("Runtime endpoint permits only past dates for approver: "+date,(await evaluator.EvaluateAsync("review-42",runtime,state.PolicyVersion,default)).Allowed==(date<SchedulePastEditAccess.Today));
        }
        workflow.IsActive=false;await db.SaveChangesAsync();
        check("Disabling workflow immediately revokes past-edit membership",!await SchedulePastEditAccess.IsConfiguredLevel2(db,"review-42",1,default));
        workflow.IsActive=true;var user=await db.Users.SingleAsync(u=>u.Id=="review-42");user.LockoutEnd=DateTimeOffset.UtcNow.AddHours(1);await db.SaveChangesAsync();
        check("Locked reviewer cannot use level2 assignment",!await SchedulePastEditAccess.IsConfiguredLevel2(db,"review-42",1,default));
        check("Authorization checks use RAM only",db.Database.ProviderName=="Microsoft.EntityFrameworkCore.InMemory");
    }

    private sealed class RamUrls(HttpContext http) : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new(http,new Microsoft.AspNetCore.Routing.RouteData(),new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        public string? Action(Microsoft.AspNetCore.Mvc.Routing.UrlActionContext context) => "/MyWork/Export";
        public string? Content(string? path) => path;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? name,object? values) => null;
        public string? RouteUrl(Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext context) => null;
    }
}
