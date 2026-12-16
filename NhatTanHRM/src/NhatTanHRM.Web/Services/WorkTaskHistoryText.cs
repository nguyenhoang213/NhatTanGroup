namespace NhatTanHRM.Services;

public static class WorkTaskHistoryText
{
    public static string Get(string action)=>action switch{
        "StructuredReportDraft"=>"Lưu nháp báo cáo",
        "ReportFormChanged"=>"Cập nhật biểu mẫu báo cáo", "StructuredReportSubmitted"=>"Nộp báo cáo theo biểu mẫu", "LibrarySnapshotUsed"=>"Ghi nhận cấu hình mẫu đã sử dụng", "UpdatedFromLibrary"=>"Cập nhật chủ động từ mẫu gốc",
        "CreatedFromBlueprint"=>"Tạo bản sao hoặc tạo từ mẫu", "TemplateVersionSaved"=>"Lưu phiên bản mẫu", "TemplateStateChanged"=>"Thay đổi trạng thái mẫu", "RecurringScheduleSaved"=>"Lưu lịch định kỳ", "RecurringScheduleState"=>"Thay đổi lịch định kỳ",
        "MetadataChanged"=>"Thay đổi nhãn và trường tùy chỉnh", "CustomStatusChanged"=>"Đổi trạng thái tùy chỉnh", "DependencyChanged"=>"Thay đổi quan hệ phụ thuộc",
        "ReviewerReassigned"=>"Chuyển người nghiệm thu",
        "Accepted"=>"Tiếp nhận công việc", "AcceptanceDeclined"=>"Từ chối tiếp nhận", "AcceptanceResent"=>"Gửi lại yêu cầu tiếp nhận", "OperationalRequested"=>"Gửi yêu cầu vận hành", "OperationalDecided"=>"Xử lý yêu cầu vận hành",
        "Created"=>"Tạo công việc", "Edited"=>"Chỉnh sửa công việc", "DeadlineChanged"=>"Thay đổi hạn xử lý", "Deleted" or "Archived"=>"Lưu trữ công việc",
        "StatusChanged"=>"Thay đổi trạng thái", "AutoStarted"=>"Tự bắt đầu theo lịch", "ProgressUpdated"=>"Cập nhật tiến độ", "ProgressAggregated"=>"Tổng hợp tiến độ tự động",
        "GroupChanged"=>"Chuyển nhóm", "WorkspaceMoved"=>"Chuyển không gian", "PriorityChanged"=>"Đổi mức ưu tiên",
        "ChecklistUpdated"=>"Cập nhật checklist", "ChecklistEdited"=>"Sửa checklist", "ChecklistArchived"=>"Lưu trữ checklist", "ChecklistConverted"=>"Chuyển checklist thành công việc con",
        "CommentAdded"=>"Thêm trao đổi", "CommentEdited"=>"Sửa bình luận", "CommentHidden"=>"Ẩn bình luận",
        "AttachmentAdded"=>"Thêm tài liệu", "AttachmentArchived"=>"Gỡ tài liệu khỏi danh sách", "ResultUpdated"=>"Cập nhật kết quả",_=>"Cập nhật công việc"
    };
}
