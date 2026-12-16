using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Workspace;

static class WorkTaskMetadataChecks
{
    public static void Run(ApplicationDbContext db,Action<string,bool> check)
    {
        void Reject(string name,Action action){var rejected=false;try{action();}catch(RequestRuleException){rejected=true;}check(name,rejected);}
        var fixtures=new Dictionary<WorkCustomFieldType,string>{
            [WorkCustomFieldType.Text]="Hồ sơ",[WorkCustomFieldType.LongText]="Dòng 1\nDòng 2",[WorkCustomFieldType.Number]="-123.4567",[WorkCustomFieldType.Money]="12345.67",
            [WorkCustomFieldType.Date]="2028-02-29",[WorkCustomFieldType.DateTime]="2026-12-31T23:30+07:00",[WorkCustomFieldType.Boolean]="false",
            [WorkCustomFieldType.SingleSelect]="5",[WorkCustomFieldType.MultiSelect]="5,6",[WorkCustomFieldType.Employee]="42",[WorkCustomFieldType.Url]="https://example.test/a?x=1"};
        check("Exactly eleven metadata field types",Enum.GetValues<WorkCustomFieldType>().Length==11);
        var culture=CultureInfo.CurrentCulture;
        try{
            foreach(var locale in new[]{"vi-VN","en-US"}){
                CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(locale);
                foreach(var (type,raw) in fixtures){
                    var field=new WorkCustomFieldDefinition{Id=10,Name="Kiểm tra",Type=type,Version=3,Options=[new(){Id=5},new(){Id=6}]};
                    var value=WorkTaskMetadataPolicy.Parse(field,raw);
                    check($"Typed value present {locale}/{type}",WorkTaskMetadataPolicy.HasValue(value) && value.FieldId==10 && value.FieldVersion==3);
                    var roundtrip=WorkTaskMetadataPolicy.Parse(field,WorkTaskMetadataPolicy.Raw(value,type));
                    check($"Typed roundtrip {locale}/{type}",value.TextValue==roundtrip.TextValue && value.NumberValue==roundtrip.NumberValue && value.DateValue==roundtrip.DateValue && value.BooleanValue==roundtrip.BooleanValue && value.EmployeeId==roundtrip.EmployeeId && value.OptionIdsJson==roundtrip.OptionIdsJson);
                    check($"Blank does not fabricate default {locale}/{type}",!WorkTaskMetadataPolicy.HasValue(WorkTaskMetadataPolicy.Parse(field," ")));
                }
            }
        }finally{CultureInfo.CurrentCulture=culture;}
        foreach(var pair in new[]{(WorkCustomFieldType.Text,new string('x',251)),(WorkCustomFieldType.Number,"1,234"),(WorkCustomFieldType.Number,"1e4"),(WorkCustomFieldType.Number,"1.12345"),(WorkCustomFieldType.Money,"1.234"),(WorkCustomFieldType.Date,"2027-02-29"),(WorkCustomFieldType.DateTime,"2026-12-31T23:30"),(WorkCustomFieldType.Boolean,"yes"),(WorkCustomFieldType.Employee,"0"),(WorkCustomFieldType.Url,"javascript:alert(1)"),(WorkCustomFieldType.Url,"file:///secret"),(WorkCustomFieldType.SingleSelect,"5,6"),(WorkCustomFieldType.MultiSelect,"5,5"),(WorkCustomFieldType.MultiSelect,"99"),(WorkCustomFieldType.MultiSelect,"5,no")})
            Reject("Reject malformed "+pair.Item1+"/"+pair.Item2,()=>WorkTaskMetadataPolicy.Parse(new(){Type=pair.Item1,Options=[new(){Id=5},new(){Id=6}]},pair.Item2));
        var optionField=new WorkCustomFieldDefinition{Type=WorkCustomFieldType.MultiSelect,Options=[new(){Id=5,IsArchived=true},new(){Id=6}]};
        Reject("Retired option cannot be newly assigned",()=>WorkTaskMetadataPolicy.Parse(optionField,"5"));
        check("Existing retired option survives edit",WorkTaskMetadataPolicy.Parse(optionField,"5,6",[5]).OptionIdsJson=="[5,6]");
        check("Datetime offset normalizes UTC across year boundary",WorkTaskMetadataPolicy.Parse(new(){Type=WorkCustomFieldType.DateTime},"2027-01-01T01:00+07:00").DateValue==new DateTime(2026,12,31,18,0,0));
        check("False checkbox satisfies required",WorkTaskMetadataPolicy.HasValue(WorkTaskMetadataPolicy.Parse(new(){Type=WorkCustomFieldType.Boolean},"false")));
        Reject("Unknown field type fails closed",()=>WorkTaskMetadataPolicy.Parse(new(){Type=(WorkCustomFieldType)12},"x"));
        Reject("Color injection rejected",()=>WorkTaskMetadataPolicy.Appearance("OK","red;display:none"));
        Reject("Empty name rejected",()=>WorkTaskMetadataPolicy.Appearance(" ","#123456"));
        Reject("Canonical mapping immutable",()=>WorkTaskMetadataPolicy.Mapping(WorkTaskStatus.Todo,WorkTaskStatus.Completed,true));
        WorkTaskMetadataPolicy.Mapping(WorkTaskStatus.Todo,WorkTaskStatus.Completed,false);
        check("New mapping uses original enum numbers",(int)WorkTaskStatus.Completed==4 && (int)WorkTaskPriority.Urgent==3);
        var edges=new[]{(From:1,To:2),(From:2,To:3),(From:3,To:4)};
        Reject("Dependency self reference rejected",()=>WorkTaskMetadataPolicy.Dependency(1,1,edges));
        Reject("Multi-hop dependency cycle rejected",()=>WorkTaskMetadataPolicy.Dependency(4,1,edges));
        WorkTaskMetadataPolicy.Dependency(1,4,edges);check("Non-cyclic shortcut allowed",true);
        Reject("Parent-child implicit completion edge participates in cycle detection",()=>WorkTaskMetadataPolicy.Dependency(1,2,[(2,1)]));
        Reject("Cycle across task trees rejected",()=>WorkTaskMetadataPolicy.Dependency(1,4,[(4,3),(3,2),(2,1)]));
        var workflowTask=new WorkTask{CreatedByEmployeeId=1,AssignedToEmployeeId=2,ReviewerEmployeeId=3,RequiresReview=true,Result="Xong",Status=WorkTaskStatus.Todo};
        WorkTaskWorkflowPolicy.Snapshot(workflowTask,new(){RequireAcceptance=true});
        check("Pending acceptance cannot use custom status",!WorkTaskMetadataPolicy.CanSelect(workflowTask,2,WorkTaskStatus.InProgress));
        WorkTaskWorkflowPolicy.Accept(workflowTask,2,true,null);workflowTask.Status=WorkTaskStatus.InProgress;
        check("Custom completed mapping cannot bypass reviewer",!WorkTaskMetadataPolicy.CanSelect(workflowTask,2,WorkTaskStatus.Completed));
        check("Custom status can submit for review",WorkTaskMetadataPolicy.CanSelect(workflowTask,2,WorkTaskStatus.PendingReview));
        workflowTask.Status=WorkTaskStatus.PendingReview;
        check("Only reviewer can accept custom completed mapping",WorkTaskMetadataPolicy.CanSelect(workflowTask,3,WorkTaskStatus.Completed) && !WorkTaskMetadataPolicy.CanSelect(workflowTask,2,WorkTaskStatus.Completed));
        check("Same PendingReview mapping cannot silently retire review",!WorkTaskMetadataPolicy.CanSelect(workflowTask,2,WorkTaskStatus.PendingReview));
        workflowTask.Status=WorkTaskStatus.Completed;
        foreach(var target in Enum.GetValues<WorkTaskStatus>())check("Custom status cannot directly reopen closed task "+target,!WorkTaskMetadataPolicy.CanSelect(workflowTask,2,target));
        var longChain=Enumerable.Range(1,9999).Select(i=>(From:i,To:i+1)).ToArray();
        Reject("Ten thousand node cycle detected without recursion",()=>WorkTaskMetadataPolicy.Dependency(10000,1,longChain));
        Reject("Unfinished predecessor blocks start",()=>WorkTaskMetadataPolicy.Start(true));WorkTaskMetadataPolicy.Start(false);
        foreach(var basis in new[]{"due","start","span"}){
            var sql=WorkTaskMetadataQuery.Calendar(WorkWorkspaceAccess.Readable(db,3),new(2026,12,1),new(2027,1,1),basis).ToQueryString();
            check("Calendar SQL preserves source ACL "+basis,sql.Contains("IsActive") && sql.Contains("Privacy") && sql.Contains(basis=="start"?"StartAt":"DueAt"));
        }
        check("Calendar span crosses year",WorkTaskMetadataQuery.OnDate(new(2026,12,30),new(2027,1,2),new(2027,1,1),"span"));
        check("Calendar undated excluded",!WorkTaskMetadataQuery.OnDate(null,null,new(2027,1,1),"span"));
        check("Calendar start without deadline included",WorkTaskMetadataQuery.OnDate(new(2027,1,1),null,new(2027,1,1),"start"));
        check("Calendar due basis does not use start",!WorkTaskMetadataQuery.OnDate(new(2027,1,1),null,new(2027,1,1),"due"));
        var datedTasks=new[]{new WorkTask{Id=1},new WorkTask{Id=2,DueAt=new(2026,12,15)},new WorkTask{Id=3,DueAt=new(2027,1,15)}}.AsQueryable();
        check("Calendar includes undated bucket without future dated tasks",WorkTaskMetadataQuery.Calendar(datedTasks,new(2026,12,1),new(2027,1,1),"due").Select(t=>t.Id).SequenceEqual(new[]{1,2}));
        var definitions=new[]{new WorkWorkspaceStatus{Id=5,Status=WorkTaskStatus.Todo,Name="Chuẩn bị"}};
        check("Custom status display preserves acceptance label",WorkTaskMetadataDisplay.Status(WorkTaskStatus.Todo,WorkAcceptanceState.Pending,5,definitions)==WorkTaskStatusText.Get(WorkTaskStatus.Todo,WorkAcceptanceState.Pending));
        check("Custom status name displayed for canonical match",WorkTaskMetadataDisplay.Status(WorkTaskStatus.Todo,WorkAcceptanceState.NotRequired,5,definitions)=="Chuẩn bị");
        check("Stale custom status mapping cannot change canonical display",WorkTaskMetadataDisplay.Status(WorkTaskStatus.Completed,WorkAcceptanceState.NotRequired,5,definitions)==WorkTaskStatusText.Get(WorkTaskStatus.Completed));
        check("Custom priority names remain workspace scoped",WorkTaskMetadataDisplay.Priority(WorkTaskPriority.High,2,[new(){WorkspaceId=1,Priority=WorkTaskPriority.High,Name="Khác nguồn"}])==WorkTaskStatusText.Get(WorkTaskPriority.High));
        foreach(var (type,raw) in fixtures){
            var field=new WorkCustomFieldDefinition{Id=10,Type=type,Options=[new(){Id=5},new(){Id=6}]};
            var query=WorkTaskMetadataQuery.Filter(db,WorkWorkspaceAccess.Readable(db,3),20,30,field,raw);
            var sql=query.ToQueryString();check("Typed filter translates SQL without join duplication "+type,sql.Contains("EXISTS") && sql.Contains("WorkTaskFieldValues") && sql.Contains("WorkTaskLabels") && sql.Contains("Privacy"));
        }
        var assembly=db.GetService<IMigrationsAssembly>();var id=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkspaceTaskMetadata"));
        var migration=assembly.CreateMigration(assembly.Migrations[id],db.Database.ProviderName!);
        check("Phase5 exactly eight metadata tables",migration.UpOperations.OfType<CreateTableOperation>().Count()==8);
        check("Phase5 only two additive task columns",migration.UpOperations.OfType<AddColumnOperation>().Select(c=>c.Name).Order().SequenceEqual(new[]{"CustomStatusId","RequiredFieldIdsJson"}.Order()));
        check("Phase5 no business/catalog DML or destructive operations",migration.UpOperations.All(o=>o is CreateTableOperation or AddColumnOperation or CreateIndexOperation or AddForeignKeyOperation));
        check("Metadata foreign keys never cascade",migration.UpOperations.OfType<CreateTableOperation>().SelectMany(t=>t.ForeignKeys).All(f=>f.OnDelete is ReferentialAction.NoAction or ReferentialAction.Restrict));
        var key=db.Model.FindEntityType(typeof(WorkTaskDependency))!.FindPrimaryKey()!;
        check("Unique dependency pair",key.Properties.Select(p=>p.Name).SequenceEqual(new[]{"PredecessorId","SuccessorId"}));
        check("Unique task label avoids multiplying task count",db.Model.FindEntityType(typeof(WorkTaskLabel))!.FindPrimaryKey()!.Properties.Count==2);
        check("Field numeric storage preserves precision",db.Model.FindEntityType(typeof(WorkTaskFieldValue))!.FindProperty("NumberValue")!.GetScale()==4);
        check("No new permissions or auto-grants",PermissionCatalogV2.Find("PersonalWorkTasks.DecideReopen")!.Id==169);
        check("Registry exactly matches discovery",EndpointRegistryV2.All.Select(e=>e.Key).Order().SequenceEqual(EndpointRegistryV2.DiscoverMvcDeclarations().Order()));
        foreach(var (controller,action) in new[]{(typeof(WorkspacesController),"SaveMetadata"),(typeof(MyWorkController),"SaveTaskMetadata"),(typeof(MyWorkController),"SaveDependency")}){
            var method=controller.GetMethod(action)!;check("Metadata POST+CSRF "+action,method.GetCustomAttribute<HttpPostAttribute>()!=null && method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>()!=null);
        }
    }
}
