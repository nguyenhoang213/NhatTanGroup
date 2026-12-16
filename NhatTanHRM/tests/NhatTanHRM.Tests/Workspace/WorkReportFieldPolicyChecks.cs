using System.Text.Json;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Workspace;

internal static class WorkReportFieldPolicyChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        foreach(var type in Enum.GetValues<WorkReportFieldType>()){
            var field=new WorkReportField{Key="field",Name="Trường",Type=type,Options=type is WorkReportFieldType.Choice or WorkReportFieldType.MultiChoice?"A\nB":null};
            WorkTaskReportService.Validate([field]);
            var valid=type switch{WorkReportFieldType.Number or WorkReportFieldType.Money or WorkReportFieldType.Percentage=>"12.34",WorkReportFieldType.Date=>"2026-12-06",WorkReportFieldType.Choice=>"A",WorkReportFieldType.MultiChoice=>"A\nB",WorkReportFieldType.Boolean=>"true",WorkReportFieldType.DateTime=>"2026-12-06T09:00",WorkReportFieldType.Email=>"a@example.com",WorkReportFieldType.Url=>"https://example.com/path",WorkReportFieldType.File=>null,_=>"Văn bản"};
            var values=await WorkTaskReportService.Values(db,0,[field],[new(){Key=field.Key,Value=valid}],default);check("Report field validates and normalizes "+type,values[field.Key]==valid);
            var invalid=type switch{WorkReportFieldType.Text or WorkReportFieldType.Multiline=>new string('x',4001),WorkReportFieldType.Number or WorkReportFieldType.Money=>"abc",WorkReportFieldType.Percentage=>"101",WorkReportFieldType.Date=>"2026-02-30",WorkReportFieldType.Choice or WorkReportFieldType.MultiChoice=>"C",WorkReportFieldType.Boolean=>"yes",WorkReportFieldType.DateTime=>"yesterday",WorkReportFieldType.Email=>"invalid",WorkReportFieldType.Url=>"javascript:alert(1)",_=>"not-a-file-id"};
            var rejected=false;try{await WorkTaskReportService.Values(db,0,[field],[new(){Key=field.Key,Value=invalid}],default);}catch(RequestRuleException){rejected=true;}check("Report field rejects invalid value "+type,rejected);
        }
        var numeric=new WorkReportField{Key="amount",Name="Số tiền",Type=WorkReportFieldType.Money,Min=0,Max=100,Precision=2};
        foreach(var input in new[]{"-1","101","1.234"}){var rejected=false;try{await WorkTaskReportService.Values(db,0,[numeric],[new(){Key="amount",Value=input}],default);}catch(RequestRuleException){rejected=true;}check("Numeric limits and precision reject "+input,rejected);}
        var root=new WorkBlueprintNode{Key=1,ReportSchemaJson=JsonSerializer.Serialize(new[]{new WorkReportField{Key="total",Name="Tổng",IndicatorCode="total",Type=WorkReportFieldType.Number,InputSource=WorkReportInputSource.Aggregate,SourceCode="quantity",Aggregate=WorkReportAggregate.Sum,SourceScope=WorkReportSourceScope.Leaves}})};
        var leaf=new WorkBlueprintNode{Key=2,ParentKey=1,ReportSchemaJson=JsonSerializer.Serialize(new[]{new WorkReportField{Key="local",Name="Số lượng",IndicatorCode="quantity",Type=WorkReportFieldType.Number}})};
        var tree=new WorkTaskBlueprint{Nodes=[root,leaf]};WorkReportSourcePolicy.ValidateTree(tree);check("Library aggregate resolves common code independently of field ID",true);
        tree.Nodes.Remove(leaf);var missing=false;try{WorkReportSourcePolicy.ValidateTree(tree);}catch(RequestRuleException){missing=true;}check("Removing source branch invalidates aggregate",missing);
        tree.Nodes.Add(leaf);leaf.ReportSchemaJson=null;missing=false;try{WorkReportSourcePolicy.ValidateTree(tree);}catch(RequestRuleException){missing=true;}check("Removing source report invalidates aggregate",missing);
        root.ReportSchemaJson=null;WorkReportSourcePolicy.ValidateTree(tree);check("Removing reports together removes aggregate dependency safely",true);
    }
}
