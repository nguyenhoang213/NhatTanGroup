using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

// Independent page documents share the existing row and optimistic concurrency token.
// The root stays compatible with every previously saved Management layout.
public static class WorkDashboardPreferences
{
    public static WorkReportLayout Report(string? json)
    {
        try{return WorkReportLayout.Parse((JsonNode.Parse(json??"{}") as JsonObject)?["report"]?.ToJsonString());}
        catch(Exception e) when(e is JsonException or RequestRuleException){return new();}
    }
    public static string Merge(string? previous,string configuration,bool report)
    {
        JsonObject root;
        try{root=JsonNode.Parse(previous??"{}") as JsonObject??new();}catch(JsonException){root=new();}
        if(report)root["report"]=JsonSerializer.SerializeToNode(WorkReportLayout.Parse(configuration));
        else{
            var savedReport=root["report"]?.DeepClone();
            var executive=root["executive"]?.DeepClone();
            root=JsonSerializer.SerializeToNode(WorkAnalyticsLayout.Parse(configuration))!.AsObject();
            if(savedReport!=null)root["report"]=savedReport;
            if(executive!=null)root["executive"]=executive;
        }
        var json=root.ToJsonString();if(json.Length>16000)throw new RequestRuleException("Tổng cấu hình công việc vượt giới hạn lưu trữ.");return json;
    }
    public static async Task<string> Save(ApplicationDbContext db,string user,WorkAnalyticsPreferenceForm form,bool report,CancellationToken ct)
    {
        var row=await db.WorkUserPreferences.SingleOrDefaultAsync(p=>p.UserId==user,ct);
        if((row==null?"":Convert.ToBase64String(row.RowVersion))!=(form.RowVersion??""))throw new DbUpdateConcurrencyException();
        if(row==null){row=new(){UserId=user};db.WorkUserPreferences.Add(row);}
        row.ManagementDashboardJson=Merge(row.ManagementDashboardJson,form.Configuration,report);
        await db.SaveChangesAsync(ct);return Convert.ToBase64String(row.RowVersion);
    }
}
