using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services;

public sealed record WorkReportMetric(string Code,string Name,string Value,string Help,string Unit="");
public static class WorkReportMetrics
{
    public static IReadOnlyList<WorkReportMetric> Overview(WorkspaceReportSummary s)=>[
        new("all","Tổng công việc",s.Total.ToString(),"Mỗi công việc phù hợp bộ lọc tính một lần, gồm cha và con."),
        new("leaves","Công việc lá",s.Leaves.ToString(),"Không có con trong nguồn được phép xem, xác định trước mọi bộ lọc báo cáo."),
        new("openLeaves","Việc lá đang mở",s.OpenLeaves.ToString(),"Việc lá không ở trạng thái Hoàn thành hoặc Đã hủy."),
        new("completed","Hoàn thành",s.Completed.ToString(),"Theo trạng thái nghiệp vụ hiện tại. Tiến độ 100% chưa đồng nghĩa hoàn thành."),
        new("overdue","Quá hạn",s.Overdue.ToString(),"Deadline nhỏ hơn mốc hiện tại giờ Việt Nam, loại Hoàn thành/Đã hủy và không deadline."),
        new("leaves","Tiến độ TB việc lá",s.AverageProgress?.ToString("0.#")??"—","Trung bình số học tiến độ của việc lá trong tập lọc, không cộng tiến độ cha.","%")];
    public static IReadOnlyList<WorkReportMetric> Deadlines(WorkspaceReportSummary s)=>[
        new("dueSoon","Đến hạn trong 7 ngày",s.DueSoon.ToString(),"Deadline từ mốc hiện tại đến hết 7 ngày sau, gồm hai đầu; loại Hoàn thành/Đã hủy."),
        new("onTime","Hoàn thành đúng hạn",s.OnTime.ToString(),"Hoàn thành có CompletedAt và CompletedDueAt; CompletedAt đổi từ UTC sang VN không sau hạn snapshot."),
        new("late","Hoàn thành trễ",s.Late.ToString(),"Hoàn thành có hai mốc hợp lệ; CompletedAt (VN) sau CompletedDueAt."),
        new("unknown","Thiếu dữ liệu hạn hoàn tất",s.UnknownDeadline.ToString(),"Hoàn thành không xác định được đúng/trễ. Không dùng deadline hiện tại thay snapshot bị thiếu."),
        new("duration","Thời gian lịch TB",s.AverageMinutes.HasValue?(s.AverageMinutes.Value/60).ToString("0.##"):"—","Trung bình DATEDIFF(minute, CreatedAtUtc, CompletedAt) trên việc lá hoàn thành, có mốc hợp lệ và thời gian không âm. Không phải giờ công.","giờ"),
        new("duration","Số mẫu thời gian",s.DurationSamples.ToString(),"Số việc lá có thời gian lịch hợp lệ; mẫu số của trung bình thời gian.")];
    public static IReadOnlyList<WorkReportMetric> Results(WorkspaceReportSummary s)=>[
        new("completed","Công việc hoàn thành",s.Completed.ToString(),"Công việc ở trạng thái Hoàn thành trong tập lọc."),
        new("result","Hoàn thành có kết quả",s.WithResult.ToString(),"Giữ quy tắc cũ: Result khác null và khác chuỗi rỗng; không tự đổi quy tắc whitespace."),
        new("noResult","Hoàn thành chưa có kết quả",(s.Completed-s.WithResult).ToString(),"Công việc hoàn thành có Result null hoặc chuỗi rỗng; kết quả không tự trở thành bắt buộc."),
        new("result","Tỷ lệ có kết quả",s.Completed==0?"—":(100m*s.WithResult/s.Completed).ToString("0.#"),"Số hoàn thành có kết quả / Số hoàn thành; không có mẫu thì không tính.","%")];
    public static IReadOnlyList<WorkReportMetric> Reviews(WorkspaceReviewSummary r)=>[
        new("reviewed","Lượt gửi nghiệm thu",r.Submitted.ToString(),"Tất cả WorkTaskReviews của các công việc phù hợp bộ lọc; không lọc riêng ngày quyết định."),
        new("accepted","Lượt chấp nhận",r.Accepted.ToString(),"Accepted=true và ReviewedAtUtc khác null."),
        new("reworked","Lượt trả lại",r.Reworked.ToString(),"Accepted=false và ReviewedAtUtc khác null."),
        new("pendingReview","Lượt đang chờ",r.Pending.ToString(),"ReviewedAtUtc là null."),
        new("reviewed","Công việc đã gửi",r.UniqueSubmitted.ToString(),"Đếm DISTINCT WorkTaskId trong mọi lượt gửi."),
        new("accepted","Công việc được chấp nhận",r.UniqueAccepted.ToString(),"DISTINCT công việc có ít nhất một lượt chấp nhận đã quyết định."),
        new("reworked","Công việc từng bị trả lại",r.UniqueReworked.ToString(),"DISTINCT công việc có ít nhất một lượt trả lại đã quyết định."),
        new("reviewed","Lượt TB / công việc đã gửi",r.AverageRounds?.ToString("0.##")??"—","Tổng lượt gửi / Số công việc duy nhất đã gửi."),
        new("accepted","Tỷ lệ lượt chấp nhận",r.AcceptanceRate?.ToString("0.#")??"—","Lượt chấp nhận / (Lượt chấp nhận + Lượt trả lại). Không đưa lượt đang chờ vào mẫu số.","%"),
        new("accepted","Chấp nhận ngay lần đầu",r.FirstAcceptanceRate?.ToString("0.#")??"—","Chưa có chứng cứ đầy đủ về thứ tự/lượt đầu của lịch sử cũ, nên chưa suy đoán từ lượt sớm nhất còn lưu.","%")];
    public static IReadOnlyList<WorkReportMetric> Quality(WorkspaceReviewSummary r)=>[
        new("rated","Điểm nghiệm thu TB / 5",r.AverageRating?.ToString("0.##")??"—","Chỉ trung bình lượt chấp nhận đã quyết định với Rating 1–5. Không thay điểm thiếu bằng 0."),
        new("rated","Lượt có điểm hợp lệ",r.Rated.ToString(),"Mẫu số trung bình điểm: lượt chấp nhận có điểm 1–5, không phải số công việc duy nhất.")];
    public static string MetricName(string code)=>code=="cancelled"?WorkTaskStatusText.Get(NhatTanHRM.Models.WorkTaskStatus.Cancelled):code switch{"all"=>"Toàn bộ công việc phù hợp bộ lọc","leaves"=>"Việc lá","openLeaves"=>"Việc lá đang mở","open"=>"Công việc đang mở","completed"=>"Hoàn thành","overdue"=>"Quá hạn","dueSoon"=>"Đến hạn trong 7 ngày","onTime"=>"Hoàn thành đúng hạn","late"=>"Hoàn thành trễ","unknown"=>"Thiếu dữ liệu hạn hoàn tất","duration"=>"Việc lá có thời gian hợp lệ","result"=>"Hoàn thành có kết quả","noResult"=>"Hoàn thành chưa có kết quả","reviewed"=>"Công việc có lượt nghiệm thu","accepted"=>"Công việc có lượt chấp nhận","reworked"=>"Công việc từng bị trả lại","pendingReview"=>"Công việc có lượt đang chờ","rated"=>"Công việc có điểm hợp lệ",_=>code};
}
