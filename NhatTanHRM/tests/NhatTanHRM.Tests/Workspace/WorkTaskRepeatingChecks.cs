using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Workspace;

static class WorkTaskRepeatingChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        void Reject(string name,Action action){var bad=false;try{action();}catch(RequestRuleException){bad=true;}check(name,bad);}
        WorkRecurringSchedule Rule(WorkRepeatFrequency frequency=WorkRepeatFrequency.Daily)=>new(){Frequency=frequency,Interval=1,StartsAtLocal=new(2026,1,31,9,0,0),TimeZoneId="Asia/Ho_Chi_Minh",IsPaused=false};
        WorkBlueprintNode Node(int key=1)=>new(){Key=key,SourceTaskId=100+key,SourceVersion="v1",Title="Việc gốc",AssigneeId=2,ReviewerId=3,Privacy=WorkTaskPrivacy.Private,Weight=1,
            OriginalAudience=[2,3],Collaborators=[4],Followers=[5],Rules=new(Acceptance:true,Review:true),Checklists=["Kiểm tra","Bàn giao"]};
        var daily=Rule();WorkRecurrencePolicy.Validate(daily);
        check("Clock deadline supports same-day 23:00",WorkTaskRepeatingService.ClockDeadline(new(9,0),new(23,0))==840);
        check("Clock deadline moves an earlier clock to the next day",WorkTaskRepeatingService.ClockDeadline(new(22,0),new(1,0))==180);
        check("Midnight deadline is explicit and exact",WorkTaskRepeatingService.ClockDeadline(new(9,0),new(0,0))==900);
        Reject("Clock deadline requires a selected time",()=>WorkTaskRepeatingService.ClockDeadline(new(9,0),null));
        check("Legacy 23-hour duration displays as an integer",WorkTaskRepeatingService.DeadlineDisplay(1380)==(23m,"hours"));
        check("Legacy odd-minute duration displays without repeating decimals",WorkTaskRepeatingService.DeadlineDisplay(1381)==(1381m,"minutes"));
        var instant=new DateTime(2026,12,15,18,0,0,DateTimeKind.Utc);
        var currentOccurrence=new WorkRecurringOccurrence{RootTaskId=1,ScheduledAtUtc=new(2026,12,15,17,0,0,DateTimeKind.Utc)};
        var oldRoot=new WorkTask{Id=1,IsArchived=true,Status=WorkTaskStatus.InProgress};
        WorkTaskRepeatingService.ValidateRegeneration(currentOccurrence,oldRoot,instant);
        check("Deleted work can be regenerated on the same Vietnam day across UTC midnight",true);
        oldRoot.IsArchived=false;oldRoot.Status=WorkTaskStatus.Cancelled;WorkTaskRepeatingService.ValidateRegeneration(currentOccurrence,oldRoot,instant);
        check("Cancelled work can be regenerated today",true);
        oldRoot.Status=WorkTaskStatus.InProgress;Reject("Active old work blocks duplicate regeneration",()=>WorkTaskRepeatingService.ValidateRegeneration(currentOccurrence,oldRoot,instant));
        oldRoot.Status=WorkTaskStatus.Completed;Reject("Existing completed work cannot be regenerated",()=>WorkTaskRepeatingService.ValidateRegeneration(currentOccurrence,oldRoot,instant));
        oldRoot.IsArchived=true;currentOccurrence.ScheduledAtUtc=currentOccurrence.ScheduledAtUtc.AddDays(-1);Reject("Past Vietnam day cannot be regenerated",()=>WorkTaskRepeatingService.ValidateRegeneration(currentOccurrence,oldRoot,instant));
        currentOccurrence.ScheduledAtUtc=currentOccurrence.ScheduledAtUtc.AddDays(2);Reject("Future Vietnam day cannot be regenerated",()=>WorkTaskRepeatingService.ValidateRegeneration(currentOccurrence,oldRoot,instant));
        var titlePeriod=new DateTime(2026,12,14,0,0,0,DateTimeKind.Utc);
        string Title(string unit,int offset,string format,DateTime? scheduled=null)=>WorkRecurringTitlePolicy.Title("Báo cáo",scheduled??titlePeriod,"Asia/Ho_Chi_Minh",WorkRecurringTitlePolicy.Settings(unit,offset,format));
        check("Recurring title uses current Vietnam date",Title("Day",0,"{dd}/{MM}/{yyyy}")=="Báo cáo · 14/12/2026");
        check("Recurring title supports previous reporting day",Title("Day",-1,"{dd}/{MM}")=="Báo cáo · 13/12");
        check("Recurring title supports next reporting day",Title("Day",1,"yyyy-MM-dd")=="Báo cáo · 2026-12-15");
        check("Recurring title supports previous Monday-Sunday week",Title("Week",-1,"{start:dd/MM}–{end:dd/MM/yyyy}")=="Báo cáo · 07/12–13/12/2026");
        check("Recurring title supports next ISO week",Title("Week",1,"Tuần {ww}/{weekYear}")=="Báo cáo · Tuần 52/2026");
        check("Recurring title supports previous calendar month",Title("Month",-1,"Tháng {MM}/{yyyy}")=="Báo cáo · Tháng 11/2026");
        check("Recurring title supports month crossing year",Title("Month",1,"{MM}/{yyyy}")=="Báo cáo · 01/2027");
        check("Recurring title supports quarter and year boundaries",Title("Quarter",1,"Quý {Q}/{yyyy}")=="Báo cáo · Quý 1/2027" && Title("Year",-1,"{yyyy}")=="Báo cáo · 2025");
        check("Recurring title supports custom multi-period offset",Title("Month",-3,"Kỳ {MM}/{yyyy}")=="Báo cáo · Kỳ 09/2026");
        check("Recurring title uses ISO week year rather than calendar year",Title("Week",0,"Tuần {ww}/{weekYear}",new DateTime(2024,12,30,0,0,0,DateTimeKind.Utc))=="Báo cáo · Tuần 01/2025");
        check("Recurring title computes leap-month end",Title("Month",-1,"{start:dd/MM}–{end:dd/MM/yyyy}",new DateTime(2024,3,14,0,0,0,DateTimeKind.Utc))=="Báo cáo · 01/02–29/02/2024");
        check("Recurring title uses Vietnam day across UTC midnight",Title("Day",0,"dd/MM/yyyy",new DateTime(2026,12,13,18,0,0,DateTimeKind.Utc))=="Báo cáo · 14/12/2026");
        check("Legacy recurrence title remains unchanged",Title("None",0,"{dd}")=="Báo cáo");
        Reject("Recurring title rejects unknown token",()=>Title("Day",0,"{unknown}"));
        Reject("Recurring title rejects invalid unit",()=>Title("Unknown",0,"{dd}"));
        Reject("Recurring title rejects excessive shift",()=>Title("Year",121,"{yyyy}"));
        Reject("Recurring title rejects HTML format",()=>Title("Day",0,"<b>{dd}</b>"));
        Reject("Recurring title rejects overlong generated name",()=>WorkRecurringTitlePolicy.Title(new string('a',250),titlePeriod,"Asia/Ho_Chi_Minh",new("Day",0,"{yyyy}")));
        var titleBlueprint=new WorkTaskBlueprint{Standalone=true,Nodes=[Node()],RecurringTitleDate=new("Month",-1,"Tháng {MM}/{yyyy}")};
        var restoredTitle=WorkTaskBlueprintPolicy.Read(WorkTaskBlueprintPolicy.Serialize(titleBlueprint));
        check("Recurring title options round-trip in existing blueprint JSON",restoredTitle.RecurringTitleDate==titleBlueprint.RecurringTitleDate && restoredTitle.Nodes[0].Title==titleBlueprint.Nodes[0].Title);
        titleBlueprint.RecurringTitleDate=null;
        check("Legacy blueprint JSON omits new title options",!WorkTaskBlueprintPolicy.Serialize(titleBlueprint).Contains("RecurringTitleDate"));
        check("Vietnam wall time maps to UTC",WorkRecurrencePolicy.At(daily,0)!.ScheduledAtUtc==new DateTime(2026,1,31,2,0,0,DateTimeKind.Utc));
        check("Daily interval crosses month without drift",WorkRecurrencePolicy.At(daily,1)!.ScheduledAtUtc==new DateTime(2026,2,1,2,0,0,DateTimeKind.Utc));
        daily.Interval=3;check("Custom interval day anchor",WorkRecurrencePolicy.At(daily,2)!.ScheduledAtUtc==new DateTime(2026,2,6,2,0,0,DateTimeKind.Utc));
        daily.Frequency=WorkRepeatFrequency.IntervalDays;check("Custom day frequency shares exact interval semantics",WorkRecurrencePolicy.At(daily,2)!.ScheduledAtUtc==new DateTime(2026,2,6,2,0,0,DateTimeKind.Utc));
        foreach(var day in new[]{29,30,31}){
            var monthly=Rule(WorkRepeatFrequency.Monthly);monthly.StartsAtLocal=new(2026,1,day,9,0,0);
            check("Missing February date skipped "+day,WorkRecurrencePolicy.At(monthly,1)==null && WorkRecurrencePolicy.Next(monthly,1)!.Index==2);
            monthly.MissingDay=WorkRepeatMissingDay.LastDay;
            check("Month day clamps explicitly "+day,WorkRecurrencePolicy.At(monthly,1)!.ScheduledAtUtc.Day==28);
            check("Clamp does not drift original anchor "+day,WorkRecurrencePolicy.At(monthly,2)!.ScheduledAtUtc.Day==day);
        }
        var yearly=Rule(WorkRepeatFrequency.Yearly);yearly.StartsAtLocal=new(2024,2,29,9,0,0);
        var anchoredWeekly=Rule(WorkRepeatFrequency.Weekly);anchoredWeekly.StartsAtLocal=new(2026,12,2,9,0,0);anchoredWeekly.Weekdays=(1<<0)|(1<<4);anchoredWeekly.Interval=2;
        check("Two-week weekday sequence excludes days before anchor and preserves cycle",Enumerable.Range(0,3).Select(i=>WorkRecurrencePolicy.At(anchoredWeekly,i)!.ScheduledAtUtc).SequenceEqual(new[]{new DateTime(2026,12,4,2,0,0,DateTimeKind.Utc),new DateTime(2026,12,14,2,0,0,DateTimeKind.Utc),new DateTime(2026,12,18,2,0,0,DateTimeKind.Utc)}));
        var missingFebruary=Rule(WorkRepeatFrequency.Monthly);check("Monthly latest never fabricates skipped February 31",WorkRecurrencePolicy.Latest(missingFebruary,new DateTime(2026,2,28,10,0,0,DateTimeKind.Utc),0)?.Index==0);
        check("Leap year skip returns next leap anchor",WorkRecurrencePolicy.Next(yearly,1) is {Index:4,ScheduledAtUtc.Year:2028});
        yearly.MissingDay=WorkRepeatMissingDay.LastDay;check("Explicit leap year clamp",WorkRecurrencePolicy.At(yearly,1)!.ScheduledAtUtc.Day==28);
        yearly.StartsAtLocal=new(2096,2,29,9,0,0);yearly.MissingDay=WorkRepeatMissingDay.Skip;
        check("Century non-leap year skipped",WorkRecurrencePolicy.Next(yearly,1) is {Index:8,ScheduledAtUtc.Year:2104});
        foreach(var mask in Enumerable.Range(1,127))foreach(var interval in new[]{1,2,3}){
            var weekly=Rule(WorkRepeatFrequency.Weekly);weekly.StartsAtLocal=new(2026,12,2,9,0,0);weekly.Weekdays=mask;weekly.Interval=interval;
            var points=Enumerable.Range(0,20).Select(index=>WorkRecurrencePolicy.At(weekly,index)!).ToArray();
            var local=points.Select(point=>TimeZoneInfo.ConvertTimeFromUtc(point.ScheduledAtUtc,WorkRecurrencePolicy.Zone(weekly.TimeZoneId))).ToArray();
            check($"Weekly mask/interval preserves days, order and anchor {mask}/{interval}",points.All(p=>p!=null) && local.All(at=>at>=weekly.StartsAtLocal && (mask&(1<<(((int)at.DayOfWeek+6)%7)))!=0 &&
                ((int)((at.Date-new DateTime(2026,11,30)).TotalDays/7))%interval==0) && points.Zip(points.Skip(1)).All(pair=>pair.First.ScheduledAtUtc<pair.Second.ScheduledAtUtc));
            var now=points[10].ScheduledAtUtc.AddMinutes(1);check($"Weekly latest matches enumerated due slot {mask}/{interval}",WorkRecurrencePolicy.Latest(weekly,now,0)?.Index==10);
        }
        var dst=Rule();dst.TimeZoneId="America/New_York";dst.StartsAtLocal=new(2026,3,7,2,30,0);
        check("Spring gap skips only nonexistent occurrence",WorkRecurrencePolicy.At(dst,1)==null && WorkRecurrencePolicy.Next(dst,1)?.Index==2);
        dst.StartsAtLocal=new(2026,11,1,1,30,0);
        check("Fall overlap picks earlier UTC once",WorkRecurrencePolicy.At(dst,0)!.ScheduledAtUtc==new DateTime(2026,11,1,5,30,0,DateTimeKind.Utc) && WorkRecurrencePolicy.Next(dst,1)?.Index==1);
        dst.StartsAtLocal=new(2026,3,8,2,30,0);Reject("Start in DST gap rejected",()=>WorkRecurrencePolicy.Validate(dst));
        dst.StartsAtLocal=new(2026,3,7,2,30,0);dst.EndsAtLocal=new(2026,3,8,2,30,0);Reject("End in DST gap rejected",()=>WorkRecurrencePolicy.Validate(dst));
        Reject("Unknown timezone rejected",()=>WorkRecurrencePolicy.Zone("missing-zone"));
        foreach(var invalid in new Action<WorkRecurringSchedule>[] {s=>s.Interval=0,s=>s.Interval=367,s=>s.Frequency=0,s=>s.CatchUp=0,s=>s.MissingDay=0,s=>s.GraceMinutes=0,s=>s.EndsAtLocal=s.StartsAtLocal.AddMinutes(-1),s=>s.StartsAtLocal=new(1999,1,1),s=>s.DeadlineOffsetMinutes=-1}){
            var schedule=Rule();invalid(schedule);Reject("Invalid recurring configuration rejected",()=>WorkRecurrencePolicy.Validate(schedule));
        }
        var weeklyMissing=Rule(WorkRepeatFrequency.Weekly);Reject("Weekly schedule requires explicit weekdays",()=>WorkRecurrencePolicy.Validate(weeklyMissing));
        var scheduleRule=Rule();scheduleRule.StartsAtLocal=new(2026,12,1,9,0,0);var first=WorkRecurrencePolicy.Next(scheduleRule,0)!;scheduleRule.NextIndex=first.Index;scheduleRule.NextRunAtUtc=first.ScheduledAtUtc;
        var later=first.ScheduledAtUtc.AddDays(4).AddMinutes(1);
        scheduleRule.CatchUp=WorkRepeatCatchUp.All;var all=WorkRecurrencePolicy.Due(scheduleRule,later)!;
        check("All catchup consumes exactly oldest due and retains backlog",all.Selected.Index==0 && all.Next?.Index==1 && all.Create);
        scheduleRule.CatchUp=WorkRepeatCatchUp.Latest;var latest=WorkRecurrencePolicy.Due(scheduleRule,later)!;
        check("Latest catchup records skipped range and selects newest due",latest.FromIndex==0 && latest.Selected.Index==4 && latest.Next?.Index==5 && latest.Create);
        scheduleRule.CatchUp=WorkRepeatCatchUp.Skip;
        check("Skip mode still creates newest occurrence within grace",WorkRecurrencePolicy.Due(scheduleRule,later)!.Create);
        var skip=WorkRecurrencePolicy.Due(scheduleRule,later.AddHours(1))!;
        check("Skip late occurrence advances to first future slot",!skip.Create && skip.Selected.Index==4 && skip.Next?.Index==5);
        scheduleRule.IsPaused=true;check("Paused schedule does not consume cursor",WorkRecurrencePolicy.Due(scheduleRule,later)==null && scheduleRule.NextIndex==0);
        scheduleRule.IsPaused=false;scheduleRule.IsArchived=true;check("Archived schedule never creates",WorkRecurrencePolicy.Due(scheduleRule,later)==null);scheduleRule.IsArchived=false;
        check("Future cursor not processed early",WorkRecurrencePolicy.Due(scheduleRule,first.ScheduledAtUtc.AddTicks(-1))==null);
        scheduleRule.EndsAtLocal=new(2026,12,3,9,0,0);scheduleRule.CatchUp=WorkRepeatCatchUp.Latest;
        check("Inclusive end caps latest backlog",WorkRecurrencePolicy.Due(scheduleRule,later) is {Selected.Index:2,Next:null});
        scheduleRule.NextRunAtUtc=first.ScheduledAtUtc.AddMinutes(1);Reject("Corrupt UTC cursor rejected without consumption",()=>WorkRecurrencePolicy.Due(scheduleRule,later));
        var farBacklog=Rule();farBacklog.StartsAtLocal=new(2000,1,1,9,0,0);
        check("Latest catches decades without per-day backlog scan",WorkRecurrencePolicy.Latest(farBacklog,new DateTime(2099,12,30,3,0,0,DateTimeKind.Utc),0)!.ScheduledAtUtc==new DateTime(2099,12,30,2,0,0,DateTimeKind.Utc));

        var node=Node();var blueprint=new WorkTaskBlueprint{SourceWorkspaceId=10,Nodes=[node]};var json=WorkTaskBlueprintPolicy.Serialize(blueprint);
        var captured=WorkTaskBlueprintPolicy.Read(json);node.Title="Changed source";
        check("Serialized template version remains immutable after source mutation",captured.Nodes[0].Title=="Việc gốc" && WorkTaskBlueprintPolicy.Hash(json)!=WorkTaskBlueprintPolicy.Hash(WorkTaskBlueprintPolicy.Serialize(blueprint)));
        var workspace=new WorkWorkspace{Id=10,OwnerEmployeeId=1,Settings=new(){DefaultPrivacy=WorkTaskPrivacy.Public},Members=[new(){EmployeeId=2},new(){EmployeeId=3},new(){EmployeeId=4,Role=WorkWorkspaceRole.Manager},new(){EmployeeId=5}]};
        check("Private blueprint denies owner/manager without original audience",!WorkTaskBlueprintPolicy.CanRead(blueprint,1,workspace) && !WorkTaskBlueprintPolicy.CanRead(blueprint,4,workspace));
        check("Private blueprint retains original designated active member",WorkTaskBlueprintPolicy.CanRead(blueprint,2,workspace));
        workspace.Members.Single(m=>m.EmployeeId==2).IsActive=false;check("Membership removal revokes blueprint despite original audience",!WorkTaskBlueprintPolicy.CanRead(blueprint,2,workspace));workspace.Members.Single(m=>m.EmployeeId==2).IsActive=true;
        node.Privacy=WorkTaskPrivacy.Restricted;check("Restricted snapshot grants only designated and current managers",WorkTaskBlueprintPolicy.CanRead(blueprint,4,workspace) && !WorkTaskBlueprintPolicy.CanRead(blueprint,5,workspace));
        node.Privacy=WorkTaskPrivacy.Public;check("Public template still requires membership",WorkTaskBlueprintPolicy.CanRead(blueprint,5,workspace) && !WorkTaskBlueprintPolicy.CanRead(blueprint,99,workspace));
        check("Template cannot inherit a different workspace audience",!WorkTaskBlueprintPolicy.CanRead(blueprint,5,new(){Id=11,OwnerEmployeeId=5}));
        node.Privacy=WorkTaskPrivacy.Private;var child=Node(2);child.ParentKey=1;child.OriginalAudience=[3];blueprint.Nodes.Add(child);
        check("Private child ceiling hides whole template",!WorkTaskBlueprintPolicy.CanRead(blueprint,2,workspace));
        var reset=WorkTaskBlueprintPolicy.Reset(node,1,new(2026,12,5,10,0,0),workspace,WorkTaskPrivacy.Public,null,null,120);
        check("Copy resets workflow/progress/result/review/history/attachments",reset.Id==0 && reset.Status==WorkTaskStatus.Todo && reset.Progress==0 && reset.Result==null && reset.CompletedAt==null && reset.Reviews.Count==0 && reset.History.Count==0 && reset.Attachments.Count==0 && reset.AcceptanceState==WorkAcceptanceState.Pending);
        check("Copy resets checklist completion but preserves content/order",reset.Checklists.Count==2 && reset.Checklists.All(c=>!c.IsCompleted && c.CompletedByEmployeeId==null) && reset.Checklists.Last().SortOrder==1);
        check("Copy preserves assignee/reviewer/participants and private ceiling",reset.AssignedToEmployeeId==2 && reset.ReviewerEmployeeId==3 && reset.Participants.Count==2 && reset.Privacy==WorkTaskPrivacy.Private);
        check("Deadline offset is relative to new occurrence",reset.DueAt==new DateTime(2026,12,5,12,0,0));
        Reject("Copy cannot assign assignee as own reviewer",()=>WorkTaskBlueprintPolicy.Reset(node,1,DateTime.Today,workspace,WorkTaskPrivacy.Private,3,3,60));
        var merged=WorkTaskBlueprintPolicy.Rules(new(Checklist:false,Result:false,Reopen:false),null);
        check("Personal copy preserves required checklist and optional result", merged.RequireCompletedChecklist && !merged.RequireResult && !merged.AllowReopen);
        var mergedWorkspace = WorkTaskBlueprintPolicy.Rules(new(Checklist:false,Result:false,Reopen:false), new WorkWorkspaceSettings());
        check("New workspace copy defaults to optional result", mergedWorkspace.RequireCompletedChecklist && !mergedWorkspace.RequireResult && !mergedWorkspace.AllowReopen);
        foreach(var original in Enum.GetValues<WorkTaskPrivacy>())foreach(var selected in Enum.GetValues<WorkTaskPrivacy>())foreach(var target in Enum.GetValues<WorkTaskPrivacy>())
            check($"Privacy never broadens {original}/{selected}/{target}",(int)WorkTaskBlueprintPolicy.Privacy(original,selected,target)>=Math.Max((int)original,Math.Max((int)selected,(int)target)));
        node.Fields=[new(7,WorkCustomFieldType.Boolean,"false")];node.LabelIds=[8];node.RequiredFieldIds=[7];
        Reject("Cross-space copy cannot discard field/label/snapshot",()=>WorkTaskBlueprintPolicy.Destination(blueprint,11));
        WorkTaskBlueprintPolicy.Destination(blueprint,10);var fieldRoundtrip=WorkTaskBlueprintPolicy.Read(WorkTaskBlueprintPolicy.Serialize(blueprint));
        check("Typed fields/required/labels survive template serialization",fieldRoundtrip.Nodes[0].Fields.Single().Value=="false" && fieldRoundtrip.Nodes[0].RequiredFieldIds.SequenceEqual(new[]{7}) && fieldRoundtrip.Nodes[0].LabelIds.SequenceEqual(new[]{8}));
        blueprint.Dependencies=[new(1,2)];Reject("Template dependency cannot deadlock child against parent",()=>WorkTaskBlueprintPolicy.Validate(blueprint));blueprint.Dependencies=[];
        child.ParentKey=2;Reject("Template parent cycle rejected",()=>WorkTaskBlueprintPolicy.Validate(blueprint));child.ParentKey=1;
        Reject("Malformed template JSON rejected",()=>WorkTaskBlueprintPolicy.Read("null"));
        Reject("Corrupt stored template members fail closed",()=>WorkTaskBlueprintPolicy.Read("{\"Nodes\":[null],\"Dependencies\":[]}"));
        Reject("Copy relative date overflow is a business validation error",()=>WorkTaskBlueprintPolicy.Reset(node,1,DateTime.MaxValue,workspace,WorkTaskPrivacy.Private,null,null,60));
        var form=new WorkTaskSpawnModel{SourceTaskId=1,RequestId=Guid.NewGuid(),StartsAtLocal=new(2026,12,5,9,0,0),SourceHash="A"};var requestHash=WorkTaskBlueprintService.RequestHash(form);form.DestinationWorkspaceId=99;
        check("Idempotency fingerprint binds destination",requestHash!=WorkTaskBlueprintService.RequestHash(form));
        var transactionRequired=false;try{await new WorkTaskBlueprintService(db,null!,"unit",1).Persist(new(reset,[reset],[],[],[]),"unit",null,default);}catch(InvalidOperationException){transactionRequired=true;}
        check("Tree persist refuses nontransactional calls before SQL",transactionRequired);
        foreach(var (name,enabled) in new[]{("Development",true),("Staging",true),("Production",false)}){
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["WorkRecurring:Enabled"]=enabled.ToString()}).Build();var scopes=new RepeatNoScopeFactory();
            var runner=new WorkRecurringRunner(scopes,new RepeatEnvironment{name=name},config,TimeProvider.System,NullLogger<WorkRecurringRunner>.Instance);
            check($"Disabled/nonproduction recurring runner never resolves DB scope {name}/{enabled}",await runner.Tick(default)==0 && scopes.Attempts==0);
        }
        var enabledConfig=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["WorkRecurring:Enabled"]="true"}).Build();
        check("Production recurrence needs only real worker opt-in after EF startup check",WorkRecurrencePolicy.WorkerEnabled(new RepeatEnvironment{name="Production"},enabledConfig));
        var assembly=db.GetService<IMigrationsAssembly>();var migrationId=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkTemplatesAndRecurrence"));var migration=assembly.CreateMigration(assembly.Migrations[migrationId],db.Database.ProviderName!);
        check("Exactly five additive template/recurring tables",migration.UpOperations.OfType<CreateTableOperation>().Select(t=>t.Name).Order().SequenceEqual(new[]{"WorkTaskTemplates","WorkTaskTemplateVersions","WorkRecurringSchedules","WorkRecurringOccurrences","WorkTaskSpawns"}.Order()));
        check("Phase6 has no grants, backfill or business-column rewrites",migration.UpOperations.All(o=>o is CreateTableOperation or CreateIndexOperation or AddForeignKeyOperation));
        check("Phase6 foreign keys preserve all business records",migration.UpOperations.OfType<CreateTableOperation>().SelectMany(t=>t.ForeignKeys).All(f=>f.OnDelete is ReferentialAction.Restrict or ReferentialAction.NoAction));
        var auditMigrationId=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkRepeatingAudit"));var auditMigration=assembly.CreateMigration(assembly.Migrations[auditMigrationId],db.Database.ProviderName!);
        check("Repeat audit migration only adds audit and nullable occurrence snapshots",auditMigration.UpOperations.All(o=>o is CreateTableOperation or AddColumnOperation or CreateIndexOperation or AddForeignKeyOperation) && auditMigration.UpOperations.OfType<CreateTableOperation>().Single().Name=="WorkTaskRepeatAudits" && auditMigration.UpOperations.OfType<AddColumnOperation>().All(c=>c.IsNullable && c.Table=="WorkRecurringOccurrences"));
        check("Repeat audit never cascades private historical data",auditMigration.UpOperations.OfType<CreateTableOperation>().SelectMany(t=>t.ForeignKeys).All(f=>f.OnDelete is ReferentialAction.Restrict or ReferentialAction.NoAction));
        var snapshotSchedule=Rule();snapshotSchedule.TemplateVersionId=44;snapshotSchedule.CatchUp=WorkRepeatCatchUp.All;var snapshot=WorkTaskRepeatAuditPolicy.Schedule(snapshotSchedule);snapshotSchedule.TemplateVersionId=45;snapshotSchedule.CatchUp=WorkRepeatCatchUp.Skip;
        var occurrence=new WorkRecurringOccurrence{TemplateVersionId=44,PolicyJson=snapshot};
        check("Occurrence pins actual version and catchup policy independently of later edits",occurrence.TemplateVersionId==44 && occurrence.PolicyJson.Contains("\"CatchUp\":1") && !occurrence.PolicyJson.Contains("\"TemplateVersionId\":45"));
        check("Policy audit excludes source blueprint and credentials",!snapshot.Contains("BlueprintJson") && !snapshot.Contains("OwnerUserId") && !snapshot.Contains("SourceTaskId") && !snapshot.Contains("Password"));
        check("Audit records actor, origin and immutable version references",db.Model.FindEntityType(typeof(WorkTaskRepeatAudit))!.FindProperty("ActorUserId")!=null && db.Model.FindEntityType(typeof(WorkTaskRepeatAudit))!.FindProperty("BeforeTemplateVersionId")!=null && db.Model.FindEntityType(typeof(WorkTaskRepeatAudit))!.FindProperty("IsBackground")!=null);
        check("Unique schedule plus UTC occurrence key",db.Model.FindEntityType(typeof(WorkRecurringOccurrence))!.FindPrimaryKey()!.Properties.Select(p=>p.Name).SequenceEqual(new[]{"ScheduleId","ScheduledAtUtc"}));
        check("Template immutable version sequence unique",db.Model.FindEntityType(typeof(WorkTaskTemplateVersion))!.GetIndexes().Any(i=>i.IsUnique && i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"TemplateId","Version"})));
        check("Schedule uses rowversion",db.Model.FindEntityType(typeof(WorkRecurringSchedule))!.FindProperty("RowVersion")!.IsConcurrencyToken);
        check("Copy request stable ID primary key",db.Model.FindEntityType(typeof(WorkTaskSpawn))!.FindPrimaryKey()!.Properties.Single().Name=="RequestId");
        var sql=db.GetService<IMigrator>().GenerateScript(assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkspaceTaskMetadata")),migrationId);
        check("Offline recurrence SQL never rewrites legacy tasks or grants",!sql.Contains("UPDATE [WorkTasks]") && !sql.Contains("DROP TABLE") && !sql.Contains("DELETE FROM") && !sql.Contains("INSERT INTO [AuthV2"));
        check("Template catalog SQL keeps root ACL before projection",db.WorkTaskTemplates.Where(t=>WorkWorkspaceAccess.Readable(db,2).Select(r=>r.Id).Contains(t.SourceTaskId)).Take(100).ToQueryString().Contains("Privacy"));
        check("Recurring due query translates without SQL connection",db.WorkRecurringSchedules.Where(s=>!s.IsPaused && !s.IsArchived && s.NextRunAtUtc<=DateTime.UtcNow).ToQueryString().Contains("NextRunAtUtc"));
        check("No Phase6 auto-grants or permission renumbering",PermissionCatalogV2.Find("PersonalWorkTasks.DecideReopen")!.Id==169);
        check("Phase6 declarations retained in current MVC registry",EndpointRegistryV2.All.Count>=255 && EndpointRegistryV2.All.Select(e=>e.Key).Order().SequenceEqual(EndpointRegistryV2.DiscoverMvcDeclarations().Order()));
        foreach(var name in new[]{"CopyTask","SaveTemplate","ArchiveTemplate","Schedule","PreviewSchedule","ChangeSchedule"}){
            var method=typeof(MyWorkController).GetMethods().Single(m=>m.Name==name && m.GetCustomAttribute<HttpPostAttribute>()!=null);
            check("Repeat POST has antiforgery "+name,method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>()!=null);
        }
    }
    private sealed class RepeatNoScopeFactory:IServiceScopeFactory{public int Attempts;public IServiceScope CreateScope(){Attempts++;throw new Exception("A disabled worker must not create SQL scopes.");}}
    private sealed class RepeatEnvironment:IHostEnvironment
    {
        public string name="Development";public string EnvironmentName{get=>name;set=>name=value;}public string ApplicationName{get;set;}="Offline";public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
    }
}
