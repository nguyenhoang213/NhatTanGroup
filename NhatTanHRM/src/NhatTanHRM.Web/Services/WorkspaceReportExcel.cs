using ClosedXML.Excel;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;
public static class WorkspaceReportExcel
{
    public static byte[] Create(WorkspaceReportPage page)
    {
        using var book=new XLWorkbook();var f=page.Filter;
        void Header(IXLWorksheet sheet,string[] columns){for(var i=0;i<columns.Length;i++)Text(sheet.Cell(1,i+1),columns[i]);}
        void MetricSheet(string name,IEnumerable<WorkReportMetric> metrics){var ws=book.AddWorksheet(name);Header(ws,["Chỉ số","Giá trị","Đơn vị","Công thức / mẫu số"]);var row=2;foreach(var metric in metrics){Text(ws.Cell(row,1),metric.Name);Text(ws.Cell(row,2),metric.Value);Text(ws.Cell(row,3),metric.Unit);Text(ws.Cell(row++,4),metric.Help);}}
        if(f.Sheets.Contains("overview")){
            MetricSheet("Tổng quan",WorkReportMetrics.Overview(page.Summary).Concat(WorkReportMetrics.Deadlines(page.Summary)).Concat(WorkReportMetrics.Results(page.Summary)).Concat(WorkReportMetrics.Reviews(page.Reviews)).Concat(WorkReportMetrics.Quality(page.Reviews)));
        }
        foreach(var pair in page.ExportGroups){var ws=book.AddWorksheet(WorkReportAnalysisService.SheetNames[pair.Key]);Header(ws,["Đối tượng","Tổng bản ghi","Việc lá","Lá đang mở","Hoàn thành","Quá hạn","Tiến độ TB lá (%)"]);var row=2;foreach(var group in pair.Value){Text(ws.Cell(row,1),WorkspaceReportQuery.GroupName(group,pair.Key));ws.Cell(row,2).Value=group.Total;ws.Cell(row,3).Value=group.Leaves;ws.Cell(row,4).Value=group.OpenLeaves;ws.Cell(row,5).Value=group.Completed;ws.Cell(row,6).Value=group.Overdue;if(group.Progress.HasValue)ws.Cell(row,7).Value=group.Progress.Value;row++;}}
        if(f.Sheets.Contains("progress")){
            var ws=book.AddWorksheet("Tiến độ");Header(ws,["Từ (VN)","Đến (VN)","Được tạo","Hoàn thành hiện hành","Đúng hạn","Trễ hạn","Lượt có điểm","Điểm TB / 5"]);var row=2;foreach(var point in page.Timeline){Text(ws.Cell(row,1),point.From.ToString("yyyy-MM-dd"));Text(ws.Cell(row,2),point.To.ToString("yyyy-MM-dd"));ws.Cell(row,3).Value=point.Created;ws.Cell(row,4).Value=point.Completed;ws.Cell(row,5).Value=point.OnTime;ws.Cell(row,6).Value=point.Late;ws.Cell(row,7).Value=point.Rated;if(point.Rating.HasValue)ws.Cell(row,8).Value=point.Rating.Value;row++;}
        }
        if(f.Sheets.Contains("reviews")){
            MetricSheet("Nghiệm thu",WorkReportMetrics.Reviews(page.Reviews).Concat(WorkReportMetrics.Quality(page.Reviews)));
            var ws=book.Worksheet("Nghiệm thu");var row=(ws.LastRowUsed()?.RowNumber()??1)+2;Text(ws.Cell(row,1),"Phân bố điểm");
            if(page.Charts.TryGetValue("rating",out var chart))for(var i=0;i<chart.Labels.Length;i++){Text(ws.Cell(++row,1),chart.Labels[i]);ws.Cell(row,2).Value=chart.Series[0].Values[i]??0;}
        }
        void Tasks(string name,IReadOnlyList<WorkspaceReportFact> rows){var ws=book.AddWorksheet(name);Header(ws,["Mã","Công việc","Nhân viên","Chi nhánh","Phòng ban","Không gian","Nhóm","Trạng thái","Ưu tiên","Tiến độ (%)","Việc lá","Tạo (UTC)","Hoàn tất (UTC)","Hạn hoàn tất snapshot (VN)","Kết quả"]);var row=2;foreach(var t in rows){string?[] cells=[t.Code,t.Title,t.EmployeeName,t.BranchName,t.DepartmentName,t.WorkspaceName,t.GroupName,WorkTaskStatusText.Get(t.Status),WorkspaceReportQuery.PriorityName(t.Priority),null,t.Leaf?"Có":"Không",t.CreatedAtUtc.ToString("O"),t.CompletedAt?.ToString("O"),t.CompletedDueAt?.ToString("yyyy-MM-dd HH:mm:ss"),t.Result];for(var c=0;c<cells.Length;c++)if(cells[c]!=null)Text(ws.Cell(row,c+1),cells[c]);ws.Cell(row,10).Value=t.Progress;row++;}}
        if(f.Sheets.Contains("results"))Tasks("Kết quả công việc",page.CompletedTasks);
        if(f.Sheets.Contains("tasks"))Tasks("Danh sách công việc",page.Tasks);
        // Metadata is included in each selected sheet; no unselected sheet is created.
        foreach(var ws in book.Worksheets){
            var last=ws.LastRowUsed()?.RowNumber()??1;var row=last+3;
            Text(ws.Cell(row++,1),"Kỳ: "+(f.From?.ToString("yyyy-MM-dd")??"Không giới hạn")+" → "+(f.To?.ToString("yyyy-MM-dd")??"Không giới hạn"));
            Text(ws.Cell(row++,1),"Cơ sở ngày: "+f.DateBasis+"; phạm vi: "+f.Mode+"; thời điểm xuất UTC: "+DateTime.UtcNow.ToString("O"));
            Text(ws.Cell(row++,1),"Bộ lọc: "+System.Text.Json.JsonSerializer.Serialize(f,WorkAnalyticsLinks.Json));
            Text(ws.Cell(row++,1),"Việc lá xác định trong nguồn được phép xem trước bộ lọc. Lượt nghiệm thu khác số công việc duy nhất. Điểm chỉ lấy lượt chấp nhận hợp lệ 1–5.");
            Text(ws.Cell(row,1),"Không dựng trạng thái lịch sử từ trạng thái hiện tại. Thời gian lịch không phải giờ công, KPI hay căn cứ tính lương. Lịch sử không đủ để xác định tỷ lệ chấp nhận ngay lần đầu.");
            ws.SheetView.FreezeRows(1);ws.Row(1).Style.Font.Bold=true;ws.Row(1).Style.Font.FontColor=XLColor.White;ws.Row(1).Style.Fill.BackgroundColor=XLColor.FromHtml("#dc2626");ws.Columns().Width=23;ws.Column(1).Width=40;ws.Column(2).Width=45;ws.Range(1,1,Math.Max(1,last),ws.LastColumnUsed()!.ColumnNumber()).SetAutoFilter();
        }
        using var output=new MemoryStream();book.SaveAs(output);return output.ToArray();
    }
    // Text cells never become formulas, hyperlinks or external workbook references.
    public static void Text(IXLCell cell,string? value)=>cell.Value=(value??"").Length>32767?(value??"")[..32767]:value??"";
    public static byte[] Create(WorkspaceReportFilter f,WorkspaceReportSummary s,WorkspaceReviewSummary r,IReadOnlyList<WorkspaceReportGroup> groups,IReadOnlyList<WorkspaceReportFact> rows)
    {
        using var book=new XLWorkbook();var info=book.AddWorksheet("Tổng quan");
        var lines=new[]{("Phạm vi",f.Mode),("Cơ sở ngày",f.DateBasis),("Từ ngày",f.From?.ToString("yyyy-MM-dd")??"Không giới hạn"),("Đến ngày",f.To?.ToString("yyyy-MM-dd")??"Không giới hạn"),
            ("Mốc UTC",f.AsOf?.ToString("O")??""),("Tập danh sách",f.Metric),("Nhân viên",f.EmployeeId?.ToString()??"Tất cả"),("Không gian",f.WorkspaceId?.ToString()??"Tất cả"),("Nhóm",f.GroupId?.ToString()??"Tất cả"),
            ("Trạng thái",f.Status.HasValue?WorkTaskStatusText.Get(f.Status.Value):"Tất cả"),("Ưu tiên",f.Priority.HasValue?WorkspaceReportQuery.PriorityName(f.Priority.Value):"Tất cả"),("Chỉ việc lá",f.LeavesOnly?"Có":"Không"),
            ("Tổng bản ghi",s.Total.ToString()),("Việc lá",s.Leaves.ToString()),("Khối lượng đang mở",s.OpenLeaves.ToString()),("Tiến độ TB việc lá",s.AverageProgress?.ToString("0.##")??"Không có mẫu"),
            ("Hoàn thành",s.Completed.ToString()),("Sắp hạn trong 7 ngày",s.DueSoon.ToString()),("Quá hạn",s.Overdue.ToString()),("Hoàn thành đúng hạn",s.OnTime.ToString()),("Hoàn thành trễ",s.Late.ToString()),("Thiếu dữ liệu hạn hoàn tất",s.UnknownDeadline.ToString()),
            ("Thời gian lịch TB (phút)",s.AverageMinutes?.ToString("0.##")??"Không có mẫu"),("Số mẫu thời gian (việc lá)",s.DurationSamples.ToString()),("Hoàn thành có kết quả",s.WithResult.ToString()),
            ("Lượt gửi nghiệm thu",r.Submitted.ToString()),("Lượt chấp nhận",r.Accepted.ToString()),("Lượt trả lại",r.Reworked.ToString()),("Lượt đang chờ",r.Pending.ToString()),("Điểm TB (1–5)",r.AverageRating?.ToString("0.##")??"Không có mẫu"),("Lượt có điểm hợp lệ",r.Rated.ToString()),
            ("Công thức","Mỗi task một lần. Khối lượng/tiến độ/thời gian theo lá được phép xem. Đúng hạn dùng CompletedDueAt; mở lại bỏ completion hiện hành. Thời gian lịch tạo→hoàn tất, không phải giờ công/KPI."),
            ("Nghiệm thu","Mọi lượt của task trong tập lọc, không lọc riêng ngày quyết định. Drilldown là task duy nhất nên có thể ít hơn số lượt.")};
        for(var i=0;i<lines.Length;i++){Text(info.Cell(i+1,1),lines[i].Item1);Text(info.Cell(i+1,2),lines[i].Item2);}
        var sheet=book.AddWorksheet("Tổng hợp");string[] headers=["Đối tượng","Tổng bản ghi","Việc lá","Lá đang mở","Hoàn thành","Quá hạn","Tiến độ TB lá (%)"];
        for(var c=0;c<headers.Length;c++)Text(sheet.Cell(1,c+1),headers[c]);
        for(var i=0;i<groups.Count;i++){var g=groups[i];var row=i+2;Text(sheet.Cell(row,1),WorkspaceReportQuery.GroupName(g,f.Dimension));sheet.Cell(row,2).Value=g.Total;sheet.Cell(row,3).Value=g.Leaves;sheet.Cell(row,4).Value=g.OpenLeaves;sheet.Cell(row,5).Value=g.Completed;sheet.Cell(row,6).Value=g.Overdue;if(g.Progress.HasValue)sheet.Cell(row,7).Value=g.Progress.Value;}
        var tasks=book.AddWorksheet("Công việc");string[] columns=["Mã","Tên công việc","Nhân viên","Không gian","Nhóm nguồn","Trạng thái","Ưu tiên","Tiến độ (%)","Việc lá","Tạo (UTC)","Hạn (VN)","Hoàn tất (UTC)","Hạn lúc hoàn tất (VN)","Đúng hạn","Thời gian lịch (phút)","Kết quả"];
        for(var c=0;c<columns.Length;c++)Text(tasks.Cell(1,c+1),columns[c]);
        for(var i=0;i<rows.Count;i++){
            var t=rows[i];var row=i+2;
            string?[] values=[t.Code,t.Title,t.EmployeeName,t.WorkspaceName,t.GroupName,WorkTaskStatusText.Get(t.Status),WorkspaceReportQuery.PriorityName(t.Priority),null,t.Leaf?"Có":"Không",t.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm:ss"),t.DueAt?.ToString("yyyy-MM-dd HH:mm:ss"),t.CompletedAt?.ToString("yyyy-MM-dd HH:mm:ss"),t.CompletedDueAt?.ToString("yyyy-MM-dd HH:mm:ss"),t.Status!=WorkTaskStatus.Completed?"Chưa hoàn tất":t.OnTime?"Đúng hạn":t.Late?"Trễ":"Thiếu dữ liệu",null,t.Result];
            for(var c=0;c<values.Length;c++)if(values[c]!=null)Text(tasks.Cell(row,c+1),values[c]);
            tasks.Cell(row,8).Value=t.Progress;if(t.DurationMinutes.HasValue)tasks.Cell(row,15).Value=t.DurationMinutes.Value;
        }
        foreach(var ws in book.Worksheets){ws.SheetView.FreezeRows(1);ws.Row(1).Style.Font.Bold=true;ws.Columns().Width=22;ws.Column(2).Width=45;ws.RangeUsed()?.SetAutoFilter();}
        using var output=new MemoryStream();book.SaveAs(output);return output.ToArray();
    }
}
