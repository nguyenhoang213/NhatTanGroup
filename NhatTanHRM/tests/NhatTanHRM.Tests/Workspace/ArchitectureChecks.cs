using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Workspace;

static class ArchitectureChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        var assembly=typeof(WorkWorkspaceAccess).Assembly;
        foreach(var type in new[]{"NhatTanHRM.Services.Releases.ReleaseCoordinator","NhatTanHRM.Services.Releases.ReleasePackage","NhatTanHRM.Services.AuthorizationV2.AuthorizationRuntimeV2","NhatTanHRM.Services.AuthorizationV2.AuthorizationProductionStateV2","NhatTanHRM.Services.AuthorizationV2.AuthorizationCutoverV2","NhatTanHRM.Services.WorkspaceDevelopmentReadiness","NhatTanHRM.Services.WorkspaceSchemaContract"})
            check("Obsolete release/activation type removed "+type,assembly.GetType(type)==null);
        check("Workspace no longer exposes phase readiness",typeof(WorkWorkspaceAccess).GetMethod("Ready")==null);
        check("Endpoint mapping retained without release hash",EndpointRegistryV2.All.Count==EndpointRegistryV2.DiscoverMvcDeclarations().Length && typeof(EndpointRegistryV2).GetProperty("Hash")==null);
        check("Refactor does not change EF schema or historical mappings",!db.Database.HasPendingModelChanges());
        var phases=db.GetService<IMigrationsAssembly>().Migrations.Keys.Where(id=>string.CompareOrdinal(id,"20261204081048_AllowSystemWorkflowReassignment")>0 && string.CompareOrdinal(id,"20261205072202_AddWorkspaceReports")<=0).ToArray();
        check("Exactly nine existing Workspace migrations remain in source",phases.Length==9 && phases.Last().EndsWith("_AddWorkspaceReports"));
        foreach(var status in new[]{new DatabaseStartupStatus(false,[]),new DatabaseStartupStatus(true,[phases[0]]),new DatabaseStartupStatus(true,[])}){
            var context=new DefaultHttpContext();context.Response.Body=new MemoryStream();
            context.SetEndpoint(new Endpoint(_=>Task.CompletedTask,new EndpointMetadataCollection(new ControllerActionDescriptor()),"MVC fixture"));
            var next=false;await new DatabaseStartupMiddleware(_=>{next=true;return Task.CompletedTask;},status).InvokeAsync(context);
            check("MVC startup behavior is ordinary connection/migration status: "+status.Connected+"/"+status.PendingMigrations.Count,next==status.Updated && (status.Updated || context.Response.StatusCode==503));
            if(!status.Updated){context.Response.Body.Position=0;var text=await new StreamReader(context.Response.Body).ReadToEndAsync();check("503 has actionable explanation and no-store",text==status.Message && context.Response.Headers.CacheControl=="no-store");}
        }
        var staticContext=new DefaultHttpContext();var passed=false;
        await new DatabaseStartupMiddleware(_=>{passed=true;return Task.CompletedTask;},new(false,[])).InvokeAsync(staticContext);
        check("Metadata check does not intercept independent static/minimal endpoints",passed);
        var state=new AccountStateV2("user",true,null,1,true,false,3,true,7,8);
        foreach(var action in new[]{"Index","Export"}){
            var report=await new EndpointResourceResolverV2(db).ResolveAsync(EndpointRegistryV2.Find("WorkReports",action,"GET")!,new Dictionary<string,object?>(),state);
            check("Reports use real permission mapping without phase flags "+action,report.Guard==true && report.Permissions.Contains("WorkReports.View") && (action!="Export" || report.Permissions.Contains("WorkReports.Export")));
        }
        // Before model binding, an untrusted user cannot reach a controller just because release gates were removed.
        var actionDescriptor=new ControllerActionDescriptor{ControllerName="Employee",ActionName="Index",ControllerTypeInfo=typeof(NhatTanHRM.Controllers.EmployeeController).GetTypeInfo()};
        var actionContext=new ActionContext(new DefaultHttpContext(),new RouteData(),actionDescriptor);
        var filterContext=new AuthorizationFilterContext(actionContext,[]);
        await new AuthorizationIdentityFilterV2(new MemoryStore{State=null}).OnAuthorizationAsync(filterContext);
        check("Identity filter still challenges anonymous business access before binding",filterContext.Result is ChallengeResult);
    }
}
