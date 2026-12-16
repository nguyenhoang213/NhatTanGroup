using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Workspace;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


if (args.Contains("--read-only-work-reports")) { await WorkReportsReadOnlyChecks.Run(); return; }
if (args.Contains("--read-only-work-analytics")) { await WorkAnalyticsReadOnlyChecks.Run(); return; }
if (args.Contains("--read-only-dashboard-checks")) { await DashboardReadOnlyChecks.Run(); return; }
if (args.Contains("--read-only-controller-checks")) { await PerformanceReadOnlyChecks.RunControllerChecksAsync(); return; }
if (args.Contains("--read-only-index-checks")) { await AttendanceIndexReadChecks.RunAsync(); return; }
if (args.Contains("--read-only-query-checks")) { await PerformanceReadOnlyChecks.RunQueryChecksAsync(); return; }
if (args.Contains("--read-only-performance")) { await PerformanceReadOnlyChecks.RunAsync(); return; }

// No host startup, connection, database creation, migration application or business writes.
int checks = 0;
void Check(string name, bool ok) { if (!ok) throw new Exception("FAIL: " + name); checks++; Console.WriteLine("PASS: " + name); }
var w = new WorkWorkspace { Id = 10, Name = "A", OwnerEmployeeId = 1,
    Members = [new() { EmployeeId = 2, Role = WorkWorkspaceRole.Manager }, new() { EmployeeId = 3 }, new() { EmployeeId = 4 }] };
Check("Exactly one effective owner and no duplicate owner row required", WorkWorkspaceAccess.Role(w,1)==WorkWorkspaceRole.Owner && w.Members.All(m=>m.Role!=WorkWorkspaceRole.Owner));
Check("Owner and manager can manage; member and outsider cannot", WorkWorkspaceAccess.CanManage(w,1) && WorkWorkspaceAccess.CanManage(w,2) && !WorkWorkspaceAccess.CanManage(w,3) && !WorkWorkspaceAccess.CanManage(w,9));
foreach(var actor in new[]{1,2,3,4,9}) Check("Owner cannot be removed by actor " + actor,!WorkWorkspaceAccess.CanRemove(w,actor,1));
Check("Manager cannot remove self or another manager",!WorkWorkspaceAccess.CanRemove(w,2,2));
Check("Manager can only remove regular member",WorkWorkspaceAccess.CanRemove(w,2,3) && !WorkWorkspaceAccess.CanRemove(w,3,2));
Check("Member cannot remove another member",!WorkWorkspaceAccess.CanRemove(w,3,4));
var task = new WorkTask { Id=50,WorkspaceId=w.Id,Workspace=w,CreatedByEmployeeId=4,AssignedToEmployeeId=4,ReviewerEmployeeId=4,Status=WorkTaskStatus.PendingReview,
    Participants=[new(){EmployeeId=4,Role=WorkTaskParticipantRole.Collaborator},new(){EmployeeId=4,Role=WorkTaskParticipantRole.Follower}] };
foreach(var actor in new[]{1,2,3,4,9}) Check("Private task source ACL actor " + actor,WorkWorkspaceAccess.ReadPredicate(actor).Compile()(task)==(actor==4));
task.Visibility=WorkTaskVisibility.Shared;
foreach(var actor in new[]{1,2,3,4,9}) Check("Shared task member ACL actor " + actor,WorkWorkspaceAccess.ReadPredicate(actor).Compile()(task)==(actor!=9));
foreach(var tab in new[]{"all","assigned","created","collaborating","following","reviewing"}) {
    var selected=new[]{task}.AsQueryable().Where(WorkWorkspaceAccess.ReadPredicate(4)).Where(WorkWorkspaceAccess.RelationPredicate(4,tab)).ToArray();
    Check("Same task Id once in personal relation " + tab,selected.Length==1 && selected[0].Id==50 && ReferenceEquals(selected[0],task));
}
w.Members.Single(m=>m.EmployeeId==4).IsActive=false;
Check("Removal revokes even creator/assignee/reviewer source access",!WorkWorkspaceAccess.ReadPredicate(4).Compile()(task));
var personalGroup = new WorkPersonalGroup { Id=90,EmployeeId=4 };
var overlay = new WorkPersonalGroupTask { WorkPersonalGroupId=90,WorkTaskId=50,Task=task,Group=personalGroup };
Check("Personal group overlay does not grant source access",overlay.WorkTaskId==50 && !WorkWorkspaceAccess.ReadPredicate(4).Compile()(overlay.Task));
w.Members.Single(m=>m.EmployeeId==4).IsActive=true;
task.WorkGroupId=7;
Check("Personal classification preserves source workspace/group/task Id",overlay.Task.WorkspaceId==10 && overlay.Task.WorkGroupId==7 && overlay.Task.Id==50);
foreach(var status in Enum.GetValues<WorkTaskStatus>()) {
    task.Status=status;
    Check("Unfinished assignee responsibility " + status,WorkWorkspaceAccess.HasResponsibility(task,4)==(status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)));
}
task.AssignedToEmployeeId=3;task.ReviewerEmployeeId=2;task.Status=WorkTaskStatus.Todo;
Check("Review responsibility blocks removal before PendingReview too",WorkWorkspaceAccess.HasResponsibility(task,2));
task.IsArchived=true;
Check("Archived unfinished responsibility remains protected",WorkWorkspaceAccess.HasResponsibility(task,2));
Check("Archived task excluded from active lists",!WorkWorkspaceAccess.ReadPredicate(3).Compile()(task));
task.IsArchived=false;task.ParentTaskId=999;
Check("Directly related child is visible without parent",WorkWorkspaceAccess.ReadPredicate(3).Compile()(task) && WorkWorkspaceAccess.RelationPredicate(3,"assigned").Compile()(task));
task.WorkspaceId=null;task.Workspace=null;task.Visibility=WorkTaskVisibility.Private;
Check("Personal-origin tasks preserve direct relationships",WorkWorkspaceAccess.ReadPredicate(3).Compile()(task));
Check("Legacy shared without approved mapping is not exposed",!WorkWorkspaceAccess.ReadPredicate(9).Compile()(task));
WorkWorkspaceAccess.TransferOwner(w,1,3);
Check("Ownership transfer retains old owner as manager",w.OwnerEmployeeId==3 && WorkWorkspaceAccess.Role(w,1)==WorkWorkspaceRole.Manager);
Check("Transferred owner is counted exactly once; membership history retained",w.Members.Single(m=>m.EmployeeId==3).IsActive==false && w.Members.Count(m=>m.IsActive)+1==4);
foreach(var pair in new[]{(Actor:2,Target:4),(Actor:4,Target:2),(Actor:3,Target:9),(Actor:3,Target:3)}) {
    var rejected=false;try{WorkWorkspaceAccess.TransferOwner(w,pair.Actor,pair.Target);}catch(RequestRuleException){rejected=true;}
    Check($"Unsafe ownership transfer rejected {pair.Actor}->{pair.Target}",rejected && w.OwnerEmployeeId==3);
}
w.IsArchived=true;var archivedTransfer=false;try{WorkWorkspaceAccess.TransferOwner(w,3,4);}catch(RequestRuleException){archivedTransfer=true;}
Check("Archived workspace cannot transfer ownership before restore",archivedTransfer && w.OwnerEmployeeId==3);

var guard = new NoConnection();
using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=invalid.invalid;Database=NeverConnected;Integrated Security=True;Encrypt=True").AddInterceptors(guard).Options,new HttpContextAccessor());
PerformanceTreeChecks.Run(db, Check);
var sql=WorkWorkspaceAccess.Personal(db,3).ToQueryString();
Check("Personal source query translates server-side with membership predicates",sql.Contains("WorkWorkspaceMembers") && sql.Contains("WorkspaceId") && sql.Contains("EXISTS"));
var writableSql=WorkWorkspaceAccess.Writable(db,3).ToQueryString();
Check("All source writes filter archived workspaces",writableSql.Contains("IsArchived") && writableSql.Contains("WorkWorkspaces"));
Check("Read queries do not duplicate via materialized participant joins",!sql.Contains("SELECT DISTINCT"));
Check("Runtime model matches additive migration snapshot",!db.Database.HasPendingModelChanges());
var workspaceTypes=new[]{typeof(WorkWorkspace),typeof(WorkWorkspaceMember),typeof(WorkWorkspaceSettings),typeof(WorkWorkspaceHistory),typeof(WorkWorkspaceUserPreference)};
Check("All workspace foreign keys restrict deletes",workspaceTypes.Select(t=>db.Model.FindEntityType(t)!).SelectMany(t=>t.GetForeignKeys()).All(f=>f.DeleteBehavior==DeleteBehavior.Restrict));
Check("Membership unique workspace and employee",db.Model.FindEntityType(typeof(WorkWorkspaceMember))!.FindPrimaryKey()!.Properties.Select(p=>p.Name).SequenceEqual(new[]{"WorkspaceId","EmployeeId"}));
Check("Workspace creation retries have a unique creator/request key",db.Model.FindEntityType(typeof(WorkWorkspace))!.GetIndexes().Any(i=>i.IsUnique && i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"CreatedByEmployeeId","CreationKey"})));
Check("Workspace owner required",!db.Model.FindEntityType(typeof(WorkWorkspace))!.FindProperty("OwnerEmployeeId")!.IsNullable);
Check("Aggregate and tab preferences have database concurrency tokens",new[]{typeof(WorkWorkspace),typeof(WorkWorkspaceUserPreference),typeof(WorkGroup),typeof(WorkPersonalGroup),typeof(WorkTask)}.All(t=>db.Model.FindEntityType(t)!.FindProperty("RowVersion")!.IsConcurrencyToken));
var assembly=db.GetService<IMigrationsAssembly>();var migrationId=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddExplicitWorkspaces"));
var migration=assembly.CreateMigration(assembly.Migrations[migrationId],db.Database.ProviderName!);
Check("Migration creates exactly five workspace tables",migration.UpOperations.OfType<CreateTableOperation>().Select(t=>t.Name).Order().SequenceEqual(new[]{"WorkWorkspaces","WorkWorkspaceMembers","WorkWorkspaceSettings","WorkWorkspaceHistories","WorkWorkspaceUserPreferences"}.Order()));
Check("Migration contains only additive schema and permission metadata",migration.UpOperations.All(o=>o is AddColumnOperation or CreateTableOperation or CreateIndexOperation or AddForeignKeyOperation || o is InsertDataOperation i && i.Table=="AuthV2Permissions"));
var inserts=migration.UpOperations.OfType<InsertDataOperation>().ToArray();
Check("Exactly ten new permissions, no grants or business rows",inserts.Sum(i=>i.Values.GetLength(0))==10 && inserts.All(i=>i.Table=="AuthV2Permissions"));
Check("New permissions not eligible for implicit defaults",inserts.All(i=>Enumerable.Range(0,i.Values.GetLength(0)).All(row=>i.Values[row,Array.IndexOf(i.Columns,"DefaultEligible")] is false)));
var migrationSql=db.GetService<IMigrator>().GenerateScript("20261204081048_AllowSystemWorkflowReassignment",migrationId);
Directory.CreateDirectory("artifacts");
await File.WriteAllTextAsync("artifacts/workspace-phase1-migration.sql",migrationSql);
Check("Offline SQL adds schema without dropping business tables",migrationSql.Contains("CREATE TABLE [WorkWorkspaces]") && !migrationSql.Contains("DROP TABLE") && !migrationSql.Contains("UPDATE [WorkTasks]"));
Check("SQL contains no role/user/default grants",!migrationSql.Contains("INSERT INTO [AuthV2RoleGrants]") && !migrationSql.Contains("INSERT INTO [AuthV2UserOverrides]") && !migrationSql.Contains("INSERT INTO [DefaultPermissions]"));
Check("Old permission IDs retained; new IDs appended after 148",PermissionCatalogV2.Find("PersonalWorkGroups.Delete")!.Id==148 && PermissionCatalogV2.Find("PersonalWorkspaces.Create")!.Id==149 && PermissionCatalogV2.Find("Workspaces.AddMember")!.Id==158);
Check("Endpoint manifest exactly matches discovered MVC declarations",EndpointRegistryV2.All.Select(e=>e.Key).Order(StringComparer.Ordinal).SequenceEqual(EndpointRegistryV2.DiscoverMvcDeclarations()));
Check("All new routes explicit and supported",EndpointRegistryV2.All.Where(e=>e.Controller=="Workspaces").Count()==17 && EndpointRegistryV2.All.Where(e=>e.Controller=="Workspaces").All(e=>EndpointRegistryV2.Template(e).Family=="Workspace"));
foreach(var controller in new[]{"MyWork","WorkManagement","WorkReports","Workspaces"}) {
    var endpoint=EndpointRegistryV2.All.First(e=>e.Controller==controller);
    var denied=await new EndpointResourceResolverV2(db).ResolveAsync(endpoint,new Dictionary<string,object?>(),new AccountStateV2("user",true,null,1,true,false,3,false,7,8),default);
    Check("Inactive employee rejected before metadata lookup: "+controller,denied.Guard==false && denied.Reason=="ActiveEmployeeRequired");
}
var actorState=new AccountStateV2("user",true,null,1,true,false,3,true,7,8);
var states=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,!p.Code.StartsWith("PersonalWorkspaces.")&&p.Code!="Workspaces.AddMember",p.Dependencies));
AuthorizationStateV2 State(IReadOnlySet<string> roles,IReadOnlyDictionary<string,OverrideEffectV2>? overrides=null)=>new(actorState,new(DataScopeV2.All,3,7,8,new HashSet<int>()),states,roles,new HashSet<string>(),overrides??new Dictionary<string,OverrideEffectV2>(),1);
var memory=new MemoryStore { State=State(new HashSet<string>{"PersonalWorkTasks.View","PersonalWorkTasks.SharedCreate"}) };
var engine=new AuthorizationEngineV2(memory);
Check("Old shared-create does not grant workspace creation",!(await engine.CheckAsync("user","PersonalWorkspaces.Create")).Allowed);
memory.State=State(new HashSet<string>{"PersonalWorkspaces.Create"});
Check("Explicit grant allows new workspace permission",(await engine.CheckAsync("user","PersonalWorkspaces.Create")).Allowed);
memory.State=State(new HashSet<string>{"PersonalWorkspaces.Create"},new Dictionary<string,OverrideEffectV2>{{"PersonalWorkspaces.Create",OverrideEffectV2.Deny}});
Check("User deny still defeats workspace role grants",!(await engine.CheckAsync("user","PersonalWorkspaces.Create")).Allowed);
memory.State=State(new HashSet<string>{"PersonalWorkspaces.Create"}) with {Account=actorState with {Active=false}};
Check("Inactive account cannot create workspace",!(await engine.CheckAsync("user","PersonalWorkspaces.Create")).Allowed);
memory.State=State(new HashSet<string>{"PersonalWorkspaces.Create"}) with {Account=actorState with {EmployeeActive=false}};
Check("Inactive employee cannot use workspace permissions",!(await engine.CheckAsync("user","PersonalWorkspaces.Create")).Allowed);
// Phase 2: pure policy/model/SQL generation; the interceptor forbids any connection.
var customId=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkspaceCustomization"));
var custom=assembly.CreateMigration(assembly.Migrations[customId],db.Database.ProviderName!);
Check("Phase2 only additive columns, checks and permission metadata",custom.UpOperations.All(o=>o is AddColumnOperation or AddCheckConstraintOperation || o is InsertDataOperation i && i.Table=="AuthV2Permissions"));
Check("Phase2 adds no replacement tables",!custom.UpOperations.OfType<CreateTableOperation>().Any());
var customInserts=custom.UpOperations.OfType<InsertDataOperation>().ToArray();
Check("Phase2 exactly two explicit permissions, no default grants",customInserts.Sum(i=>i.Values.GetLength(0))==2 && customInserts.All(i=>Enumerable.Range(0,i.Values.GetLength(0)).All(r=>i.Values[r,Array.IndexOf(i.Columns,"DefaultEligible")] is false)));
Check("Phase2 permission IDs append only",PermissionCatalogV2.Find("PersonalWorkspaces.Configure")!.Id==159 && PermissionCatalogV2.Find("PersonalWorkspaces.MoveTask")!.Id==160);
foreach(var code in new[]{"PersonalWorkspaces.Configure","PersonalWorkspaces.MoveTask","PersonalWorkTasks.Edit","PersonalWorkTasks.MoveSpace","PersonalWorkTasks.Accept","PersonalWorkTasks.RequestExtension","PersonalWorkTasks.DecideExtension","PersonalWorkTasks.RequestTransfer","PersonalWorkTasks.DecideTransfer","PersonalWorkTasks.RequestReopen","PersonalWorkTasks.DecideReopen"}){
    memory.State=State(new HashSet<string>{"PersonalWorkTasks.View","PersonalWorkspaces.Edit"});
    Check("Existing grants never imply "+code,!(await engine.CheckAsync("user",code)).Allowed);
    memory.State=State(new HashSet<string>{code});
    Check("Explicit system grant required for "+code,(await engine.CheckAsync("user",code)).Allowed);
    memory.State=State(new HashSet<string>{code},new Dictionary<string,OverrideEffectV2>{{code,OverrideEffectV2.Deny}});
    Check("System deny defeats workspace role for "+code,!(await engine.CheckAsync("user",code)).Allowed);
}
Check("Phase2 source privacy remains nullable for existing records",custom.UpOperations.OfType<AddColumnOperation>().Single(c=>c.Table=="WorkTasks" && c.Name=="Privacy").IsNullable);
Check("Migration default privacy satisfies its check",Equals(custom.UpOperations.OfType<AddColumnOperation>().Single(c=>c.Name=="DefaultPrivacy").DefaultValue,(byte)3));
Check("Migration preserves previous allowed member capabilities",custom.UpOperations.OfType<AddColumnOperation>().Where(c=>new[]{"MembersCanArchiveTasks","MembersCanAttach","MembersCanComment","MembersCanDownload","MembersCanSelfAssign","MembersCanViewReports"}.Contains(c.Name)).All(c=>Equals(c.DefaultValue,true)));
var customSql=db.GetService<IMigrator>().GenerateScript(migrationId,customId);
await File.WriteAllTextAsync("artifacts/workspace-phase2-migration.sql",customSql);
Check("Phase2 SQL has no business updates, deletes or drops",!customSql.Contains("DROP TABLE") && !customSql.Contains("DELETE FROM") && !customSql.Contains("UPDATE [WorkTasks]"));
Check("Phase2 SQL does not copy grants or seed work",!customSql.Contains("INSERT INTO [AuthV2RoleGrants]") && !customSql.Contains("INSERT INTO [WorkTasks]"));
var cw=new WorkWorkspace{Id=42,OwnerEmployeeId=1,Members=[new(){EmployeeId=2,Role=WorkWorkspaceRole.Manager},new(){EmployeeId=3},new(){EmployeeId=4}]};
foreach(var defaultPrivacy in Enum.GetValues<WorkTaskPrivacy>()){
    cw.Settings.DefaultPrivacy=defaultPrivacy;
    Check("New task uses current default "+defaultPrivacy,WorkWorkspaceConfigurationPolicy.ForNewTask(cw.Settings,null,false)==defaultPrivacy);
    Check("Explicit legacy private creation stays private "+defaultPrivacy,WorkWorkspaceConfigurationPolicy.ForNewTask(cw.Settings,null,true)==WorkTaskPrivacy.Private);
    Check("Explicit task privacy overrides default "+defaultPrivacy,WorkWorkspaceConfigurationPolicy.ForNewTask(cw.Settings,WorkTaskPrivacy.Restricted,false)==WorkTaskPrivacy.Restricted);
}
var privateTask=new WorkTask{Id=200,WorkspaceId=42,Workspace=cw,CreatedByEmployeeId=4,AssignedToEmployeeId=4};
foreach(var privacy in Enum.GetValues<WorkTaskPrivacy>())foreach(var user in new[]{1,2,3,4,9}){
    privateTask.Privacy=privacy;
    var expected=user!=9 && (privacy==WorkTaskPrivacy.Public || user==4 || privacy==WorkTaskPrivacy.Restricted && user is 1 or 2);
    Check($"Privacy {privacy} actor {user}",WorkWorkspaceAccess.ReadPredicate(user).Compile()(privateTask)==expected);
}
cw.Members.Single(m=>m.EmployeeId==4).IsActive=false;
Check("Explicit private participant loses access after removal",!WorkWorkspaceAccess.ReadPredicate(4).Compile()(privateTask));
cw.Members.Single(m=>m.EmployeeId==4).IsActive=true;
privateTask.Privacy=null;privateTask.Visibility=WorkTaskVisibility.Shared;cw.Settings.DefaultPrivacy=WorkTaskPrivacy.Private;
Check("New default privacy does not reinterpret existing shared task",WorkWorkspaceAccess.ReadPredicate(3).Compile()(privateTask));
privateTask.Visibility=WorkTaskVisibility.Private;cw.Settings.DefaultPrivacy=WorkTaskPrivacy.Public;
Check("New default privacy never exposes existing private task",!WorkWorkspaceAccess.ReadPredicate(1).Compile()(privateTask));
foreach(var operation in new[]{"Create","Assign","CreateGroup","EditGroup","MoveTask"})Check("Member initially denied "+operation,!WorkWorkspaceConfigurationPolicy.Allows(cw,3,operation));
cw.Settings.MembersCanComment=false;cw.Settings.MembersCanDownload=false;
foreach(var operation in new[]{"Comment","Download"})Check("Disabled capability "+operation,!WorkWorkspaceConfigurationPolicy.Allows(cw,3,operation) && WorkWorkspaceConfigurationPolicy.Allows(cw,1,operation) && !WorkWorkspaceConfigurationPolicy.Allows(cw,9,operation));
cw.IsArchived=true;foreach(var operation in new[]{"Create","Comment","Attach","EditGroup","MoveTask","Delete"})Check("Archived source forbids "+operation,!WorkWorkspaceConfigurationPolicy.Allows(cw,1,operation));
Check("Archived source permits allowed reading",WorkWorkspaceConfigurationPolicy.Allows(cw,1,"View") && WorkWorkspaceConfigurationPolicy.Allows(cw,1,"Download"));
var config=WorkWorkspaceConfigurationPolicy.From(cw.Settings);config.DefaultPrivacy=WorkTaskPrivacy.Restricted;config.MembersCanCreateTasks=true;
WorkWorkspaceConfigurationPolicy.Apply(config,cw.Settings);
Check("Configuration roundtrip stores privacy and capabilities",cw.Settings.DefaultPrivacy==WorkTaskPrivacy.Restricted && cw.Settings.MembersCanCreateTasks);
var exportConfig=WorkWorkspaceConfigurationPolicy.From(cw.Settings);exportConfig.MembersCanExport=true;WorkWorkspaceConfigurationPolicy.Apply(exportConfig,cw.Settings);Check("Phase8 export capability persists without granting V2",cw.Settings.MembersCanExport);
foreach(var bad in new[]{"{}","null","[null]","[]","[{\"id\":\"title\",\"width\":10,\"visible\":true}]","[{\"id\":\"script\",\"width\":100,\"visible\":true}]","[{\"id\":\"title\",\"width\":200,\"visible\":false}]"}){var rejected=false;try{WorkTablePreferences.Normalize(bad);}catch(RequestRuleException){rejected=true;}Check("Invalid column preferences rejected "+bad,rejected);}
var normalized=WorkTablePreferences.Columns("[{\"id\":\"source\",\"width\":180,\"visible\":false}]");
Check("Preferences preserve required title and complete missing columns",normalized.Length==9 && normalized[0].Id=="title" && normalized[^1].Id=="actions" && !normalized.Single(c=>c.Id=="source").Visible);
var unknownFilter=false;try{WorkTablePreferences.NormalizeFilters("{\"employeeId\":\"99\"}");}catch(RequestRuleException){unknownFilter=true;}
Check("Stored filters cannot introduce arbitrary authorization fields",unknownFilter);
Check("Personal layout version is a database concurrency token",db.Model.FindEntityType(typeof(WorkUserPreference))!.FindProperty("RowVersion")!.IsConcurrencyToken);
var groupQuery=WorkWorkspaceQueries.Groups(db,42,3,true).ToQueryString();
Check("Group statistics SQL honors membership, privacy and leaf progress",groupQuery.Contains("Privacy") && groupQuery.Contains("IsActive") && groupQuery.Contains("ParentTaskId"));
Check("Report SQL uses workspace reporting capability",WorkWorkspaceAccess.Reportable(db,3).ToQueryString().Contains("MembersCanViewReports"));
await WorkTaskEditingChecks.Run(db,Check);
await WorkTaskWorkflowChecks.Run(db,Check);
WorkTaskMetadataChecks.Run(db,Check);
await WorkTaskRepeatingChecks.Run(db,Check);
await WorkCollaborationChecks.Run(db,Check);
await WorkspaceReportChecks.Run(db,Check);
await ManagementReportPrivacyChecks.Run(Check);
WorkReportAnalyticsChecks.Run(db,Check);
await WorkReportFieldPolicyChecks.Run(db,Check);
await ArchitectureChecks.Run(db,Check);
SystemWorkChecks.Run(db,Check);
PersonalGroupingChecks.Run(db,Check);
Check("No SQL connection opened",guard.Attempts==0);
Console.WriteLine($"PASS: {checks} workspace checks; SQL/HTTP/UI write scenarios NOT RUN.");


    }
}

sealed class MemoryStore:IAuthorizationStoreV2 {
    public AuthorizationStateV2? State {get;set;}
    public Task<AuthorizationStateV2?> LoadAsync(string userId,CancellationToken ct=default)=>Task.FromResult(State);
}
sealed class NoConnection:DbConnectionInterceptor {
    public int Attempts {get;private set;}
    public override InterceptionResult ConnectionOpening(System.Data.Common.DbConnection connection,ConnectionEventData eventData,InterceptionResult result) {Attempts++;throw new Exception("SQL access forbidden in workspace unit suite");}
    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(System.Data.Common.DbConnection connection,ConnectionEventData eventData,InterceptionResult result,CancellationToken ct=default) {Attempts++;throw new Exception("SQL access forbidden in workspace unit suite");}
}
