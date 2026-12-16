using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;
public static class WorkAnalyticsLinks
{
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public static string Link(string path,WorkAnalyticsFilter filter,object? patch=null)
        =>Query(path,filter,patch);
    public static string Query(string path,object filter,object? patch=null)
    {
        var data=JsonSerializer.SerializeToNode(filter,Json)!.AsObject();
        if(patch!=null)foreach(var pair in JsonSerializer.SerializeToNode(patch,Json)!.AsObject())data[pair.Key]=pair.Value?.DeepClone();
        var values=new Dictionary<string,StringValues>();
        foreach(var p in data){if(p.Value==null)continue;if(p.Value is JsonArray a){if(a.Count>0)values[p.Key]=new StringValues(a.Select(n=>n!.ToString()).ToArray());}else values[p.Key]=p.Value.ToString();}
        return QueryHelpers.AddQueryString(path,values);
    }
}
