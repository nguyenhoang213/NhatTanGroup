using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveWorkspaceAsync(EndpointEntryV2 entry, IReadOnlyDictionary<string, object?> args,
        AccountStateV2 actor, CancellationToken ct)
    {
        EndpointResolutionV2 Deny(string reason) => new(false, reason, [], []);
        var own = new AuthorizationResourceV2(actor.EmployeeId, actor.BranchId, actor.DepartmentId);
        EndpointResolutionV2 Allow(string code) => new(true, "WorkspaceRoleResolved", [code], [own]);
        object? Arg(string key) => args.FirstOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;
        if (actor.EmployeeId is not int employee || !actor.EmployeeActive) return Deny("ActiveEmployeeRequired");
        var operation = EndpointRegistryV2.Template(entry).Operation;
        if (operation == "Create") return Allow("PersonalWorkspaces.Create");
        if (operation == "Search") return Allow("Workspaces.AddMember") with { Resources = [] };
        if (operation == "SaveTabs") return Allow("PersonalWorkTasks.SavePreference");
        var form = args.Values.OfType<WorkWorkspaceForm>().SingleOrDefault();
        var configuration=args.Values.OfType<WorkWorkspaceConfiguration>().SingleOrDefault();
        var metadata=args.Values.OfType<WorkspaceMetadataModel>().SingleOrDefault();
        var id = metadata?.WorkspaceId ?? configuration?.Id ?? form?.Id ?? (int.TryParse((entry.Action is "SaveGroup" or "MoveTask" ? Arg("workspaceId") : Arg("id"))?.ToString(), out var value) ? value : 0);
        var w = await WorkWorkspaceAccess.Memberships(db, employee).Include(w => w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w => w.Id == id, ct);
        if (w == null) return Deny("WorkspaceMembershipRequired");
        if (operation == "View") return entry.Action=="Metadata"?new(true,"MetadataMembershipResolved",["PersonalWorkTasks.View","PersonalWorkTasks.SharedView"],[own]):Allow("PersonalWorkTasks.View");
        if (operation == "Group") operation = Arg("id") is null ? "CreateGroup" : "EditGroup";
        if (operation is "CreateGroup" or "EditGroup" or "MoveTask") {
            if(!WorkWorkspaceConfigurationPolicy.Allows(w,employee,operation)) return Deny("WorkspaceCapabilityDenied");
            return Allow("PersonalWorkspaces."+operation);
        }
        if (!WorkWorkspaceAccess.CanManage(w, employee)) return Deny("WorkspaceManagerRequired");
        if (operation is "ManageRoles" or "TransferOwnership" or "Archive" or "Restore" && w.OwnerEmployeeId != employee) return Deny("WorkspaceOwnerRequired");
        if (w.IsArchived && operation != "Restore") return Deny("WorkspaceArchived");
        if (operation == "Group") operation = Arg("id") is null ? "CreateGroup" : "EditGroup";
        return Allow("PersonalWorkspaces." + operation);
    }
}
