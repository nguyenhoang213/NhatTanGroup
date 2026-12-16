using NhatTanHRM.Tests.Shared;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class WorkRecurringAcceptance
{
    public static async Task Run(BusinessFixture fixture,BusinessHost host,Dictionary<string,HttpClient> clients,string output,string password,RecurringSqlProbe probe)
    {
        var checks=new List<string>();void Check(string name,bool pass){if(!pass)throw new Exception("FAIL: "+name);checks.Add(name);Console.WriteLine("PASS: "+name);File.WriteAllText(Path.Combine(output,"recurring-sql.json"),JsonSerializer.Serialize(new{checks,count=checks.Count},new JsonSerializerOptions{WriteIndented=true}));}
        if(Environment.GetEnvironmentVariable("WORK_RECURRING_BROWSER_ONLY")=="1"){
            var browser=new System.Diagnostics.ProcessStartInfo("python","tests/NhatTanHRM.Tests/WorkAcceptance/browser-recurring.py"){UseShellExecute=false};browser.Environment["WORK_ACCEPTANCE_URL"]=host.Client.BaseAddress!.ToString();browser.Environment["WORK_ACCEPTANCE_PASSWORD"]=password;
            using var browserProcess=System.Diagnostics.Process.Start(browser)!;await browserProcess.WaitForExitAsync();if(browserProcess.ExitCode!=0){await File.WriteAllLinesAsync(Path.Combine(output,"recurring-host-errors.txt"),host.Logs);throw new Exception("Recurring browser checks failed");}return;
        }
        async Task<(int Status,string Body)> Send(string path,(string,object?)[]? fields=null,string actor="owner",bool tools=false){
            using var request=new HttpRequestMessage(fields==null?HttpMethod.Get:HttpMethod.Post,path);request.Headers.Add("X-Work-Ajax","1");request.Headers.Add("X-Requested-With","XMLHttpRequest");if(tools)request.Headers.Add("X-Work-Tools","1");
            if(fields!=null){request.Content=BusinessHost.Form(fields);using var token=await clients[actor].GetAsync("/__fixture/token");request.Headers.Add("RequestVerificationToken",JsonSerializer.Deserialize<string>(await token.Content.ReadAsStringAsync())!);}
            using var response=await clients[actor].SendAsync(request);var text=await response.Content.ReadAsStringAsync();if((int)response.StatusCode>=500)File.WriteAllText(Path.Combine(output,"recurring-error.html"),text);return ((int)response.StatusCode,text);
        }
        var prefix="WR-"+Guid.NewGuid().ToString("N")[..8];
        (string,object?)[] Fields(string title,bool pre=false,int nodes=1,Guid? request=null){
            var tree=new List<WorkBlueprintNode>();for(var i=1;i<=nodes;i++)tree.Add(new(){Key=i,ParentKey=i==1?null:i-1,Title="Child "+i,AssigneeId=fixture.People["manager"],Weight=i,ProgressMethod=WorkTaskProgressMethod.Manual,DueOffsetMinutes=1440,StartOffsetMinutes=0});
            return [("RequestId",request??Guid.NewGuid()),("Name",title),("AssigneeEmployeeId",fixture.People["manager"]),("Privacy","Private"),("Priority","Normal"),("ProgressMethod","Checklist"),("DeadlineValue",2),("DeadlineUnit","days"),("ChecklistText","Item A\nItem B"),("NodesJson",JsonSerializer.Serialize(tree)),("CreationMode",pre?"PreGenerate":"Scheduled"),("IncludeChildren",true),("Frequency","Daily"),("Interval",1),("StartDate",DateTime.Today.AddDays(2).ToString("yyyy-MM-dd")),("StartTime","08:30"),("EndMode","count"),("MaxOccurrences",3)];
        }
        var manager=await Send("/MyWork/Repeating?section=schedules",tools:true);Check("Recurring manager renders as partial",manager.Status==200 && manager.Body.Contains("wm-recurring-manager") && !manager.Body.Contains("<html"));
        var editor=await Send("/MyWork/Repeating?section=schedules&panel=editor",tools:true);Check("New editor has all three tabs and actual save form",editor.Status==200 && editor.Body.Contains("wmRecurringForm") && editor.Body.Contains("data-recurring-tab=\"repeat\"") && editor.Body.Contains("action=\"/MyWork/SaveRecurring\""));
        var before=0;await using(var db=fixture.Db())before=await db.WorkTasks.CountAsync();
        var fields=Fields(prefix+" scheduled",nodes:5);var saved=await Send("/MyWork/SaveRecurring",fields);if(saved.Status!=200)throw new Exception("Save scheduled "+saved.Status+": "+saved.Body[..Math.Min(500,saved.Body.Length)]);
        Check("Scheduled definition saves without an existing source task",saved.Status==200);
        int id;string rv;await using(var db=fixture.Db()){var schedule=await db.WorkRecurringSchedules.SingleAsync(s=>s.Name==prefix+" scheduled");id=schedule.Id;rv=Convert.ToBase64String(schedule.RowVersion);Check("Definition is independent and preserves 08:30 UTC+7",schedule.TemplateVersionId==null && schedule.BlueprintJson!=null && schedule.StartsAtLocal.Hour==8 && schedule.NextRunAtUtc!.Value.Hour==1);Check("Saving schedule creates no dummy task",await db.WorkTasks.CountAsync()==before);}
        var retry=await Send("/MyWork/SaveRecurring",fields);Check("Repeated save is idempotent",retry.Status==200);
        var forbidden=await Send("/MyWork/SaveRecurring",Fields(prefix+" forbidden"),"second");Check("Limited employee cannot create schedules",forbidden.Status==403);
        var edit=await Send($"/MyWork/Repeating?section=schedules&panel=editor&scheduleId={id}",tools:true);Check("Existing definition opens in three-tab editor",edit.Status==200 && edit.Body.Contains(prefix+" scheduled"));
        var foreign=await Send($"/MyWork/Repeating?section=schedules&panel=records&scheduleId={id}",actor:"outsider",tools:true);Check("Other users cannot read schedule configuration or history",foreign.Status==403);
        var manual=await Send("/MyWork/ChangeSchedule",[("id",id),("rowVersion",rv),("command","now")]);Check("Manual generation succeeds",manual.Status==200);
        var duplicate=await Send("/MyWork/ChangeSchedule",[("id",id),("rowVersion",rv),("command","now")]);Check("Stale repeated generation cannot create a second period",duplicate.Status is 403 or 409);
        await using(var db=fixture.Db()){
            var tasks=await db.WorkTasks.Where(t=>t.RecurringScheduleId==id).Include(t=>t.Checklists).ToListAsync();Check("A period is an intact five-level tree",tasks.Count==5 && tasks.Count(t=>t.ParentTaskId.HasValue)==4);
            Check("Generated tasks reset progress and checklist",tasks.All(t=>t.Progress==0 && t.Checklists.All(c=>!c.IsCompleted)));
            Check("Generated task dates and visibility are inherited",tasks.All(t=>WorkWorkspaceConfigurationPolicy.EffectivePrivacy(t)==WorkTaskPrivacy.Private && t.StartAt!=null && t.DueAt>=t.StartAt && t.RecurringPeriodUtc!=null));
            Check("Future assignment notices are deferred",tasks.All(t=>t.AssignmentNoticeDueAtUtc!=null) && !await db.Notifications.AnyAsync(n=>tasks.Select(t=>t.Id).Contains(n.ReferenceId??0) && n.EventKey.StartsWith("WorkTask.Assigned:")));
        }
        var all=Fields(prefix+" pregenerate",true,5);var preview=await Send("/MyWork/PreviewRecurring",all);Check("Bulk preview succeeds",preview.Status==200);var counts=JsonDocument.Parse(preview.Body).RootElement;Check("Bulk preview counts periods and all descendants",counts.GetProperty("periods").GetInt32()==3 && counts.GetProperty("tasks").GetInt32()==15);
        var unconfirmed=await Send("/MyWork/SaveRecurring",all);Check("Bulk generation requires explicit preview confirmation",unconfirmed.Status==400);
        var confirmed=all.Concat(new(string,object?)[]{("ConfirmBulk",true),("ConfirmedPeriods",3),("ConfirmedTasks",15)}).ToArray();
        var responses=await Task.WhenAll(Send("/MyWork/SaveRecurring",confirmed),Send("/MyWork/SaveRecurring",confirmed));Check("Concurrent retries return one configuration",responses.All(r=>r.Status==200));
        await using(var db=fixture.Db()){var schedule=await db.WorkRecurringSchedules.SingleAsync(s=>s.Name==prefix+" pregenerate");Check("Bulk generation creates exactly three independent trees",await db.WorkTasks.CountAsync(t=>t.RecurringScheduleId==schedule.Id)==15 && await db.WorkRecurringOccurrences.CountAsync(o=>o.ScheduleId==schedule.Id)==3);Check("Pre-generated schedule has no remaining next period",schedule.NextRunAtUtc==null);}
        var rootOnly=Fields(prefix+" root only",true,5).Select(p=>p.Item1=="IncludeChildren"?(p.Item1,(object?)false):p).ToArray();
        var rootPreview=await Send("/MyWork/PreviewRecurring",rootOnly);var rootCounts=JsonDocument.Parse(rootPreview.Body).RootElement;Check("Root-only preview excludes all descendants",rootPreview.Status==200 && rootCounts.GetProperty("tasks").GetInt32()==3);
        var rootSave=await Send("/MyWork/SaveRecurring",rootOnly.Concat(new(string,object?)[]{("ConfirmBulk",true),("ConfirmedPeriods",3),("ConfirmedTasks",3)}).ToArray());Check("Root-only bulk creation succeeds",rootSave.Status==200);
        await using(var db=fixture.Db()){var schedule=await db.WorkRecurringSchedules.SingleAsync(s=>s.Name==prefix+" root only");Check("False repeat scope is persisted and creates only root tasks",!schedule.IncludeChildren && await db.WorkTasks.CountAsync(t=>t.RecurringScheduleId==schedule.Id)==3);}
        var invalid=Fields(prefix+" rollback",true).Concat(new(string,object?)[]{("ConfirmBulk",true),("ConfirmedPeriods",3),("ConfirmedTasks",3)}).ToArray();
        using(var payload=new MultipartFormDataContent()){
            foreach(var field in invalid)if(field.Item2!=null)payload.Add(new StringContent(Convert.ToString(field.Item2,System.Globalization.CultureInfo.InvariantCulture)!),field.Item1);
            payload.Add(new ByteArrayContent([1,2,3]),"TemplateFiles","invalid.exe");using var request=new HttpRequestMessage(HttpMethod.Post,"/MyWork/SaveRecurring"){Content=payload};request.Headers.Add("X-Requested-With","XMLHttpRequest");using var token=await clients["owner"].GetAsync("/__fixture/token");request.Headers.Add("RequestVerificationToken",JsonSerializer.Deserialize<string>(await token.Content.ReadAsStringAsync())!);
            using var result=await clients["owner"].SendAsync(request);Check("Invalid template upload fails after saving draft inside transaction",(int)result.StatusCode==400);
        }
        await using(var db=fixture.Db())Check("Failed template upload rolls back the definition and generated trees",!await db.WorkRecurringSchedules.AnyAsync(s=>s.Name==prefix+" rollback"));
        string originalTitle;await using(var db=fixture.Db()){rv=Convert.ToBase64String((await db.WorkRecurringSchedules.SingleAsync(s=>s.Id==id)).RowVersion);originalTitle=await db.WorkTasks.Where(t=>t.RecurringScheduleId==id && t.ParentTaskId==null).Select(t=>t.Title).SingleAsync();}
        var editFields=Fields(prefix+" edited",nodes:5).Concat(new(string,object?)[]{("Id",id),("RowVersion",rv)}).ToArray();var changed=await Send("/MyWork/SaveRecurring",editFields);Check("Editing a definition succeeds without changing its key",changed.Status==200);
        await using(var db=fixture.Db())Check("Editing does not alter an already generated tree",await db.WorkTasks.Where(t=>t.RecurringScheduleId==id && t.ParentTaskId==null).Select(t=>t.Title).SingleAsync()==originalTitle);
        foreach(var command in new[]{"pause","resume","stop","delete"}){await using(var db=fixture.Db())rv=Convert.ToBase64String((await db.WorkRecurringSchedules.SingleAsync(s=>s.Id==id)).RowVersion);var stateResult=await Send("/MyWork/ChangeSchedule",[("id",id),("rowVersion",rv),("command",command)]);Check("Schedule command "+command+" uses AJAX successfully",stateResult.Status==200);}
        await using(var db=fixture.Db())Check("Stopping and deleting a schedule preserves generated tasks",await db.WorkTasks.CountAsync(t=>t.RecurringScheduleId==id)==5 && await db.WorkRecurringSchedules.AnyAsync(s=>s.Id==id && s.IsArchived));
        await WorkRecurringRemainingChecks.Run(fixture,host,clients,Fields,Send,Check,probe,prefix,output);
        // Calendar policies are tested without SQL writes or a Production worker.
        var monthly=new WorkRecurringSchedule{StartsAtLocal=new DateTime(2028,1,31,8,30,0),Frequency=WorkRepeatFrequency.Monthly,MonthDay=31,MissingDay=WorkRepeatMissingDay.LastDay,MaxOccurrences=3};
        var feb=WorkRecurrencePolicy.Next(monthly,1)!;Check("Leap-year missing day clamps correctly in Vietnam time",TimeZoneInfo.ConvertTimeFromUtc(feb.ScheduledAtUtc,WorkRecurrencePolicy.Zone(monthly.TimeZoneId)).Day==29 && WorkRecurrencePolicy.Next(monthly,3)==null);
        var launch=new System.Diagnostics.ProcessStartInfo("python","tests/NhatTanHRM.Tests/WorkAcceptance/browser-recurring.py"){UseShellExecute=false};launch.Environment["WORK_ACCEPTANCE_URL"]=host.Client.BaseAddress!.ToString();launch.Environment["WORK_ACCEPTANCE_PASSWORD"]=password;
        await File.WriteAllTextAsync(Path.Combine(output,"recurring-context.json"),JsonSerializer.Serialize(new{id,prefix,assignee=fixture.People["manager"]}));
        using var process=System.Diagnostics.Process.Start(launch)!;await process.WaitForExitAsync();if(process.ExitCode!=0)throw new Exception("Recurring browser checks failed");
        if(host.Logs.Any(l=>l.Contains("fail:",StringComparison.OrdinalIgnoreCase)||l.Contains("InvalidOperationException")))throw new Exception("Unexpected application errors; inspect host logs.");
    }
}
