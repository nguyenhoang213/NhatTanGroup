using NhatTanHRM.Tests.Shared;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class WorkRecurringRemainingChecks
{
    public static async Task Run(BusinessFixture f,BusinessHost host,Dictionary<string,HttpClient> clients,
        Func<string,bool,int,Guid?,(string,object?)[]> fields,
        Func<string,(string,object?)[]?,string,bool,Task<(int Status,string Body)>> send,
        Action<string,bool> check,RecurringSqlProbe probe,string prefix,string output)
    {
        var form=fields(prefix+" files reports",true,2,null).Concat(new(string,object?)[]{("ConfirmBulk",true),("ConfirmedPeriods",3),("ConfirmedTasks",6),("EditReportForm",true),("ApplyReportFormToChildren",true),("Fields[0].Key","quantity"),("Fields[0].Name","Quantity"),("Fields[0].Type","Number"),("Fields[0].Required",true),("Fields[0].Aggregate","Sum")}).ToArray();
        using(var payload=new MultipartFormDataContent()){
            foreach(var field in form)if(field.Item2!=null)payload.Add(new StringContent(Convert.ToString(field.Item2,System.Globalization.CultureInfo.InvariantCulture)!),field.Item1);
            payload.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("recurring fixture document")),"TemplateFiles","guide.txt");
            using var request=new HttpRequestMessage(HttpMethod.Post,"/MyWork/SaveRecurring"){Content=payload};request.Headers.Add("X-Requested-With","XMLHttpRequest");
            request.Headers.Add("RequestVerificationToken",JsonSerializer.Deserialize<string>(await clients["owner"].GetStringAsync("/__fixture/token"))!);
            using var response=await clients["owner"].SendAsync(request);if(!response.IsSuccessStatusCode)await File.WriteAllTextAsync(Path.Combine(output,"recurring-upload-error.txt"),response.StatusCode+"\n"+await response.Content.ReadAsStringAsync()+"\n"+string.Join("\n",host.Logs));check("Valid file and report definition save atomically",(int)response.StatusCode==200);
        }
        int scheduleId;long attachment;long fileId;string version;
        await using(var db=f.Db()){
            var schedule=await db.WorkRecurringSchedules.SingleAsync(s=>s.Name==prefix+" files reports");scheduleId=schedule.Id;version=Convert.ToBase64String(schedule.RowVersion);
            var tasks=await db.WorkTasks.Where(t=>t.RecurringScheduleId==scheduleId).Include(t=>t.ReportSchema).ToListAsync();
            check("Every generated task inherits an independent report schema",tasks.Count==6 && tasks.All(t=>t.ReportSchema!=null && WorkTaskReportService.Read(t.ReportSchema.SchemaJson).Single().Key=="quantity"));
            var rootIds=tasks.Where(t=>t.ParentTaskId==null).Select(t=>t.Id).ToArray();
            var files=await db.WorkTaskAttachments.Where(a=>rootIds.Contains(a.WorkTaskId)).ToListAsync();attachment=files[0].Id;
            fileId=await db.WorkRecurringTemplateFiles.Where(a=>a.ScheduleId==scheduleId).Select(a=>a.Id).SingleAsync();
            check("Each generated root inherits the valid template file",files.Count==3 && files.All(a=>a.OriginalName=="guide.txt"));
        }
        using(var download=await clients["owner"].GetAsync("/MyWork/DownloadAttachment/"+attachment))check("Owner downloads inherited file through authorized endpoint",download.IsSuccessStatusCode && await download.Content.ReadAsStringAsync()=="recurring fixture document");
        using(var request=new HttpRequestMessage(HttpMethod.Get,"/MyWork/DownloadAttachment/"+attachment)){request.Headers.Add("X-Requested-With","XMLHttpRequest");using var download=await clients["outsider"].SendAsync(request);check("Outsider cannot download inherited private file",(int)download.StatusCode is 403 or 404);}
        var edited=fields(prefix+" files edited",false,2,null).Concat(new(string,object?)[]{("Id",scheduleId),("RowVersion",version),("RemoveFileIds",fileId),("EditReportForm",true)}).ToArray();
        check("Owner can remove file and report from definition",(await send("/MyWork/SaveRecurring",edited,"owner",false)).Status==200);
        await using(var db=f.Db())check("Definition edits preserve prior report snapshots and attachments",await db.WorkTaskReportSchemas.CountAsync(s=>s.Task.RecurringScheduleId==scheduleId)==6 && await db.WorkTaskAttachments.CountAsync(a=>db.WorkTasks.Where(t=>t.RecurringScheduleId==scheduleId).Select(t=>t.Id).Contains(a.WorkTaskId))==3 && await db.WorkRecurringTemplateFiles.AnyAsync(a=>a.Id==fileId && a.IsArchived));
        using(var download=await clients["owner"].GetAsync("/MyWork/DownloadAttachment/"+attachment))check("Archiving template metadata preserves old downloads",download.IsSuccessStatusCode);
        // Removing only the design grant must not remove use/create rights.
        await using(var db=f.Db()){
            var grant=await db.AuthV2UserOverrides.SingleAsync(o=>o.UserId=="owner" && o.PermissionId==NhatTanHRM.Services.AuthorizationV2.PermissionCatalogV2.Find("PersonalWorkTasks.ManageReportForms")!.Id);grant.Effect=NhatTanHRM.Models.AuthorizationV2.OverrideEffectV2.Deny;await db.SaveChangesAsync();
        }
        check("Backend rejects report schema without design permission",(await send("/MyWork/SaveRecurring",form,"owner",false)).Status==403);
        var restricted=await send("/MyWork/Repeating?section=schedules&panel=editor",null,"owner",true);check("Editor hides builder when design permission is denied",restricted.Status==200 && !restricted.Body.Contains("wm-report-builder"));
        await using(var db=f.Db()){var grant=await db.AuthV2UserOverrides.SingleAsync(o=>o.UserId=="owner" && o.PermissionId==NhatTanHRM.Services.AuthorizationV2.PermissionCatalogV2.Find("PersonalWorkTasks.ManageReportForms")!.Id);grant.Effect=NhatTanHRM.Models.AuthorizationV2.OverrideEffectV2.Allow;await db.SaveChangesAsync();}
        // SQL command count includes authorization/tag helpers and must stay bounded as rows increase.
        probe.Reads=0;await send("/MyWork/Repeating?section=schedules",null,"owner",true);var listReads=probe.Reads;
        check("Manager uses a bounded query count including authorization and tag helpers",listReads<65);
        await File.WriteAllTextAsync(Path.Combine(output,"recurring-query-count.json"),JsonSerializer.Serialize(new{managerCommands=listReads}));
        var rollbackForm=fields(prefix+" mid tree rollback",false,5,null);check("Rollback fixture definition saves",(await send("/MyWork/SaveRecurring",rollbackForm,"owner",false)).Status==200);
        int rollbackId;await using(var db=f.Db())rollbackId=await db.WorkRecurringSchedules.Where(s=>s.Name==prefix+" mid tree rollback").Select(s=>s.Id).SingleAsync();
        await using(var scope=host.App.Services.CreateAsyncScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();await using var tx=await db.Database.BeginTransactionAsync();
            var service=new WorkTaskRepeatingService(db,scope.ServiceProvider.GetRequiredService<PermissionService>(),"owner",f.People["owner"]);
            var schedule=await service.LoadSchedule(rollbackId,default);var blueprint=await service.ScheduleBlueprint(schedule,default);probe.FailSchedule=rollbackId;
            try{await service.GeneratePeriod(schedule,blueprint,WorkRecurrencePolicy.Next(schedule,0)!,DateTime.UtcNow,default);throw new Exception("Rollback injection did not run");}
            catch(DbUpdateException e) when(e.InnerException?.Message=="Expected recurring rollback probe"){}
            catch(InvalidOperationException e) when(e.Message=="Expected recurring rollback probe"){}
            await tx.RollbackAsync();
        }
        await using(var db=f.Db())check("Failure after persisted tree rolls back tasks, schemas, occurrences and notices",probe.PersistedBeforeFailure && !await db.WorkTasks.AnyAsync(t=>t.RecurringScheduleId==rollbackId) && !await db.WorkRecurringOccurrences.AnyAsync(o=>o.ScheduleId==rollbackId));
        // Explicit runner ticks on fixture SQL only. No hosted worker or Production application is started.
        var clock=new FixtureClock(DateTimeOffset.UtcNow.AddDays(5));
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"WorkRecurring:Enabled","true"},{"WorkRecurring:MaxSchedulesPerTick","20"}}).Build();
        var environment=new FixtureEnvironment{ContentRootPath=f.Root,EnvironmentName=Environments.Production};
        var runner=new WorkRecurringRunner(host.App.Services.GetRequiredService<IServiceScopeFactory>(),environment,config,clock,NullLogger<WorkRecurringRunner>.Instance);
        var catchIds=new List<int>();
        foreach(var mode in Enum.GetValues<WorkRepeatCatchUp>()){
            var input=fields(prefix+" catch "+mode,false,1,null).Concat(new(string,object?)[]{("CatchUp",mode)}).ToArray();check("Catch-up fixture saves "+mode,(await send("/MyWork/SaveRecurring",input,"owner",false)).Status==200);
            await using var db=f.Db();catchIds.Add(await db.WorkRecurringSchedules.Where(s=>s.Name==prefix+" catch "+mode).Select(s=>s.Id).SingleAsync());
        }
        // Freeze unrelated schedules during this focused runner fixture; restore their state afterwards.
        Dictionary<int,bool> paused;Dictionary<int,DateTime?> deferred;
        await using(var db=f.Db()){
            var schedules=await db.WorkRecurringSchedules.Where(s=>!catchIds.Contains(s.Id)).ToListAsync();paused=schedules.ToDictionary(s=>s.Id,s=>s.IsPaused);foreach(var s in schedules)s.IsPaused=true;
            var unrelated=await db.WorkTasks.Where(t=>!catchIds.Contains(t.RecurringScheduleId??0) && t.AssignmentNoticeDueAtUtc!=null && t.AssignmentNoticeDueAtUtc<=clock.GetUtcNow().UtcDateTime).ToListAsync();deferred=unrelated.ToDictionary(t=>t.Id,t=>t.AssignmentNoticeDueAtUtc);foreach(var t in unrelated)t.AssignmentNoticeDueAtUtc=clock.GetUtcNow().UtcDateTime.AddYears(1);
            await db.SaveChangesAsync();
        }
        try{
            for(var i=0;i<3;i++)await runner.Tick(default);
            await using var db=f.Db();
            var occurrences=await db.WorkRecurringOccurrences.Where(o=>catchIds.Contains(o.ScheduleId)).ToListAsync();
            check("Runner catches up All, Latest and Skip without duplicates",occurrences.Count(o=>o.ScheduleId==catchIds[0])==3 && occurrences.Count(o=>o.ScheduleId==catchIds[1])==1 && occurrences.Count(o=>o.ScheduleId==catchIds[2] && o.Status==WorkOccurrenceStatus.Skipped)==1);
            check("Runner advances every finished schedule to no next run",!await db.WorkRecurringSchedules.AnyAsync(s=>catchIds.Contains(s.Id) && s.NextRunAtUtc!=null));
            var taskIds=await db.WorkTasks.Where(t=>catchIds.Contains(t.RecurringScheduleId??0)).Select(t=>t.Id).ToListAsync();
            check("Runner dispatches due assignment notices once",taskIds.Count==4 && await db.Notifications.CountAsync(n=>taskIds.Contains(n.ReferenceId??0) && n.EventKey.StartsWith("WorkTask.Assigned:"))==4 && !await db.WorkTasks.AnyAsync(t=>taskIds.Contains(t.Id) && t.AssignmentNoticeDueAtUtc!=null));
            await runner.Tick(default);check("Repeated runner tick remains idempotent",await db.WorkRecurringOccurrences.CountAsync(o=>catchIds.Contains(o.ScheduleId))==5 && await db.Notifications.CountAsync(n=>taskIds.Contains(n.ReferenceId??0) && n.EventKey.StartsWith("WorkTask.Assigned:"))==4);
        }finally{await using var db=f.Db();foreach(var s in await db.WorkRecurringSchedules.Where(s=>paused.Keys.Contains(s.Id)).ToListAsync())s.IsPaused=paused[s.Id];foreach(var t in await db.WorkTasks.Where(t=>deferred.Keys.Contains(t.Id)).ToListAsync())t.AssignmentNoticeDueAtUtc=deferred[t.Id];await db.SaveChangesAsync();}
    }
    private sealed class FixtureClock(DateTimeOffset now):TimeProvider{public override DateTimeOffset GetUtcNow()=>now;}
    private sealed class FixtureEnvironment:IHostEnvironment
    {
        public string EnvironmentName {get;set;}="Testing";
        public string ApplicationName {get;set;}="RecurringFixture";
        public string ContentRootPath {get;set;}="";
        public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
    }
}
