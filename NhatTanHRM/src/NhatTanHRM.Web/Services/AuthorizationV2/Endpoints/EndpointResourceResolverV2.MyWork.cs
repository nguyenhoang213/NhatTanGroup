using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveMyWorkAsync(EndpointEntryV2 entry,
        IReadOnlyDictionary<string, object?> args, AccountStateV2 actor, CancellationToken ct)
    {
        object? Arg(string name) => args.SingleOrDefault(p => p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string name) => int.TryParse(Arg(name)?.ToString(), out var n) ? n : null;
        var own = new AuthorizationResourceV2(actor.EmployeeId, actor.BranchId, actor.DepartmentId);
        EndpointResolutionV2 Result(params string[] codes) => new(true, "WorkRelationshipResolved", codes, [own]);
        EndpointResolutionV2 Deny(string reason) => new(false, reason, [], []);
        if (actor.EmployeeId is not int employeeId || !actor.EmployeeActive) return Deny("ActiveEmployeeRequired");
        if(entry.Action=="Export")return Result("PersonalWorkTasks.View","PersonalWorkTasks.Export");
        if(entry.Action is "Library" or "SaveLibrary" or "PreviewLibrary" or "UseLibrary" or "ShareLibrary" or "LibraryState" or "DownloadLibraryDocument")return Result("PersonalWorkTasks.View");
        if(entry.Action is "SaveReportForm" or "SubmitStructuredReport" or "ExportChildReport")return await ResolveTaskReportsAsync(entry,args,actor,ct);
        if(entry.Action is "Collaboration" or "SaveWorkPreferences" or "RestoreTask" or "RestoreTaskDetail" or "UploadWorkspaceDocument" or "DownloadWorkspaceDocument" or "SetWorkspaceDocumentState")
            return await ResolveCollaborationAsync(entry,args,actor,ct);
        if(entry.Action is "Repeating" or "CopyTask" or "SaveTemplate" or "TemplateVersion" or "ArchiveTemplate" or "Schedule" or "PreviewSchedule" or "ChangeSchedule" or "SaveRecurring" or "PreviewRecurring")
            return await ResolveRepeatingAsync(entry,args,actor,ct);
        if(entry.Action is "ReassignReviewer" or "AcceptTask" or "ResendAcceptance" or "RequestOperation" or "DecideOperation" or "WithdrawOperation" or "WorkflowPeople" or "ChangeStatus")
            return await ResolveWorkTaskWorkflowAsync(entry,args,actor,ct);
        if(entry.Action is "SetDeadline" or "SaveTaskMetadata" or "DependencyTasks" or "SaveDependency" or "Edit" or "MoveSpace" or "Bulk" or "EditChecklist" or "ArchiveChecklist" or "EditComment" or "HideComment" or "ArchiveAttachment" or "MentionPeople")
            return await ResolveWorkTaskEditingAsync(entry,args,actor,ct);
        var formCreate = args.Values.OfType<WorkTaskCreateModel>().SingleOrDefault();
        var workspaceId = formCreate?.WorkspaceId ?? Number("workspaceId");
        var workspace = workspaceId.HasValue ? await WorkWorkspaceAccess.Memberships(db,employeeId)
            .Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==workspaceId,ct) : null;
        var hasWorkspace = workspace != null;
        async Task<bool> OwnGroup(int? id, bool active = true) => id is null || await db.WorkPersonalGroups.AsNoTracking()
            .AnyAsync(g=>g.Id==id && g.EmployeeId==employeeId && (!active || !g.IsArchived),ct);
        async Task<bool> SharedGroup(int? id) => id is null || hasWorkspace && await db.WorkGroups.AsNoTracking()
            .AnyAsync(g=>g.Id==id && !g.IsArchived && g.WorkspaceId==workspaceId,ct);
        async Task<bool> CanWork(int? id) => id is not null && await WorkWorkspaceAccess.Writable(db,employeeId).AnyAsync(t=>t.Id==id && t.WorkspaceId==workspaceId &&
            (t.AssignedToEmployeeId==employeeId || t.CreatedByEmployeeId==employeeId || t.Participants.Any(p=>p.EmployeeId==employeeId && p.Role==WorkTaskParticipantRole.Collaborator)),ct);
        var operation = EndpointRegistryV2.Template(entry).Operation;
        if (operation == "View")
        {
            if (!await OwnGroup(Number("groupId"))) return Deny("PersonalGroupOwnerMismatch");
            if (!workspaceId.HasValue && Arg("space")?.ToString() != "shared") return Result("PersonalWorkTasks.View");
            if (!hasWorkspace || !await SharedGroup(Number("workGroupId"))) return Deny("SharedWorkspaceMismatch");
            return Result("PersonalWorkTasks.View", "PersonalWorkTasks.SharedView");
        }
        if (operation == "Search") return Result() with { AnyPermissions=["PersonalWorkTasks.Create","PersonalWorkTasks.Edit"] };
        if (operation == "SavePreference") return Result("PersonalWorkTasks.SavePreference");
        if (operation is "GroupCreate" or "GroupEdit" or "GroupDelete" or "GroupRestore")
        {
            if (operation != "GroupCreate" && (Number("id") is not int group || !await OwnGroup(group, operation is not ("GroupDelete" or "GroupRestore"))))
                return Deny("PersonalGroupOwnerMismatch");
            return Result("PersonalWorkGroups." + (operation == "GroupCreate" ? "Create" : operation is "GroupEdit" or "GroupRestore" ? "Edit" : "Delete"));
        }
        if (operation == "SharedCreate") return Deny("LegacySharedGroupRetired");
        if (operation == "Create")
        {
            var form = args.Values.OfType<WorkTaskCreateModel>().SingleOrDefault();
            var space = form?.Space ?? Arg("space")?.ToString() ?? "personal";
            if (space is not ("personal" or "shared")) return Deny("UnknownWorkSpace");
            if (space == "shared" && (!hasWorkspace || workspace!.IsArchived ||
                !WorkWorkspaceConfigurationPolicy.Allows(workspace,employeeId,"Create"))) return Deny("SharedWorkspaceMissing");
            if ((space == "shared") != workspaceId.HasValue) return Deny("WorkspaceSourceMismatch");
            var result = space == "shared" ? Result("PersonalWorkTasks.View", "PersonalWorkTasks.SharedView", "PersonalWorkTasks.Create", "PersonalWorkTasks.SharedCreate") : Result("PersonalWorkTasks.Create");
            if (entry.Verb != "POST") return result;
            if (form is null) return new(null, "WorkTaskFormMissing", [], []);
            if (workspace != null) {
                if(form.AssignedToEmployeeId==employeeId && !WorkWorkspaceConfigurationPolicy.Allows(workspace,employeeId,"SelfAssign")) return Deny("WorkspaceSelfAssignmentDenied");
                if(form.Privacy.HasValue && !Enum.IsDefined(form.Privacy.Value)) return Deny("UnknownTaskPrivacy");
                var targetsInSpace = new[] { form.AssignedToEmployeeId, form.RequiresReview ? form.ReviewerEmployeeId ?? employeeId : employeeId }.Distinct();
                foreach(var target in targetsInSpace) if(!WorkWorkspaceAccess.IsMember(workspace,target)) return Deny("AssignmentOutsideWorkspace");
                if(form.AssignedToEmployeeId!=employeeId && !WorkWorkspaceConfigurationPolicy.Allows(workspace,employeeId,"Assign")) return Deny("WorkspaceAssignmentDenied");
            }
            if (!await OwnGroup(form.PersonalGroupId) || !await SharedGroup(form.WorkGroupId)) return Deny("WorkGroupMismatch");
            if (form.ParentTaskId.HasValue && !await CanWork(form.ParentTaskId)) return Deny("ParentTaskRelationshipMismatch");
            var targets = new[] { form.AssignedToEmployeeId, form.RequiresReview ? form.ReviewerEmployeeId ?? employeeId : employeeId }
                .Where(e => e != employeeId).Distinct().ToArray();
            var resources = await db.Employees.AsNoTracking().Where(e => targets.Contains(e.EmployeeID) && e.isActive && db.Users.Any(u=>u.EmployeeID==e.EmployeeID && u.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)))
                .Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).ToArrayAsync(ct);
            if (resources.Length != targets.Length) return Deny("AssignmentEmployeeMissing");
            return result with { Requirements = resources.Length == 0 ? [] : [new(true, "AssignmentTargets", ["WorkTasks.Assign"], resources)] };
        }
        var taskId = Number("id") ?? Number("taskId") ?? args.Values.OfType<WorkTaskStatusModel>().Select(m => (int?)m.Id).FirstOrDefault()
            ?? args.Values.OfType<WorkTaskProgressModel>().Select(m => (int?)m.Id).FirstOrDefault()
            ?? args.Values.OfType<WorkChecklistModel>().Select(m => (int?)m.TaskId).FirstOrDefault()
            ?? args.Values.OfType<WorkCommentModel>().Select(m => (int?)m.TaskId).FirstOrDefault();
        if (entry.Action == "ToggleChecklist")
            taskId = await db.WorkTaskChecklists.AsNoTracking().Where(c => c.Id == taskId && !c.IsArchived).Select(c => (int?)c.WorkTaskId).SingleOrDefaultAsync(ct);
        if (operation == "Download")
        {
            if (!long.TryParse(Arg("id")?.ToString(), out var attachmentId)) return Deny("AttachmentIdMissing");
            taskId = await db.WorkTaskAttachments.AsNoTracking().Where(a => a.Id == attachmentId && !a.IsArchived).Select(a => (int?)a.WorkTaskId).SingleOrDefaultAsync(ct);
        }
        var task = await WorkWorkspaceAccess.Readable(db,employeeId).AsNoTracking().Where(t => t.Id == taskId)
            .Select(t => new { t.CreatedByEmployeeId, t.AssignedToEmployeeId, t.ReviewerEmployeeId, t.BranchId, t.DepartmentId,
                t.Visibility, t.Status, t.RequiresReview, t.Result, t.WorkspaceId, t.RowVersion, SourceArchived = t.Workspace != null && t.Workspace.IsArchived,
                Participant = t.Participants.Any(p => p.EmployeeId == employeeId),
                Collaborator = t.Participants.Any(p => p.EmployeeId == employeeId && p.Role == WorkTaskParticipantRole.Collaborator) }).SingleOrDefaultAsync(ct);
        if (task is null) return Deny("WorkTaskNotFound");
        var creator = task.CreatedByEmployeeId == employeeId;
        var assignee = task.AssignedToEmployeeId == employeeId;
        var reviewer = task.ReviewerEmployeeId == employeeId;
        var canWork = creator || assignee || task.Collaborator;
        var relationship = creator || assignee || reviewer || task.Participant;
        var shared = task.WorkspaceId.HasValue;
        if(task.WorkspaceId.HasValue) {
            var source=await WorkWorkspaceAccess.Memberships(db,employeeId).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==task.WorkspaceId,ct);
            if(source==null || !WorkWorkspaceConfigurationPolicy.Allows(source,employeeId,operation=="Details"?"View":operation)) return Deny("WorkspaceCapabilityDenied");
        }
        if (!relationship && !shared) return Deny("WorkTaskRelationshipMismatch");
        if (entry.Verb == "POST" && operation != "GroupMove") {
            if(task.SourceArchived) return Deny("WorkspaceArchived");
            var version = Arg("rowVersion")?.ToString() ?? args.Values.OfType<WorkTaskStatusModel>().FirstOrDefault()?.RowVersion
                ?? args.Values.OfType<WorkTaskProgressModel>().FirstOrDefault()?.RowVersion ?? args.Values.OfType<WorkChecklistModel>().FirstOrDefault()?.RowVersion
                ?? args.Values.OfType<WorkCommentModel>().FirstOrDefault()?.RowVersion;
            if(version != Convert.ToBase64String(task.RowVersion)) return Deny("WorkTaskVersionConflict");
        }
        if (operation == "GroupMove")
        {
            if (!await OwnGroup(Number("groupId"))) return Deny("PersonalGroupOwnerMismatch");
            return Result("PersonalWorkGroups.Edit") with { Requirements = shared ? [Result("PersonalWorkTasks.View", "PersonalWorkTasks.SharedView")] : [Result("PersonalWorkTasks.View")] };
        }
        if (operation == "Delete" && !creator || operation is "Progress" or "SubmitResult" && !assignee ||
            operation is "Attach" or "Checklist" or "Comment" && !canWork) return Deny("WorkTaskOperationRelationshipMismatch");
        var code = "PersonalWorkTasks." + (operation == "Details" ? "View" : operation);
        return Result(code) with { Requirements = shared ? [Result("PersonalWorkTasks.View", "PersonalWorkTasks.SharedView")] : [Result("PersonalWorkTasks.View")] };
    }
}
