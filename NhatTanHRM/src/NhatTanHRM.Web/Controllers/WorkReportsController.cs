using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using System.Security.Claims;
namespace NhatTanHRM.Controllers;

[Authorize]
[TypeFilter(typeof(WorkWorkspaceMutationFilter), Order = int.MinValue)]
public sealed partial class WorkReportsController(ApplicationDbContext db, PermissionService permissions, IWebHostEnvironment environment) : Controller
{
    private async Task<(IQueryable<WorkTask> Allowed,IQueryable<WorkTask> Exportable)?> Source(WorkspaceReportFilter f,CancellationToken ct)
    {
        var user=User.FindFirstValue(ClaimTypes.NameIdentifier)??"";
        if(f.Mode=="management"){
            var reportScope=await permissions.GetScopeAsync(user,"WorkReports.View",ct);if(reportScope==null)return null;
            var all=WorkspaceReportQuery.Managed(db,reportScope);
            var reportExportScope=await permissions.GetScopeAsync(user,"WorkReports.Export",ct);
            return(all,reportExportScope==null?all.Where(t=>false):WorkspaceReportQuery.Scope(all,reportExportScope));
        }
        var actor=await PersonalSpaceAccess.EmployeeIdAsync(db,User,ct);if(actor==null)return null;
        var own=new PermissionResource(actor);
        if(!await permissions.AllowsAsync(user,"PersonalWorkTasks.View",own,ct))return null;
        var shared=await permissions.AllowsAsync(user,"PersonalWorkTasks.SharedView",own,ct);
        var scope=await permissions.GetScopeAsync(user,f.Mode=="management"?"WorkReports.View":"PersonalWorkTasks.Report",ct);if(scope==null)return null;
        var exportScope=await permissions.GetScopeAsync(user,f.Mode=="management"?"WorkReports.Export":"PersonalWorkTasks.Export",ct);
        var allowed=WorkspaceReportQuery.Authorized(db,actor.Value,shared,false);
        var exportable=WorkspaceReportQuery.Authorized(db,actor.Value,shared,true);
        if(f.Mode=="personal"){
            allowed=allowed.Where(WorkWorkspaceAccess.RelationPredicate(actor.Value,"all"));
            exportable=exportable.Where(WorkWorkspaceAccess.RelationPredicate(actor.Value,"all"));
        }
        if(f.Mode=="workspace"){
            if(!shared || !await WorkWorkspaceAccess.Memberships(db,actor.Value).AnyAsync(w=>w.Id==f.WorkspaceId &&
                (w.OwnerEmployeeId==actor || w.Members.Any(m=>m.EmployeeId==actor && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || w.Settings.MembersCanViewReports),ct))return null;
            allowed=allowed.Where(t=>t.WorkspaceId==f.WorkspaceId);exportable=exportable.Where(t=>t.WorkspaceId==f.WorkspaceId);
        }
        if(exportScope==null)exportable=exportable.Where(t=>false);
        return (allowed,exportable);
    }
}
