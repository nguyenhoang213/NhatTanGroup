namespace NhatTanHRM.Models;

public static class WorkTaskStatusText
{
    public static string Get(WorkTaskStatus status,WorkAcceptanceState acceptance)=>status==WorkTaskStatus.Todo && acceptance==WorkAcceptanceState.Pending?"Chờ tiếp nhận":status==WorkTaskStatus.Todo && acceptance==WorkAcceptanceState.Declined?"Từ chối tiếp nhận":Get(status);
    public static string Get(WorkTaskProgressMethod method)=>method switch{
        WorkTaskProgressMethod.Manual=>"Thủ công",WorkTaskProgressMethod.ChildrenAverage=>"Trung bình công việc con",
        WorkTaskProgressMethod.WeightedChildren=>"Theo trọng số công việc con",WorkTaskProgressMethod.Checklist=>"Theo checklist",_=>"Không xác định"
    };
    public static string Get(WorkTaskStatus status) => status switch
    {
        WorkTaskStatus.Todo => "Chưa thực hiện",
        WorkTaskStatus.InProgress => "Đang thực hiện",
        WorkTaskStatus.Blocked => "Đang vướng mắc",
        WorkTaskStatus.PendingReview => "Chờ nghiệm thu",
        WorkTaskStatus.Completed => "Hoàn thành",
        WorkTaskStatus.OnHold => "Tạm dừng",
        WorkTaskStatus.Cancelled => "Đã hủy",
        _ => status.ToString()
    };

    public static string Get(WorkTaskPriority priority) => priority switch
    {
        WorkTaskPriority.Low => "Thấp",
        WorkTaskPriority.Normal => "Bình thường",
        WorkTaskPriority.High => "Cao",
        WorkTaskPriority.Urgent => "Khẩn cấp",
        _ => priority.ToString()
    };
}
