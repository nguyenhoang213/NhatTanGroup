namespace NhatTanHRM.Services;
public static class WorkReportDisplay
{
    public static string DateBasis(string value)=>value switch{"created"=>"Ngày tạo","due"=>"Ngày đến hạn","completed"=>"Ngày hoàn tất","rated"=>"Quyết định có điểm",_=>value};
    public static string Dimension(string value)=>value switch{"employee"=>"Nhân viên","branch"=>"Chi nhánh","department"=>"Phòng ban","workspace"=>"Không gian chung","group"=>"Nhóm công việc","status"=>"Trạng thái","priority"=>"Mức độ ưu tiên","time"=>"Khoảng thời gian",_=>value};
    public static string Tree(string value)=>value switch{"roots"=>"Cấp gốc","children"=>"Công việc con","leaves"=>"Chỉ việc lá",_=>"Tất cả công việc"};
}
