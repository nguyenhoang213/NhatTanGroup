using ClosedXML.Excel;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Models;
using System.Text.Json;
using System.Globalization;
namespace NhatTanHRM.Services;

public static class WorkTaskListExcel
{
    public sealed record Report(WorkTaskReportSubmission Submission,string Submitter,IReadOnlyDictionary<string,string?> Calculated);
    public static byte[] Create(IReadOnlyList<WorkspaceReportFact> rows,string source,string filters,IReadOnlyList<WorkWorkspaceStatus>? statuses=null,IReadOnlyList<WorkWorkspacePriority>? priorities=null,IReadOnlyDictionary<int,Report>? reports=null)
    {
        using var book=new XLWorkbook();var sheet=book.AddWorksheet("Công việc của tôi");
        string[] headings=["Mã công việc","Tên công việc","Phụ trách","Người giao","Không gian nguồn","Nhóm nguồn","Trạng thái","Ưu tiên","Tiến độ (%)","Bắt đầu (VN)","Deadline (VN)","Ngày tạo (UTC)","Hoàn tất (UTC)","Kết quả"];
        for(var i=0;i<headings.Length;i++)WorkspaceReportExcel.Text(sheet.Cell(1,i+1),headings[i]);
        var row=2;foreach(var task in rows){string?[] values=[task.Code,task.Title,task.EmployeeName,task.CreatorName,task.WorkspaceName,task.GroupName,WorkTaskMetadataDisplay.Status(task.Status,task.AcceptanceState,task.CustomStatusId,statuses??[]),WorkTaskMetadataDisplay.Priority(task.Priority,task.WorkspaceId,priorities??[]),null,task.StartAt?.ToString("yyyy-MM-dd HH:mm"),task.DueAt?.ToString("yyyy-MM-dd HH:mm"),task.CreatedAtUtc.ToString("O"),task.CompletedAt?.ToString("O"),task.Result];for(var c=0;c<values.Length;c++)if(values[c]!=null)WorkspaceReportExcel.Text(sheet.Cell(row,c+1),values[c]);sheet.Cell(row,9).Value=task.Progress;row++;}
        sheet.Row(1).Style.Font.Bold=true;sheet.Row(1).Style.Font.FontColor=XLColor.White;sheet.Row(1).Style.Fill.BackgroundColor=XLColor.FromHtml("#dc2626");sheet.SheetView.FreezeRows(1);sheet.Columns().Width=23;sheet.Column(2).Width=50;sheet.Range(1,1,Math.Max(1,row-1),headings.Length).SetAutoFilter();
        var info=book.AddWorksheet("Bộ lọc");WorkspaceReportExcel.Text(info.Cell(1,1),"Nguồn");WorkspaceReportExcel.Text(info.Cell(1,2),source);WorkspaceReportExcel.Text(info.Cell(2,1),"Bộ lọc đã áp dụng");WorkspaceReportExcel.Text(info.Cell(2,2),filters);WorkspaceReportExcel.Text(info.Cell(3,1),"Thời điểm xuất UTC");WorkspaceReportExcel.Text(info.Cell(3,2),DateTime.UtcNow.ToString("O"));info.Cell(4,1).Value="Số công việc";info.Cell(4,2).Value=rows.Count;WorkspaceReportExcel.Text(info.Cell(5,1),"Phạm vi");WorkspaceReportExcel.Text(info.Cell(5,2),"Toàn bộ công việc phù hợp bộ lọc và có quyền xuất, không chỉ trang đang xem. Quy tắc ngày dùng chung với bảng Công việc của tôi. Không cập nhật trạng thái công việc khi xuất.");info.Column(1).Width=28;info.Column(2).Width=110;info.Column(2).Style.Alignment.WrapText=true;
        var reportSheet=book.AddWorksheet("Báo cáo công việc");
        string[] reportHeadings=["Mã công việc","Tên công việc","Phiên bản biểu mẫu","Trường báo cáo","Đơn vị","Nội dung báo cáo","Người nộp","Thời gian nộp (VN)"];
        for(var c=0;c<reportHeadings.Length;c++)WorkspaceReportExcel.Text(reportSheet.Cell(1,c+1),reportHeadings[c]);
        var reportRow=2;
        foreach(var task in rows){
            var report=reports?.GetValueOrDefault(task.Id);
            if(report==null){WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,1),task.Code);WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,2),task.Title);reportSheet.Cell(reportRow++,6).Value="Chưa nộp báo cáo";continue;}
            var values=JsonSerializer.Deserialize<Dictionary<string,string?>>(report.Submission.ValuesJson)??[];
            foreach(var field in WorkTaskReportService.Read(report.Submission.SchemaJson).OrderBy(f=>f.Order)){
                if(reportRow>1048576)throw new RequestRuleException("Báo cáo vượt giới hạn dòng Excel. Hãy thu hẹp bộ lọc công việc.");
                WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,1),task.Code);WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,2),task.Title);
                reportSheet.Cell(reportRow,3).Value=report.Submission.SchemaVersion;
                WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,4),field.Name);WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,5),field.Unit);
                // Never export a stored aggregate that could contain a now-inaccessible source.
                var value=field.InputSource==WorkReportInputSource.Aggregate?report.Calculated.GetValueOrDefault(field.Key):values.GetValueOrDefault(field.Key);
                if(WorkTaskReportService.Numeric(field.Type) && decimal.TryParse(value,NumberStyles.Number,CultureInfo.InvariantCulture,out var number))reportSheet.Cell(reportRow,6).Value=number;
                else WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,6),field.Type==WorkReportFieldType.File && !string.IsNullOrEmpty(value)?"Tệp đính kèm":field.Type==WorkReportFieldType.Boolean?value=="true"?"Có":value=="false"?"Không":value:value);
                WorkspaceReportExcel.Text(reportSheet.Cell(reportRow,7),report.Submitter);
                reportSheet.Cell(reportRow,8).Value=report.Submission.SubmittedAtUtc.AddHours(7).ToString("yyyy-MM-dd HH:mm");reportRow++;
            }
        }
        reportSheet.Row(1).Style.Font.Bold=true;reportSheet.Row(1).Style.Fill.BackgroundColor=XLColor.FromHtml("#dc2626");reportSheet.Row(1).Style.Font.FontColor=XLColor.White;
        reportSheet.SheetView.FreezeRows(1);reportSheet.Columns().Width=25;reportSheet.Column(2).Width=50;reportSheet.Column(6).Width=70;reportSheet.Column(6).Style.Alignment.WrapText=true;
        reportSheet.Range(1,1,Math.Max(1,reportRow-1),reportHeadings.Length).SetAutoFilter();
        using var output=new MemoryStream();book.SaveAs(output);return output.ToArray();
    }
}
