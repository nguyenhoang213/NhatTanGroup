using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using System.Reflection;

namespace NhatTanHRM.Tests.Workspace;

static class WorkCollaborationChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        void Reject(string name,Action action){var rejected=false;try{action();}catch(RequestRuleException){rejected=true;}catch(UnauthorizedAccessException){rejected=true;}check(name,rejected);}
        var source=new WorkWorkspace{Id=10,OwnerEmployeeId=1,Members=[new(){EmployeeId=2},new(){EmployeeId=3,Role=WorkWorkspaceRole.Manager}]};
        var task=new WorkTask{Id=20,WorkspaceId=10,Workspace=source,CreatedByEmployeeId=2,AssignedToEmployeeId=2,IsArchived=true,Status=WorkTaskStatus.Blocked,Progress=37,Result="Giữ lại",Privacy=WorkTaskPrivacy.Private};
        check("Archived private task stays invisible to unrelated owner and manager",!WorkWorkspaceAccess.ReadPredicate(1,true).Compile()(task) && !WorkWorkspaceAccess.ReadPredicate(3,true).Compile()(task));
        check("Archive visibility requires explicit opt-in; regular views remain closed",WorkWorkspaceAccess.ReadPredicate(2,true).Compile()(task) && !WorkWorkspaceAccess.ReadPredicate(2).Compile()(task));
        source.Members.Single(m=>m.EmployeeId==2).IsActive=false;check("Former membership never restored by trash view",!WorkWorkspaceAccess.ReadPredicate(2,true).Compile()(task));source.Members.Single(m=>m.EmployeeId==2).IsActive=true;
        WorkCollaborationPolicy.Restore(task,source,2,false,false);
        check("Restore validation preserves ID/status/progress/result and archive until commit",task.Id==20 && task.Status==WorkTaskStatus.Blocked && task.Progress==37 && task.Result=="Giữ lại" && task.IsArchived);
        Reject("Parent must be restored explicitly",()=>WorkCollaborationPolicy.Restore(task,source,2,true,false));Reject("Group must be restored explicitly",()=>WorkCollaborationPolicy.Restore(task,source,2,false,true));
        source.IsArchived=true;Reject("Workspace must be restored explicitly",()=>WorkCollaborationPolicy.Restore(task,source,2,false,false));source.IsArchived=false;
        task.IsArchived=false;Reject("Active task cannot be restored twice",()=>WorkCollaborationPolicy.Restore(task,source,2,false,false));task.IsArchived=true;
        task.WorkspaceId=null;task.Workspace=null;Reject("Personal task assignee cannot override creator restore authority",()=>WorkCollaborationPolicy.Restore(task,null,1,false,false));
        foreach(var status in Enum.GetValues<WorkTaskStatus>()){
            task.Status=status;WorkCollaborationPolicy.Restore(task,null,2,false,false);check("Restore never directly reopens or completes "+status,task.Status==status);
        }
        var root=Path.Combine(Path.GetTempPath(),"workspace-phase7-policy-only");var stored=new string('a',32)+".pdf";
        check("Storage path stays beneath fixed private root",WorkCollaborationPolicy.FilePath(root,stored)==Path.GetFullPath(Path.Combine(root,stored)));
        foreach(var bad in new[]{"../"+stored,"..\\"+stored,"C:\\secret.pdf",stored+".html",new string('a',32)+".svg","%2e%2e.pdf","file.pdf"})Reject("Stored path traversal/extension blocked "+bad,()=>WorkCollaborationPolicy.FilePath(root,bad));
        foreach(var extension in new[]{"pdf","doc","docx","xls","xlsx","ppt","pptx","jpg","jpeg","png","txt"}){WorkCollaborationPolicy.File("Tài liệu."+extension,10485760);check("Server MIME allowlist "+extension,WorkCollaborationPolicy.Mime("x."+extension).Length>0);}
        foreach(var size in new long[]{-1,0,10485761})Reject("Invalid file size rejected "+size,()=>WorkCollaborationPolicy.File("x.pdf",size));
        foreach(var filename in new[]{"a.html","a.svg","a.exe","a.pdf.exe",new string('x',256)+".pdf"})Reject("Upload file denied "+filename,()=>WorkCollaborationPolicy.File(filename,10));
        var due=new DateTime(2026,12,5,10,0,0);task=new(){Id=20,DueAt=due,Status=WorkTaskStatus.InProgress};
        string Key(WorkNoticeKind kind)=>"WorkTask."+kind+":20:"+due.Ticks+":2";
        check("Soon reminder eligible within configured lead",WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.DueSoon),due.AddMinutes(-30),60));
        check("Soon reminder not eligible before lead window",!WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.DueSoon),due.AddMinutes(-61),60));
        check("Soon reminder expires when overdue",!WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.DueSoon),due,60));
        check("Overdue reminder not eligible early",!WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.Overdue),due.AddTicks(-1),60));
        check("Overdue reminder eligible at deadline",WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.Overdue),due,60));
        task.DueAt=due.AddMinutes(1);check("Changed deadline invalidates old reminder",!WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.Overdue),due.AddHours(1),60));task.DueAt=due;
        foreach(var closed in new[]{WorkTaskStatus.Completed,WorkTaskStatus.Cancelled}){task.Status=closed;check("Closed task suppresses stale reminders "+closed,!WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.Overdue),due.AddHours(1),60));}
        task.Status=WorkTaskStatus.InProgress;task.IsArchived=true;check("Archived task suppresses reminder",!WorkTaskNotices.ReminderCurrent(task,Key(WorkNoticeKind.Overdue),due.AddHours(1),60));task.IsArchived=false;
        check("Malformed and cross-task reminder keys rejected",!WorkTaskNotices.ReminderCurrent(task,"WorkTask.Overdue:bad",due,60) && !WorkTaskNotices.ReminderCurrent(task,"WorkTask.Overdue:99:"+due.Ticks+":2",due,60));
        foreach(var kind in Enum.GetValues<WorkNoticeKind>())check("Stable event classification "+kind,WorkTaskNotices.Kind("WorkTask."+kind+":1:2")==kind);
        check("Legacy blueprint notices retain assignment preference",WorkTaskNotices.Kind("WorkTask.Blueprint:20:2")==WorkNoticeKind.Assigned);
        foreach(var push in new[]{false,true}){var sql=WorkTaskNotices.Filter(db,db.Notifications,push).ToQueryString();check("Channel preference SQL translated without affecting other targets "+push,sql.Contains("WorkNotificationPreferences") && sql.Contains("Target") && sql.Contains("EventKey") && sql.Contains("Mode"));}
        var requiresTx=false;try{await WorkTaskNotices.Emit(db,null!,task,[],WorkNoticeKind.Workflow,"x","x",default);}catch(InvalidOperationException){requiresTx=true;}check("Enqueue refuses missing business transaction before SQL",requiresTx);
        foreach(var name in new[]{"Development","Staging","Production"}){
            var values=new Dictionary<string,string?>{["WorkReminders:Enabled"]=name=="Production"?"false":"true"};
            var config=new ConfigurationBuilder().AddInMemoryCollection(values).Build();var factory=new NoReminderScope();check("Disabled/nonproduction reminder never resolves SQL scope "+name,await new WorkReminderRunner(factory,new ReminderEnvironment{EnvironmentName=name},config,TimeProvider.System).Tick(default)==0 && factory.Attempts==0);
        }
        check("Append-only explicit restore and docs permissions",PermissionCatalogV2.Find("PersonalWorkTasks.Restore")!.Id==170 && PermissionCatalogV2.Find("PersonalWorkspaces.ManageDocuments")!.Id==171 && PermissionCatalogV2.All.Take(169).Select(p=>p.Id).SequenceEqual(Enumerable.Range(1,169)));
        var seeds=db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model.FindEntityType(typeof(PermissionV2))!.GetSeedData().Where(row=>new[]{170,171}.Contains((int)row["Id"]!)).ToList();
        check("New permissions never default-granted",seeds.Count==2 && seeds.All(row=>Equals(row["DefaultEligible"],false)));
        check("Preference concurrency and SQL key width protected",db.Model.FindEntityType(typeof(WorkNotificationPreference))!.FindProperty("RowVersion")!.IsConcurrencyToken && db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model.FindEntityType(typeof(WorkNotificationPreference))!.FindPrimaryKey()!.IsClustered()==false);
        var assembly=db.GetService<IMigrationsAssembly>();var id=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkCollaboration"));var migration=assembly.CreateMigration(assembly.Migrations[id],db.Database.ProviderName!);
        check("Collaboration adds four tables without business rewrites",migration.UpOperations.OfType<CreateTableOperation>().Count()==4 && migration.UpOperations.All(o=>o is CreateTableOperation or CreateIndexOperation or AddForeignKeyOperation || o is InsertDataOperation insert && insert.Table=="AuthV2Permissions"));
        check("Collaboration foreign keys never cascade history/files/preferences",migration.UpOperations.OfType<CreateTableOperation>().SelectMany(t=>t.ForeignKeys).All(f=>f.OnDelete is ReferentialAction.Restrict or ReferentialAction.NoAction));
        var sqlMigration=db.GetService<IMigrator>().GenerateScript(assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkRepeatingAudit")),id);
        check("Offline SQL has no cleanup, backfill or account grants",!sqlMigration.Contains("UPDATE [WorkTasks]") && !sqlMigration.Contains("DROP TABLE") && !sqlMigration.Contains("DELETE FROM") && !sqlMigration.Contains("INSERT INTO [AuthV2RoleGrants]") && !sqlMigration.Contains("INSERT INTO [AuthV2UserOverrides]"));
        foreach(var action in new[]{"SaveWorkPreferences","RestoreTask","RestoreTaskDetail","UploadWorkspaceDocument","SetWorkspaceDocumentState"}){var method=typeof(MyWorkController).GetMethod(action)!;check("Collaboration POST+CSRF "+action,method.IsDefined(typeof(HttpPostAttribute),true) && method.IsDefined(typeof(ValidateAntiForgeryTokenAttribute),true));}
        var archivedSql=db.WorkTasks.Where(WorkWorkspaceAccess.ReadPredicate(2,true)).Where(t=>t.IsArchived).ToQueryString();check("Trash query preserves source ACL before paging",archivedSql.Contains("IsActive") && archivedSql.Contains("Privacy") && archivedSql.Contains("IsArchived"));
    }
    private sealed class NoReminderScope:IServiceScopeFactory{public int Attempts;public IServiceScope CreateScope(){Attempts++;throw new Exception("Unexpected SQL scope");}}
    private sealed class ReminderEnvironment:IHostEnvironment{public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="Unit";public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}
}
