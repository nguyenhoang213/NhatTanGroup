using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
public sealed partial class MyWorkController
{
    private async Task StructuredReportDetails(WorkTask task,int actor,CancellationToken ct)
    {
        var descendantIds=WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t=>!t.IsArchived),task.Id);
        var visibleChildren=DetailReadable(actor).Where(t=>descendantIds.Contains(t.Id)).Select(t=>t.Id);
        ViewBag.ChildReportStates=await db.WorkTaskReportSchemas.AsNoTracking().Where(s=>visibleChildren.Contains(s.WorkTaskId)).Select(s=>new{s.WorkTaskId,Submitted=db.WorkTaskReportSubmissions.Any(r=>r.WorkTaskId==s.WorkTaskId && r.SchemaVersion==s.Version)}).ToDictionaryAsync(s=>s.WorkTaskId,s=>s.Submitted?"Đã nộp báo cáo":"Chưa nộp báo cáo",ct);
        ViewBag.CanUseLibrary=await HasPersonalPermission("PersonalWorkTasks.UseTemplates",actor,ct);
        ViewBag.CanManageLibrary=await HasPersonalPermission("PersonalWorkTasks.ManageTemplates",actor,ct);
        var schema=await db.WorkTaskReportSchemas.AsNoTracking().SingleOrDefaultAsync(s=>s.WorkTaskId==task.Id,ct);
        var source=await GetWorkspace(actor,task.WorkspaceId,ct);
        var report=new WorkReportDetail {
            CanManage=task.CreatedByEmployeeId==actor && !task.IsArchived && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview) && await HasPersonalPermission("PersonalWorkTasks.ManageReportForms",actor,ct) && (source==null || WorkWorkspaceConfigurationPolicy.Allows(source,actor,"ReportForm")),
            CanSubmit=task.AssignedToEmployeeId==actor && task.Status==WorkTaskStatus.InProgress && (task.AcceptanceState is WorkAcceptanceState.Accepted or WorkAcceptanceState.NotRequired) && await HasPersonalPermission("PersonalWorkTasks.SubmitResult",actor,ct),
            CanAggregate=await HasPersonalPermission("PersonalWorkTasks.Report",actor,ct) && (source==null || WorkWorkspaceConfigurationPolicy.Allows(source,actor,"Report"))
        };
        if(source?.IsArchived==true){report.CanManage=false;report.CanSubmit=false;}
        if(schema!=null){
            report.Fields=WorkTaskReportService.Read(schema.SchemaJson);report.SchemaVersion=schema.Version;
            var latest=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>s.WorkTaskId==task.Id && s.SchemaVersion==schema.Version).OrderByDescending(s=>s.Id).FirstOrDefaultAsync(ct);
            if(latest!=null)report.Values=JsonSerializer.Deserialize<Dictionary<string,string?>>(latest.ValuesJson)??[];
            report.History=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>s.WorkTaskId==task.Id).OrderByDescending(s=>s.Id).Take(50).ToListAsync(ct);
            if(report.CanSubmit){
                var lastSubmitted=latest?.SubmittedAtUtc??DateTime.MinValue;
                var draft=await db.WorkTaskHistories.AsNoTracking().Where(h=>h.WorkTaskId==task.Id && h.ActorEmployeeId==actor && h.Action=="StructuredReportDraft" && h.CreatedAtUtc>lastSubmitted).OrderByDescending(h=>h.Id).Select(h=>h.AfterJson).FirstOrDefaultAsync(ct);
                if(draft!=null){using var parsed=JsonDocument.Parse(draft);if(parsed.RootElement.GetProperty("SchemaVersion").GetInt32()==schema.Version)report.Values=JsonSerializer.Deserialize<Dictionary<string,string?>>(parsed.RootElement.GetProperty("Values").GetRawText())??[];}
            }
            foreach(var field in report.Fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate))report.Values.Remove(field.Key);
            if(report.CanAggregate)foreach(var value in await WorkReportCalculation.Calculate(db,task.Id,actor,report.Fields,ct))report.Values[value.Key]=value.Value;
        }
        if(report.CanAggregate && task.Children.Count>0 && _managedScope==null)report.Aggregates=await WorkTaskReportService.Aggregate(db,task,actor,ct);
        if(report.CanAggregate){
            var sourceIds=report.Fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate).SelectMany(f=>f.SourceTaskIds).Distinct().ToArray();
            var readable=DetailReadable(actor).Where(t=>sourceIds.Contains(t.Id));
            var sources=await readable.Select(t=>new{t.Id,t.Title,t.Status,Version=t.ReportSchema==null?0:t.ReportSchema.Version}).Take(500).ToListAsync(ct);
            var visibleIds=sources.Select(t=>t.Id).ToArray();
            var submissions=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>visibleIds.Contains(s.WorkTaskId)).OrderByDescending(s=>s.Id).ToListAsync(ct);
            report.Sources=sources.Select(t=>{var submission=submissions.FirstOrDefault(s=>s.WorkTaskId==t.Id && s.SchemaVersion==t.Version);return new WorkReportSourceRow(t.Id,t.Title,submission==null?"Chưa nộp":t.Status==WorkTaskStatus.Completed?"Đã nghiệm thu / hoàn thành":"Đã nộp",submission?.SubmittedAtUtc,submission==null?new Dictionary<string,string?>():ReportDisplayValues(submission));}).ToList();
            report.Received=report.Sources.Count(s=>s.SubmittedAt.HasValue);
            report.Provisional=sourceIds.Except(visibleIds).Any() || report.Sources.Any(s=>!s.SubmittedAt.HasValue) || report.Fields.Any(f=>f.InputSource==WorkReportInputSource.Aggregate && (report.Values.GetValueOrDefault(f.Key)==null || f.SourceCondition==WorkReportSourceCondition.Accepted && sources.Any(t=>f.SourceTaskIds.Contains(t.Id) && t.Status!=WorkTaskStatus.Completed)));
        }
        ViewBag.WorkReport=report;
        ViewBag.CanExportStructuredReport=report.CanAggregate && await HasPersonalPermission("PersonalWorkTasks.Export",actor,ct) && (source==null || WorkWorkspaceConfigurationPolicy.Allows(source,actor,"Export"));
    }
    private static Dictionary<string,string?> ReportDisplayValues(WorkTaskReportSubmission submission)
    {
        var raw=JsonSerializer.Deserialize<Dictionary<string,string?>>(submission.ValuesJson)??[];var result=new Dictionary<string,string?>();
        foreach(var field in WorkTaskReportService.Read(submission.SchemaJson)){
            var value=raw.GetValueOrDefault(field.Key);
            if(WorkTaskReportService.Numeric(field.Type) && decimal.TryParse(value,System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var number))value=number.ToString("#,##0.##########",System.Globalization.CultureInfo.InvariantCulture)+(field.Type==WorkReportFieldType.Percentage?"%":string.IsNullOrWhiteSpace(field.Unit)?"":" "+field.Unit);
            else if(field.Type==WorkReportFieldType.Boolean)value=value=="true"?"Có":value=="false"?"Không":value;
            else if(field.Type==WorkReportFieldType.File && value!=null)value="Tệp đính kèm";
            if(result.TryGetValue(field.Name,out var previous))result[field.Name]=previous+"; "+value;else result[field.Name]=value;
        }
        return result;
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReportForm(WorkReportFormModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Biểu mẫu không hợp lệ.");
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.ManageReportForms","ReportForm",model.RowVersion,ct);
        if(task.CreatedByEmployeeId!=actor)return Forbid();
        await WorkTaskReportService.SaveSchema(db,task,actor.Value,model,ct);
        return TaskMutationResult(task.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitStructuredReport(WorkReportSubmissionModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Dữ liệu báo cáo không hợp lệ.");
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.SubmitResult","SubmitResult",model.RowVersion,ct);
        if(task.AssignedToEmployeeId!=actor || task.Status!=WorkTaskStatus.InProgress)return Forbid();
        WorkTaskWorkflowPolicy.Accepted(task);await Editor(actor.Value).NoOpenRequests(task.Id,ct);
        var schema=await db.WorkTaskReportSchemas.SingleOrDefaultAsync(s=>s.WorkTaskId==task.Id,ct);
        if(schema==null || schema.Version!=model.SchemaVersion)return Conflict("Biểu mẫu đã thay đổi. Hãy tải lại và đối chiếu dữ liệu.");
        var fields=WorkTaskReportService.Read(schema.SchemaJson);
        if(fields.Any(f=>f.Type==WorkReportFieldType.File && model.Values.Any(v=>v.Key==f.Key && !string.IsNullOrWhiteSpace(v.Value))) && !await HasPersonalPermission("PersonalWorkTasks.Attach",actor.Value,ct))return Forbid();
        var validationFields=model.IsDraft?fields.Select(f=>{var copy=JsonSerializer.Deserialize<WorkReportField>(JsonSerializer.Serialize(f))!;copy.Required=false;return copy;}).ToList():fields;
        var values=await WorkTaskReportService.Values(db,task.Id,validationFields,model.Values,ct);
        if(model.IsDraft){
            Editor(actor.Value).History(task,"StructuredReportDraft",null,new{SchemaVersion=schema.Version,Values=values});task.UpdatedAtUtc=DateTime.UtcNow;
            await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
        }
        foreach(var calculated in await WorkReportCalculation.Calculate(db,task.Id,actor.Value,fields,ct)){if(calculated.Value==null && fields.Single(f=>f.Key==calculated.Key).Required)return BadRequest("Nguồn tổng hợp chưa đủ dữ liệu.");values[calculated.Key]=calculated.Value;}
        db.WorkTaskReportSubmissions.Add(new(){WorkTaskId=task.Id,SchemaVersion=schema.Version,SchemaJson=schema.SchemaJson,ValuesJson=JsonSerializer.Serialize(values),SubmittedByEmployeeId=actor.Value});
        task.UpdatedAtUtc=DateTime.UtcNow;
        Editor(actor.Value).History(task,"StructuredReportSubmitted",null,new{schema.Version,Values=values});
        await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpGet]
    public async Task<IActionResult> ExportChildReport(int taskId,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        var task=await Editor(actor.Value).Load(taskId,"PersonalWorkTasks.Report","Report",null,ct,write:false);
        await Editor(actor.Value).Require("PersonalWorkTasks.Export",ct);
        var source=await GetWorkspace(actor.Value,task.WorkspaceId,ct);
        if(source!=null && !WorkWorkspaceConfigurationPolicy.Allows(source,actor.Value,"Export"))return Forbid();
        var rows=await WorkTaskReportService.Aggregate(db,task,actor.Value,ct);
        using var book=new XLWorkbook();var sheet=book.AddWorksheet("Tong hop");
        var headings=new[]{"Trường báo cáo","Phép tổng hợp","Giá trị","Đơn vị","Số báo cáo hợp lệ"};
        for(var c=0;c<headings.Length;c++)sheet.Cell(1,c+1).Value=headings[c];
        for(var i=0;i<rows.Count;i++){var r=rows[i];sheet.Cell(i+2,1).Value=r.Name;sheet.Cell(i+2,2).Value=WorkTaskReportService.AggregateName(r.Operation);if(r.Value.HasValue)sheet.Cell(i+2,3).Value=r.Value.Value;sheet.Cell(i+2,4).Value=r.Unit??"";sheet.Cell(i+2,5).Value=r.Samples;}
        sheet.Row(1).Style.Font.Bold=true;sheet.Columns().AdjustToContents(8,55);
        using var stream=new MemoryStream();book.SaveAs(stream);Response.Headers.CacheControl="no-store";
        return File(stream.ToArray(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Tong-hop-cong-viec-con.xlsx");
    }
}
