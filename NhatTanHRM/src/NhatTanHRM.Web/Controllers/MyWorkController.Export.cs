using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private bool _exportWorkList;
    private bool _exportResolvedFilters;

    // Re-enter the one list pipeline before paging; no second filter implementation.
    [HttpGet]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Export(string tab="all",string view="list",string? keyword=null,
        WorkTaskStatus? status=null,WorkTaskPriority? priority=null,int? groupId=null,int? workGroupId=null,string space="personal",
        string? assignee=null,DateOnly? due=null,int? departmentId=null,string sort="due",DateOnly? date=null,string calendarMode="month",int page=1,
        int? workspaceId=null,int? sourceWorkspaceId=null,bool archivedSpaces=false,int? labelId=null,int? customStatusId=null,int? fieldId=null,string? fieldValue=null,
        string kanbanGroup="status",string calendarBasis="due",bool noDeadline=false,string? creator=null,DateOnly? fromDate=null,DateOnly? toDate=null,string? datePreset=null,bool resolved=false,CancellationToken ct=default)
    {
        _exportWorkList=true;_exportResolvedFilters=resolved;
        return await Index(tab,view,keyword,status,priority,groupId,workGroupId,space,assignee,due,departmentId,sort,date,calendarMode,page,workspaceId,sourceWorkspaceId,archivedSpaces,labelId,customStatusId,fieldId,fieldValue,kanbanGroup,calendarBasis,noDeadline,creator,fromDate,toDate,datePreset,ct);
    }
    private async Task<IActionResult> ExportList(IQueryable<WorkTask> filtered,IQueryable<WorkTask> allowed,int actor,string source,string filters,CancellationToken ct)
    {
        if(!await HasPersonalPermission("PersonalWorkTasks.Export",actor,ct))return Forbid();
        var exportable=WorkspaceReportQuery.Authorized(db,actor,await HasPersonalPermission("WorkTasks.SharedView",actor,ct),true).Select(t=>t.Id);
        if(await filtered.AnyAsync(t=>!exportable.Contains(t.Id),ct))return Forbid();
        // Maintain the ordering of the actual list, including its stable ID tie-breaker.
        var orderedIds=await filtered.Select(t=>t.Id).Take(10001).ToListAsync(ct);
        if(orderedIds.Count>10000)return BadRequest("Có hơn 10.000 công việc phù hợp. Thu hẹp bộ lọc để xuất đầy đủ; không xuất file bị cắt bớt.");
        var facts=WorkspaceReportQuery.Facts(allowed.Where(t=>exportable.Contains(t.Id)),new(){AsOf=DateTime.UtcNow}).Where(t=>orderedIds.Contains(t.Id));
        var rows=orderedIds.Count==0?[]:await facts.ToListAsync(ct);
        if(rows.Count!=orderedIds.Count)return Conflict("Dữ liệu hoặc quyền xuất đã thay đổi. Làm mới bảng rồi xuất lại.");
        var positions=orderedIds.Select((id,index)=>(id,index)).ToDictionary(p=>p.id,p=>p.index);rows=rows.OrderBy(t=>positions[t.Id]).ToList();
        var spaces=rows.Where(t=>t.WorkspaceId.HasValue).Select(t=>t.WorkspaceId!.Value).Distinct().ToArray();
        var statuses=await db.WorkWorkspaceStatuses.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
        var priorities=await db.WorkWorkspacePriorities.AsNoTracking().Where(p=>spaces.Contains(p.WorkspaceId)).ToListAsync(ct);
        var submissions=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>orderedIds.Contains(s.WorkTaskId) &&
            s.Id==db.WorkTaskReportSubmissions.Where(r=>r.WorkTaskId==s.WorkTaskId).Max(r=>r.Id)).ToListAsync(ct);
        var submitterIds=submissions.Select(s=>s.SubmittedByEmployeeId).Distinct().ToArray();
        var submitters=await db.Employees.AsNoTracking().Where(e=>submitterIds.Contains(e.EmployeeID)).ToDictionaryAsync(e=>e.EmployeeID,e=>e.LastName+" "+e.FirstName,ct);
        var reportData=new Dictionary<int,WorkTaskListExcel.Report>();
        var canCalculate=await HasPersonalPermission("PersonalWorkTasks.Report",actor,ct);
        try {
        foreach(var submission in submissions){
            var fields=WorkTaskReportService.Read(submission.SchemaJson);
            var calculated=canCalculate?await WorkReportCalculation.Calculate(db,submission.WorkTaskId,allowed.Where(t=>exportable.Contains(t.Id)),fields,ct):new Dictionary<string,string?>();
            reportData[submission.WorkTaskId]=new(submission,submitters.GetValueOrDefault(submission.SubmittedByEmployeeId)??"",calculated);
        }
        } catch(RequestRuleException error){return BadRequest(error.Message);}
        byte[] bytes;
        try { bytes=WorkTaskListExcel.Create(rows,source,filters,statuses,priorities,reportData); }
        catch(RequestRuleException error){return BadRequest(error.Message);}
        db.AuditLogs.Add(new AuditLog{UserID=UserId,EmployeeID=actor,EntityName="WorkTaskExport",EntityID=actor.ToString(),Action="Export",Description="Xuất Excel bảng Công việc của tôi theo quyền và bộ lọc hiện hành.",NewValues=System.Text.Json.JsonSerializer.Serialize(new{Count=rows.Count,Source=source,Filters=filters}),CreatedAt=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
        return File(bytes,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Cong-viec-cua-toi.xlsx");
    }
}
