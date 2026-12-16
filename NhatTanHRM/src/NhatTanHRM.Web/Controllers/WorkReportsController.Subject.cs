using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class WorkReportsController
{
    [HttpGet]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Subject(WorkspaceReportFilter filter,string view="list",CancellationToken ct=default,string groupBy="source")
    {
        if(!ModelState.IsValid || !WorkReportSubjectGrouping.Options.ContainsKey(groupBy) || view is not ("list" or "board" or "calendar") ||
            filter.DrillDimension is not ("employee" or "workspace" or "branch" or "department" or "group"))
            return BadRequest("Đối tượng báo cáo không hợp lệ.");
        try{
            filter=WorkspaceReportQuery.Normalize(filter,DateTime.UtcNow);
            using var suspension=db.SuspendAuthorizationScopeV2();
            var source=await Source(filter,ct);if(source==null)return Forbid();
            var analysis=new WorkReportAnalysisService(db);
            var query=analysis.Query(source.Value.Allowed,filter);
            // Resolve the heading from authorized facts, never from an unrestricted employee/workspace lookup.
            var dimension=filter.DrillDimension!;
            var headings=analysis.Query(source.Value.Allowed,filter with{Status=null});
            var group=await WorkspaceReportQuery.Groups(headings,dimension).SingleOrDefaultAsync(g=>(g.Id??0)==filter.DrillId,ct);
            if(group==null)return NotFound();
            var selected=analysis.Selected(query,filter);
            var total=await selected.CountAsync(ct);
            filter=filter with{Page=Math.Clamp(filter.Page,1,Math.Max(1,(total+24)/25))};
            var facts=await selected.OrderBy(t=>t.DueAt==null).ThenBy(t=>t.DueAt).ThenBy(t=>t.Id).Skip((filter.Page-1)*25).Take(25).ToListAsync(ct);
            var ids=facts.Select(t=>t.Id).ToArray();
            var counts=await source.Value.Allowed.Where(t=>t.ParentTaskId.HasValue && ids.Contains(t.ParentTaskId.Value))
                .GroupBy(t=>t.ParentTaskId!.Value).Select(g=>new{Id=g.Key,Count=g.Count()}).ToDictionaryAsync(g=>g.Id,g=>g.Count,ct);
            var rows=facts.Select(t=>new WorkTaskListItem(t.Id,t.Code,t.Title,t.Status,t.Priority,t.Progress,t.DueAt,t.EmployeeName,t.CreatorName,
                null,t.GroupName,counts.GetValueOrDefault(t.Id),t.Overdue,t.ParentId,t.GroupId,t.CreatorId,t.EmployeeId,
                WorkspaceId:t.WorkspaceId,WorkspaceName:t.WorkspaceName,AcceptanceState:t.AcceptanceState,StartAt:t.StartAt,CustomStatusId:t.CustomStatusId,CompletedAt:t.CompletedAt)).ToList();
            var children=rows.Where(t=>t.ParentTaskId.HasValue && ids.Contains(t.ParentTaskId.Value)).GroupBy(t=>t.ParentTaskId!.Value)
                .ToDictionary(g=>g.Key,g=>(IReadOnlyList<WorkTaskListItem>)g.ToList());
            var spaces=facts.Where(t=>t.WorkspaceId.HasValue).Select(t=>t.WorkspaceId!.Value).Distinct().ToArray();
            ViewBag.FilterStatuses=await db.WorkWorkspaceStatuses.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
            ViewBag.VisiblePriorities=await db.WorkWorkspacePriorities.AsNoTracking().Where(s=>spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
            ViewData["ReportFilter"]=filter;
            ViewData["ChildrenByTask"]=children;
            return PartialView("_Subject",new WorkReportSubject{Filter=filter,Name=WorkspaceReportQuery.GroupName(group,dimension),View=view,
                GroupBy=groupBy,Total=total,Tasks=rows,Children=children,Summary=await WorkspaceReportQuery.Summary(selected).SingleOrDefaultAsync(ct)??new()});
        }catch(RequestRuleException error){return BadRequest(error.Message);}
    }
}
