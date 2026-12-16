using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private async Task<IActionResult> RenderObservedDetails(int id, CancellationToken ct)
    {
        // Every related task uses the caller's authorized source. Report observation
        // may include private work, and never invents an employee or grants task mutations.
        var readable = _managedReadable ?? WorkTaskAnalyticsQuery.Allowed(db, _managedScope!);
        var task = await readable.Include(t => t.AssignedToEmployee).Include(t => t.CreatedByEmployee)
            .Include(t => t.Checklists.Where(c => !c.IsArchived))
            .Include(t => t.Comments.Where(c => !c.IsHidden)).ThenInclude(c => c.Employee)
            .Include(t => t.Attachments.Where(a => !a.IsArchived)).ThenInclude(a => a.UploadedByEmployee)
            .AsSplitQuery().SingleOrDefaultAsync(t => t.Id == id, ct);
        if (task == null) return NotFound();
        task.ProgressLogs = await db.WorkTaskProgressLogs.AsNoTracking().Where(l => l.WorkTaskId == id)
            .Include(l => l.Employee).OrderByDescending(l => l.CreatedAtUtc).ToListAsync(ct);
        var descendantIds = WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t => !t.IsArchived), id);
        var children = await readable.Where(t => descendantIds.Contains(t.Id) && t.Id != id)
            .Include(t => t.AssignedToEmployee).Include(t => t.CreatedByEmployee).ToListAsync(ct);
        var byParent = children.ToLookup(t => t.ParentTaskId);
        var visited = new HashSet<int> { id };
        void Attach(WorkTask parent)
        {
            parent.Children = byParent[parent.Id].Where(t => visited.Add(t.Id)).ToList();
            foreach (var child in parent.Children) Attach(child);
        }
        Attach(task);
        ViewBag.ManagedDetailController = _managedDetailController;
        ViewBag.SystemWorkObserver = !_reportObservation;
        ViewBag.ReportReadOnly = _reportObservation;
        ViewBag.ReviewerName = await db.Employees.AsNoTracking().Where(e => e.EmployeeID == task.ReviewerEmployeeId)
            .Select(e => e.LastName + " " + e.FirstName).SingleOrDefaultAsync(ct);
        ViewBag.MetadataCatalog = task.WorkspaceId is int ws ? await WorkTaskMetadataService.Catalog(db, ws, ct) : new WorkMetadataCatalog();
        ViewBag.MetadataValues = await db.WorkTaskFieldValues.AsNoTracking().Where(v => v.WorkTaskId == id).ToListAsync(ct);
        ViewBag.TaskLabelIds = await db.WorkTaskLabels.Where(l => l.WorkTaskId == id).Select(l => l.LabelId).ToListAsync(ct);
        var predecessors = db.WorkTaskDependencies.Where(d => d.SuccessorId == id).Select(d => d.PredecessorId);
        var successors = db.WorkTaskDependencies.Where(d => d.PredecessorId == id).Select(d => d.SuccessorId);
        ViewBag.Dependencies = await readable.Where(t => predecessors.Contains(t.Id) || successors.Contains(t.Id))
            .Select(t => new WorkDependencyItem(t.Id, t.Title, t.Status, Convert.ToBase64String(t.RowVersion), predecessors.Contains(t.Id))).ToListAsync(ct);
        // Public observation exposes only manual values. Management reports also
        // calculate aggregate fields, using exactly the report's authorized source.
        task.History = [];
        ViewBag.WorkflowCapabilities = new HashSet<string>();
        var report = new WorkReportDetail();
        var schema = await db.WorkTaskReportSchemas.AsNoTracking().SingleOrDefaultAsync(s => s.WorkTaskId == id, ct);
        if (schema != null)
        {
            report.Fields = WorkTaskReportService.Read(schema.SchemaJson).Where(f => _reportObservation || f.InputSource != WorkReportInputSource.Aggregate).ToList();
            report.SchemaVersion = schema.Version;
            var values = await db.WorkTaskReportSubmissions.AsNoTracking().Where(s => s.WorkTaskId == id && s.SchemaVersion == schema.Version)
                .OrderByDescending(s => s.Id).Select(s => s.ValuesJson).FirstOrDefaultAsync(ct);
            var submitted = values == null ? new Dictionary<string, string?>() : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string?>>(values) ?? [];
            report.Values = report.Fields.ToDictionary(f => f.Key, f => submitted.GetValueOrDefault(f.Key));
            if(_reportObservation)foreach(var value in await WorkReportCalculation.Calculate(db,id,readable,report.Fields,ct))report.Values[value.Key]=value.Value;
        }
        ViewBag.WorkReport = report;
        return PartialView("/Views/MyWork/Details.cshtml", task);
    }
    private PermissionScopeSnapshot? _managedScope;
    private bool _reportObservation;
    [NonAction]
    public Task<IActionResult> ReportObservationDetails(int id,IQueryable<WorkTask> readable,CancellationToken ct)
    {
        _reportObservation=true;_managedReadable=readable;_managedDetailController="WorkReports";return RenderObservedDetails(id,ct);
    }
    [NonAction]
    public Task<IActionResult> SystemAssignmentDetails(int id,IQueryable<WorkTask> readable,CancellationToken ct)
    {
        _managedReadable=readable;_managedDetailController="SystemWork";return RenderObservedDetails(id,ct);
    }
    private IQueryable<WorkTask>? _managedReadable;
    private string _managedDetailController="WorkManagement";
    [NonAction]
    public Task<IActionResult> ManagedReportDetails(int id,PermissionScopeSnapshot scope,IQueryable<WorkTask> readable,CancellationToken ct)
    {
        _managedScope=scope;_managedReadable=readable;_managedDetailController="WorkReports";return RenderDetails(id,ct);
    }
    private PermissionScopeSnapshot? _managedArchiveScope;
    private IQueryable<WorkTask> DetailReadable(int actor)=>_managedReadable??(_managedScope==null?WorkWorkspaceAccess.Readable(db,actor):
        WorkTaskAnalyticsQuery.Allowed(db,_managedScope,_managedArchiveScope!=null,_managedArchiveScope));
    [NonAction]
    public Task<IActionResult> ManagedDetails(int id,PermissionScopeSnapshot scope,CancellationToken ct,PermissionScopeSnapshot? archives=null)
    {
        _managedScope=scope;
        _managedArchiveScope=archives;
        return RenderDetails(id,ct);
    }
    private async Task ManagedDetailCapabilities(WorkTask task,int actor,CancellationToken ct)
    {
        if(_managedScope==null)return;
        ViewBag.ManagedDetailController=_managedDetailController;
        var personal=!task.IsArchived && await HasPersonalPermission("PersonalWorkTasks.View",actor,ct) &&
            (task.WorkspaceId==null || await HasPersonalPermission("PersonalWorkTasks.SharedView",actor,ct));
        if(personal){
            if(!await HasPersonalPermission("PersonalWorkTasks.Progress",actor,ct)){ViewBag.CanAct=false;ViewBag.CanCancel=false;}
            if(!await HasPersonalPermission("PersonalWorkTasks.Delete",actor,ct))ViewBag.CanDelete=false;
            return;
        }
        foreach(var flag in new[]{"CanAct","CanCancel","CanDelete","CanAttach","CanDownload","CanCopyTask","CanEditTask","CanMoveTaskSpace","CanMoveTaskGroup","CanChecklist","CanComment","CanProgress","CanReview","CanGroup","CanCreateChild","CanAcceptTask","CanResendAcceptance","CanWorkflowCancel","CanReassignReviewer","CanUseLibrary","CanManageLibrary","CanExportStructuredReport","ChildCanProgress","ChildCanReview"})ViewData[flag]=false;
        ViewBag.WorkflowCapabilities=new HashSet<string>();
        if(ViewBag.WorkReport is WorkReportDetail report){report.CanManage=false;report.CanSubmit=false;report.CanAggregate=false;}
    }
}
