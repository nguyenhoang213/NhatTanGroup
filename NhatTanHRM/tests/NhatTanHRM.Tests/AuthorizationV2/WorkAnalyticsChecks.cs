using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkAnalyticsChecks
{
    public static void Run(Action<string,bool> check)
    {
        var utc=new DateTime(2026,12,7,0,0,0,DateTimeKind.Utc);var local=utc.AddHours(7);
        WorkAnalyticsFilter Filter()=>WorkTaskAnalyticsQuery.Normalize(new(){DatePreset="all"},utc);
        bool Denied(Action a){try{a();return false;}catch(RequestRuleException){return true;}}
        WorkTask Task(int id,WorkTaskStatus status=WorkTaskStatus.InProgress)=>new(){Id=id,Title="Công việc "+id,CreatedByEmployeeId=2,AssignedToEmployeeId=2,BranchId=1,DepartmentId=1,Visibility=WorkTaskVisibility.Private,Status=status,CreatedAtUtc=utc.AddDays(-60),DueAt=local.AddDays(-1),Progress=50};
        var completed=Task(2,WorkTaskStatus.Completed);completed.CompletedAt=utc.AddDays(-1);completed.CompletedDueAt=local.AddDays(-1).AddHours(-1);completed.Progress=100;
        var todo=Task(3,WorkTaskStatus.Todo);todo.DueAt=local.AddMinutes(-30);
        var pending=Task(4,WorkTaskStatus.PendingReview);pending.Progress=100;pending.DueAt=local.AddDays(1);
        var cancelled=Task(5,WorkTaskStatus.Cancelled);
        var noDue=Task(6);noDue.DueAt=null;
        var child=Task(7);child.ParentTaskId=1;
        var data=new[]{Task(1),completed,todo,pending,cancelled,noDue,child}.AsQueryable();
        var summary=WorkTaskAnalyticsQuery.Summary(data,utc).Single();
        check("Analytics count includes parent and child once each",summary.Total==7);
        check("100 percent awaiting review is not completed",summary.Completed==1 && summary.PendingReview==1);
        check("Overdue uses Vietnam deadline clock and excludes closed/cancelled/no-deadline",summary.Overdue==3);
        check("On-time uses completion UTC converted against completion deadline snapshot",summary.OnTime==0 && summary.Late==1 && summary.OnTimeRate==0);
        check("No valid completed deadlines yields unavailable rate",WorkTaskAnalyticsQuery.Summary(data.Where(t=>t.Id!=2),utc).Single().OnTimeRate==null);
        var overdue=WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{Metric="overdue"}).Select(t=>t.Id).ToArray();
        check("KPI and overdue list have same population",overdue.Length==summary.Overdue && overdue.Contains(3));
        check("No deadline list does not invent a due value",WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{Metric="noDeadline"}).Single().Id==6);
        check("Root-only and child-only are disjoint",WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{Tree="roots"}).Count()==6 && WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{Tree="children"}).Single().Id==7);
        check("A person appearing as creator and assignee still counts once",WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{PersonId=2}).Count()==7);
        check("Nonmatching person never expands the scope",!WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{PersonId=99}).Any());
        var month=WorkTaskAnalyticsQuery.Normalize(new(){DatePreset="thisMonth"},utc);
        check("Default activity population keeps prior-month outstanding tasks",WorkTaskAnalyticsQuery.Apply(null!,data,month).Any(t=>t.Id==1));
        check("Explicit created-date population filters prior-month tasks",!WorkTaskAnalyticsQuery.Apply(null!,data,month with{DateBasis="created"}).Any());
        var dueToday=Task(8);dueToday.DueAt=local.Date.AddHours(23).AddMinutes(59);
        check("Due-date end includes full Vietnam day",WorkTaskAnalyticsQuery.Apply(null!,new[]{dueToday}.AsQueryable(),Filter() with{DateBasis="due",FromDate=new(2026,12,7),ToDate=new(2026,12,7)}).Any());
        var bands=Enumerable.Range(0,5).SelectMany(b=>WorkTaskAnalyticsQuery.Apply(null!,data,Filter() with{OverdueBand=b}).Select(t=>t.Id)).ToArray();
        check("Overdue buckets partition open overdue tasks without duplication",bands.Length==summary.Overdue && bands.Distinct().Count()==bands.Length);
        check("Missing assignment date cannot be selected as a fake event",Denied(()=>WorkTaskAnalyticsQuery.Normalize(new(){DateBasis="assigned"},utc)));
        check("Invalid progress range is rejected",Denied(()=>WorkTaskAnalyticsQuery.Normalize(new(){ProgressFrom=80,ProgressTo=20},utc)));
        check("Oversized multi-filter is rejected",Denied(()=>WorkTaskAnalyticsQuery.Normalize(new(){BranchIds=Enumerable.Range(1,101).ToArray()},utc)));
        var privateTask=Task(10);var own=Task(11);own.CreatedByEmployeeId=1;
        var workspace=new WorkWorkspace{Id=1,OwnerEmployeeId=1,Settings=new(){MembersCanViewAllTasks=true}};
        var sharedPrivate=Task(12);sharedPrivate.WorkspaceId=1;sharedPrivate.Workspace=workspace;sharedPrivate.Privacy=WorkTaskPrivacy.Private;
        var shared=Task(13);shared.WorkspaceId=1;shared.Workspace=workspace;shared.Privacy=WorkTaskPrivacy.Public;
        var otherBranch=Task(14);otherBranch.WorkspaceId=1;otherBranch.Workspace=workspace;otherBranch.Privacy=WorkTaskPrivacy.Public;otherBranch.BranchId=2;
        var all=new[]{privateTask,own,sharedPrivate,shared,otherBranch}.AsQueryable();
        var allowed=all.Where(WorkWorkspaceAccess.ReadPredicate(1));
        check("Management-wide scope never opens unrelated personal or shared private tasks",allowed.Count()==3 && !allowed.Any(t=>t.Id==10 || t.Id==12));
        var v2=new ScopeSnapshotV2(DataScopeV2.OwnBranch,1,1,1,new HashSet<int>());
        var scope=new PermissionScopeSnapshot(false,false,new HashSet<int>{1},new HashSet<int>(),false,false,new HashSet<int>(),new HashSet<int>()){EmployeeId=1,V2Scope=v2};
        check("Organization scope is intersected before aggregation",WorkTaskAnalyticsQuery.Scope(allowed,scope).Count()==2);
        var hiddenParent=Task(15);hiddenParent.ParentTaskId=10;hiddenParent.CreatedByEmployeeId=1;
        var source=new[]{privateTask,hiddenParent}.AsQueryable().Where(WorkWorkspaceAccess.ReadPredicate(1));
        check("Hidden parent cannot leak through tree context",!WorkTaskTreeQuery.Ancestors(source,source.Where(t=>t.Id==15)).Any());
        var defaults=new WorkAnalyticsLayout();
        check("Dashboard defaults enable only four required widgets",defaults.Widgets.Where(w=>w.Enabled).Select(w=>w.Id).SequenceEqual(new[]{"stats","status","timeline","branch"}));
        check("Hidden and collapsed widgets do not request data",!defaults.Shows("employee") && !new WorkAnalyticsLayout{Collapsed=true}.Shows("status"));
        var json=JsonSerializer.Serialize(defaults);check("Dashboard configuration round-trips",WorkAnalyticsLayout.Parse(json).Widgets.Length==10);
        check("Unknown widget is rejected",Denied(()=>WorkAnalyticsLayout.Parse(json.Replace("\"stats\"","\"untrusted\""))));
        defaults.Columns=defaults.Columns.Select(c=>c.Id=="title"?c with{Visible=false}:c).ToArray();
        check("Pinned title column cannot be hidden",Denied(()=>WorkAnalyticsLayout.Parse(JsonSerializer.Serialize(defaults))));
        var url=WorkAnalyticsLinks.Link("/WorkManagement",Filter() with{BranchIds=[1,2],WorkspaceIds=[3]},new{tab="all",statuses=new[]{4}});
        check("Chart drilldown retains multi-value scope filters",url.Contains("branchIds=1") && url.Contains("branchIds=2") && url.Contains("workspaceIds=3") && url.Contains("statuses=4"));
        using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=offline;Database=HRM_DB;Integrated Security=true;TrustServerCertificate=true").Options,new Microsoft.AspNetCore.Http.HttpContextAccessor());
        var query=WorkTaskAnalyticsQuery.Allowed(db,scope);
        check("SQL applies membership/privacy and organization scope",query.ToQueryString().Contains("WorkWorkspaceMembers") && query.ToQueryString().Contains("BranchId"));
        check("Analytics grouping translates to SQL",WorkTaskAnalyticsQuery.Groups(query,"status",utc).ToQueryString().Contains("GROUP BY"));
        check("Analytics aggregate translates to SQL",WorkTaskAnalyticsQuery.Summary(query,utc).ToQueryString().Contains("COUNT"));
        check("Multi-filters and event date translate to SQL",WorkTaskAnalyticsQuery.Apply(db,query,Filter() with{Statuses=[WorkTaskStatus.InProgress],ParticipantIds=[1,2],DateBasis="completed",FromDate=new(2026,12,1)}).ToQueryString().Contains("WorkTaskParticipants"));
        check("Dashboard preference has bounded size and existing concurrency",db.Model.FindEntityType(typeof(WorkUserPreference))!.FindProperty("ManagementDashboardJson")!.GetMaxLength()==16000 && db.Model.FindEntityType(typeof(WorkUserPreference))!.FindProperty("RowVersion")!.IsConcurrencyToken);
        check("Dashboard save is an explicitly mapped protected endpoint",EndpointRegistryV2.All.Any(e=>e.Controller=="WorkManagement" && e.Action=="SaveDashboard" && e.Verb=="POST"));
        var resolver=new EndpointResourceResolverV2(db);
        var admin=new AccountStateV2("admin",true,null,1,true,true,null,false,null,null);
        var landing=resolver.ResolveAsync(EndpointRegistryV2.Find("WorkManagement","Index","GET")!,new Dictionary<string,object?>(),admin).GetAwaiter().GetResult();
        check("Unlinked verified admin may observe public work",landing.Guard==true && landing.Reason=="WorkManagementObservation");
        var layout=resolver.ResolveAsync(EndpointRegistryV2.Find("WorkManagement","SaveDashboard","POST")!,new Dictionary<string,object?>(),admin).GetAwaiter().GetResult();
        check("Unlinked verified admin may save own dashboard",layout.Guard==true && layout.Reason=="OwnManagementLayout");
        foreach(var action in new[]{"Export","DeleteTask"}){
            var entry=EndpointRegistryV2.All.Single(e=>e.Controller=="WorkManagement" && e.Action==action);
            var denied=resolver.ResolveAsync(entry,new Dictionary<string,object?>(),admin).GetAwaiter().GetResult();
            check("Unlinked admin cannot use management data/action "+action,denied.Guard==false && denied.Reason=="ActiveEmployeeRequired");
        }
        var restricted=Task(16);restricted.WorkspaceId=1;restricted.Workspace=workspace;restricted.Privacy=WorkTaskPrivacy.Restricted;
        var legacy=Task(17);legacy.WorkspaceId=1;legacy.Workspace=workspace;legacy.Visibility=WorkTaskVisibility.Shared;
        var publicPersonal=Task(18);publicPersonal.Privacy=WorkTaskPrivacy.Public;
        var publicRows=all.Concat(new[]{restricted,legacy,publicPersonal}).Where(WorkTaskAnalyticsQuery.PublicWork()).Select(t=>t.Id).ToArray();
        check("Observer sees explicit and legacy shared public tasks only",publicRows.Order().SequenceEqual(new[]{13,14,17}));
        var observer=scope with{EmployeeId=null,SystemWorkObserver=true,V2Scope=new ScopeSnapshotV2(DataScopeV2.All,null,null,null,new HashSet<int>()),Company=true};
        var observerSql=WorkTaskAnalyticsQuery.Allowed(db,observer).ToQueryString();
        check("Observer public query translates without employee membership",observerSql.Contains("Privacy") && !observerSql.Contains("WorkWorkspaceMembers") && observerSql.Contains("IsArchived"));
        var ordinary=admin with{VerifiedSuperAdmin=false};
        foreach(var action in new[]{"Index","Details","SaveDashboard"}){
            var entry=EndpointRegistryV2.All.Single(e=>e.Controller=="WorkManagement" && e.Action==action);
            var denied=resolver.ResolveAsync(entry,new Dictionary<string,object?>(),ordinary).GetAwaiter().GetResult();
            check("Unlinked ordinary account cannot observe work "+action,denied.Guard==false && denied.Reason=="ActiveEmployeeRequired");
        }
    }
}
