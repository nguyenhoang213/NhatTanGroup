using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class WorkEnhancementAcceptance
{
    public static async Task Run(BusinessFixture f,BusinessHost host,Dictionary<string,HttpClient> clients,string output,string password)
    {
        var checks=new List<string>();
        void Check(string name,bool ok){if(!ok)throw new Exception("FAIL: "+name);checks.Add(name);Console.WriteLine("PASS: "+name);File.WriteAllText(Path.Combine(output,"enhancements-sql.json"),JsonSerializer.Serialize(new{checks,count=checks.Count},new JsonSerializerOptions{WriteIndented=true}));}
        if(Environment.GetEnvironmentVariable("WORK_ENHANCEMENTS_BROWSER_ONLY")=="1"){
            var launch=new System.Diagnostics.ProcessStartInfo("python","tests/NhatTanHRM.Tests/WorkAcceptance/browser-enhancements.py"){UseShellExecute=false};launch.Environment["WORK_ACCEPTANCE_URL"]=host.Client.BaseAddress!.ToString();launch.Environment["WORK_ACCEPTANCE_PASSWORD"]=password;
            using var process=System.Diagnostics.Process.Start(launch)!;await process.WaitForExitAsync();if(process.ExitCode!=0)throw new Exception("Focused browser checks failed");return;
        }
        async Task<(int Status,string Body)> Send(string path,(string,object?)[]? fields=null,string actor="owner"){
            var client=clients[actor];using var request=new HttpRequestMessage(fields==null?HttpMethod.Get:HttpMethod.Post,path);
            request.Headers.Add("X-Work-Ajax","1");request.Headers.Add("X-Requested-With","XMLHttpRequest");
            if(fields!=null){request.Content=BusinessHost.Form(fields);using var token=await client.GetAsync("/__fixture/token");request.Headers.Add("RequestVerificationToken",JsonSerializer.Deserialize<string>(await token.Content.ReadAsStringAsync())!);}
            using var response=await client.SendAsync(request);return ((int)response.StatusCode,await response.Content.ReadAsStringAsync());
        }
        async Task<string> Ok(string path,(string,object?)[]? fields=null,int status=200,string actor="owner"){
            var response=await Send(path,fields,actor);if(response.Status!=status){await File.WriteAllTextAsync(Path.Combine(output,"enhancement-error.html"),response.Body);throw new Exception(path+" HTTP "+response.Status+" expected "+status+": "+response.Body[..Math.Min(500,response.Body.Length)]);}
            Check(path+" HTTP "+status,true);return response.Body;
        }
        async Task<WorkTask> TaskRow(int id){await using var db=f.Db();return await db.WorkTasks.AsNoTracking().SingleAsync(t=>t.Id==id);}
        static string Field(string html,string name)=>WebUtility.HtmlDecode(Regex.Match(html,"<input(?=[^>]*name=\""+Regex.Escape(name)+"\")[^>]*value=\"([^\"]*)\"",RegexOptions.IgnoreCase).Groups[1].Value);
        var key="E-"+Guid.NewGuid().ToString("N")[..8];
        var workspace=JsonDocument.Parse(await Ok("/Workspaces/Create",[("RequestId",Guid.NewGuid()),("Name",key),("Color","#dc2626"),("Icon","bi-people"),("Managers",f.People["manager"]),("Members",f.People["second"]),("MembersCanViewAllTasks",true),("MembersCanCreateTasks",true)])).RootElement.GetProperty("id").GetInt32();
        var tree=new List<WorkTask>();
        await using(var db=f.Db()){
            for(var level=0;level<5;level++){
                var task=new WorkTask{Code=key+"-"+level,Title=key+" level "+level,Description="Source description",WorkspaceId=workspace,ParentTask=tree.LastOrDefault(),CreatedByEmployeeId=f.People["owner"],AssignedToEmployeeId=f.People["owner"],Privacy=WorkTaskPrivacy.Public,Visibility=WorkTaskVisibility.Shared,StartAt=DateTime.Today.AddDays(-10).AddHours(9),DueAt=DateTime.Today.AddDays(-8).AddHours(9),Progress=42,Weight=level+1,Result="Do not copy this result",Status=WorkTaskStatus.InProgress};
                WorkTaskWorkflowPolicy.Snapshot(task,new());task.Checklists.Add(new(){Content="Source checklist",IsCompleted=true});db.Add(task);tree.Add(task);
            }
            await db.SaveChangesAsync();db.WorkTaskHistories.Add(new(){WorkTaskId=tree[0].Id,ActorEmployeeId=f.People["owner"],Action="SourceOnlyHistory"});db.WorkTaskComments.Add(new(){WorkTaskId=tree[0].Id,EmployeeId=f.People["owner"],Content="Do not copy source comment"});await db.SaveChangesAsync();
        }
        var root=tree[0].Id;
        async Task<int> Copy(bool children,string title,Guid requestId){
            var html=await Ok($"/MyWork/CopyTask/{root}?includeChildren={children.ToString().ToLowerInvariant()}");var hash=Field(html,"SourceHash");Check("Copy form captures valid source hash",hash.Length==64);
            await Ok("/MyWork/CopyTask",[("SourceTaskId",root),("SourceHash",hash),("RequestId",requestId),("IncludeChildren",children),("Title",title),("DestinationWorkspaceId",workspace),("Privacy","Private"),("StartsAtLocal",DateTime.Today.AddDays(1).AddHours(9).ToString("yyyy-MM-ddTHH:mm")),("TimeZoneId","Asia/Ho_Chi_Minh"),("DeadlineOffsetMinutes",120)]);
            await using var db=f.Db();return await db.WorkTaskSpawns.Where(s=>s.RequestId==requestId).Select(s=>s.RootTaskId).SingleAsync();
        }
        var single=await Copy(false,key+" single renamed",Guid.NewGuid());var copy=await Copy(true,key+" tree renamed",Guid.NewGuid());
        await using(var db=f.Db()){
            Check("Single copy creates no children",!await db.WorkTasks.AnyAsync(t=>t.ParentTaskId==single));
            var ids=WorkTaskTreeQuery.Descendants(db.WorkTasks,copy);var copied=await db.WorkTasks.Where(t=>t.Id==copy || ids.Contains(t.Id)).Include(t=>t.Checklists).ToListAsync();
            Check("Full copy creates a five-level tree",copied.Count==5 && copied.Count(t=>t.ParentTaskId.HasValue)==4);
            Check("Root title and relative deadline can be changed",copied.Single(t=>t.Id==copy).Title==key+" tree renamed" && copied.Single(t=>t.Id==copy).DueAt-copied.Single(t=>t.Id==copy).StartAt==TimeSpan.FromHours(2));
            Check("Description, weights and workflow are preserved",copied.All(t=>t.Description=="Source description" && t.WorkflowRulesJson!=null) && copied.Sum(t=>t.Weight)==15);
            Check("Copied progress/result/checklists are reset",copied.All(t=>t.Progress==0 && t.Result==null && t.Checklists.Count==1 && t.Checklists.All(c=>!c.IsCompleted)));
            var copiedIds=copied.Select(t=>t.Id).ToArray();Check("Source comments and history are not copied",!await db.WorkTaskComments.AnyAsync(c=>copiedIds.Contains(c.WorkTaskId)) && !await db.WorkTaskHistories.AnyAsync(h=>copiedIds.Contains(h.WorkTaskId) && h.Action=="SourceOnlyHistory"));
        }
        var sourcePage=await Ok("/MyWork/CopyTask/"+root);var sourceHash=Field(sourcePage,"SourceHash");
        await Ok("/MyWork/SaveTemplate",[("SourceTaskId",root),("SourceHash",sourceHash),("RequestId",Guid.NewGuid()),("IncludeChildren",true),("Name",key+" template")]);
        int templateId;long versionId;string versionHash;string immutable;
        await using(var db=f.Db()){var template=await db.WorkTaskTemplates.SingleAsync(t=>t.Name==key+" template");templateId=template.Id;var version=await db.WorkTaskTemplateVersions.SingleAsync(v=>v.TemplateId==templateId && v.Version==1);versionId=version.Id;versionHash=version.ContentHash;immutable=version.BlueprintJson;var original=await db.WorkTasks.SingleAsync(t=>t.Id==root);original.Description="Edited source after saving template";await db.SaveChangesAsync();}
        var templatePage=await Ok("/MyWork/TemplateVersion?versionId="+versionId);var request=Guid.NewGuid();
        await Ok("/MyWork/CopyTask",[("TemplateVersionId",versionId),("SourceHash",versionHash),("RequestId",request),("Title",key+" from template"),("DestinationWorkspaceId",workspace),("Privacy","Private"),("StartsAtLocal",DateTime.Today.AddDays(2).AddHours(9).ToString("yyyy-MM-ddTHH:mm")),("TimeZoneId","Asia/Ho_Chi_Minh")]);
        await using(var db=f.Db()){var id=await db.WorkTaskSpawns.Where(s=>s.RequestId==request).Select(s=>s.RootTaskId).SingleAsync();Check("Saved version is independent of later source edits",(await TaskRow(id)).Description=="Source description" && (await db.WorkTaskTemplateVersions.SingleAsync(v=>v.Id==versionId)).BlueprintJson==immutable);}
        await Ok($"/MyWork/Repeating?workspaceId={workspace}&section=templates");await Ok($"/MyWork/Repeating?workspaceId={workspace}&section=schedules");
        var fields=new[]{("sales","Sales",WorkReportFieldType.Money,WorkReportAggregate.Sum),("rooms","Rooms",WorkReportFieldType.Number,WorkReportAggregate.Average),("maximum","Maximum",WorkReportFieldType.Number,WorkReportAggregate.Maximum),("minimum","Minimum",WorkReportFieldType.Number,WorkReportAggregate.Minimum),("count","Count",WorkReportFieldType.Text,WorkReportAggregate.Count)};
        WorkTask branch;
        await using(var db=f.Db()){branch=new(){Code=key+" branch",Title=key+" branch",Description="Branch",ParentTaskId=tree[1].Id,WorkspaceId=workspace,CreatedByEmployeeId=f.People["owner"],AssignedToEmployeeId=f.People["owner"],Privacy=WorkTaskPrivacy.Public,Visibility=WorkTaskVisibility.Shared,Status=WorkTaskStatus.InProgress};WorkTaskWorkflowPolicy.Snapshot(branch,new());db.Add(branch);await db.SaveChangesAsync();}
        var form=new List<(string,object?)>{("TaskId",root),("RowVersion",Convert.ToBase64String((await TaskRow(root)).RowVersion)),("ApplyToChildren",true)};
        for(var i=0;i<fields.Length;i++){var item=fields[i];form.AddRange([($"Fields[{i}].Key",item.Item1),($"Fields[{i}].Name",item.Item2),($"Fields[{i}].Type",item.Item3),($"Fields[{i}].Aggregate",item.Item4),($"Fields[{i}].Order",i),($"Fields[{i}].Required",true)]);}
        await Ok("/MyWork/SaveReportForm",form.ToArray());
        await using(var db=f.Db())Check("Report form applies to all six owned tree tasks",await db.WorkTaskReportSchemas.CountAsync(s=>tree.Select(t=>t.Id).Contains(s.WorkTaskId) || s.WorkTaskId==branch.Id)==6);
        async Task Submit(int id,string amount,string room){
            await using var db=f.Db();var schema=await db.WorkTaskReportSchemas.SingleAsync(s=>s.WorkTaskId==id);
            var values=new[]{amount,room,amount,amount,"reported"};var payload=new List<(string,object?)>{("TaskId",id),("SchemaVersion",schema.Version),("RowVersion",Convert.ToBase64String((await TaskRow(id)).RowVersion))};
            for(var i=0;i<fields.Length;i++)payload.AddRange([($"Values[{i}].Key",fields[i].Item1),($"Values[{i}].Value",values[i])]);await Ok("/MyWork/SubmitStructuredReport",payload.ToArray());
        }
        await Submit(tree[^1].Id,"100","20");await Submit(branch.Id,"70","30");
        await using(var db=f.Db()){
            var rows=await WorkTaskReportService.Aggregate(db,await db.WorkTasks.SingleAsync(t=>t.Id==root),f.People["owner"],default);
            Check("Five aggregate operations work across five levels",rows.Single(r=>r.Key=="sales").Value==170 && rows.Single(r=>r.Key=="rooms").Value==25 && rows.Single(r=>r.Key=="maximum").Value==100 && rows.Single(r=>r.Key=="minimum").Value==70 && rows.Single(r=>r.Key=="count").Value==2);
            var schema=await db.WorkTaskReportSchemas.SingleAsync(s=>s.WorkTaskId==root);var secret=new WorkTask{Code=key+" secret",Title=key+" PRIVATE",WorkspaceId=workspace,ParentTaskId=root,Privacy=WorkTaskPrivacy.Private,Visibility=WorkTaskVisibility.Private,AssignedToEmployeeId=f.People["outsider"],CreatedByEmployeeId=f.People["outsider"]};db.Add(secret);await db.SaveChangesAsync();
            db.WorkTaskReportSubmissions.Add(new(){WorkTaskId=secret.Id,SchemaVersion=1,SchemaJson=schema.SchemaJson,ValuesJson=JsonSerializer.Serialize(new Dictionary<string,string>{{"sales","888"}}),SubmittedByEmployeeId=f.People["outsider"]});await db.SaveChangesAsync();
            var after=await WorkTaskReportService.Aggregate(db,await db.WorkTasks.SingleAsync(t=>t.Id==root),f.People["owner"],default);Check("Private descendant cannot leak into aggregates",after.Single(r=>r.Key=="sales").Value==170 && after.Single(r=>r.Key=="sales").Samples==2);
        }
        await Ok("/MyWork/Details/"+root);await Ok("/MyWork/ExportChildReport?taskId="+root);
        await Ok("/MyWork/SaveReportForm",[("TaskId",root),("RowVersion",Convert.ToBase64String((await TaskRow(root)).RowVersion))],403,"second");
        var report=await Ok($"/WorkReports?Mode=workspace&WorkspaceId={workspace}&panel=overview");Check("Overview contains six real metrics and status chart",Regex.Matches(report,"class=\"wm-overview-card\"").Count==6 && report.Contains("wm-overview-status"));
        Check("Overview does not disclose private task title",!WebUtility.HtmlDecode(report).Contains(key+" PRIVATE"));
        await File.WriteAllTextAsync(Path.Combine(output,"enhancements-context.json"),JsonSerializer.Serialize(new{workspaceId=workspace,rootTaskId=root,templateVersionId=versionId}));
        var start=new System.Diagnostics.ProcessStartInfo("python","tests/NhatTanHRM.Tests/WorkAcceptance/browser-enhancements.py"){UseShellExecute=false};start.Environment["WORK_ACCEPTANCE_URL"]=host.Client.BaseAddress!.ToString();start.Environment["WORK_ACCEPTANCE_PASSWORD"]=password;
        using var browser=System.Diagnostics.Process.Start(start)!;await browser.WaitForExitAsync();Check("Focused menu/copy/template/overview browser checks",browser.ExitCode==0);
    }
}
