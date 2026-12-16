using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public static class WorkReportLinks
{
    public static string Link(WorkspaceReportFilter filter,object? patch=null,string action="Index") =>
        WorkAnalyticsLinks.Query("/WorkReports/"+action,filter,patch);
    public static WorkspaceReportFilter Group(WorkspaceReportFilter f,WorkspaceReportGroup group,string metric)=>f.Dimension switch{
        "branch"=>f with {BranchId=group.Id??0,Metric=metric,Page=1},"department"=>f with {DepartmentId=group.Id??0,Metric=metric,Page=1},
        "workspace"=>f with {WorkspaceId=group.Id??0,Metric=metric,Page=1},"group"=>f with {GroupId=group.Id??0,Metric=metric,Page=1},
        "status"=>f with {Status=(Models.WorkTaskStatus)group.Id!.Value,Metric=metric,Page=1},"priority"=>f with {Priority=(Models.WorkTaskPriority)group.Id!.Value,Metric=metric,Page=1},
        "time" when group.Id>0=>f with {DatePreset="custom",From=new DateTime(group.Id.Value/10000,group.Id.Value/100%100,group.Id.Value%100),To=new DateTime(group.Id.Value/10000,group.Id.Value/100%100,group.Id.Value%100),Metric=metric,Page=1},
        _=>f with {EmployeeId=group.Id,Metric=metric,Page=1}};
}
