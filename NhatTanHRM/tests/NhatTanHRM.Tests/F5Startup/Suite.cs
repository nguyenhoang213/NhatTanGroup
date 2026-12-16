using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.F5Startup;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {

var checks=0;
void Check(string name,bool ok){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS: "+name);}
foreach(var name in new[]{"HRM_DB","HRM_Development","HRM_AuthorizationV2Test_20261204_1234abcd"}){
    var accepted=true;try{DatabaseStartupStatus.RequireHrmDatabase("Server=invalid;Database="+name+";Integrated Security=True");}catch(InvalidOperationException){accepted=false;}
    Check("Only configured HRM_DB accepted: "+name,accepted==(name=="HRM_DB"));
}
var updated=new DatabaseStartupStatus(true,[]);Check("No pending EF migration permits normal startup",updated.Updated);
var missing=new DatabaseStartupStatus(true,["20261204183420_AddExplicitWorkspaces"]);Check("Missing migration names and ordinary update guidance shown",!missing.Updated && missing.Message.Contains("20261204183420_AddExplicitWorkspaces") && missing.Message.Contains("dotnet ef database update"));
var offline=new DatabaseStartupStatus(false,[]);Check("Unavailable SQL cannot report ready",!offline.Updated && offline.Message.Contains("Không kết nối"));
Check("Migration status does not authorize or grant access",typeof(DatabaseStartupStatus).GetMethods().All(m=>m.Name is not ("Apply" or "Migrate" or "Grant")));
Console.WriteLine($"PASS: {checks} ordinary startup checks; no database connection or host.");

    }
}

