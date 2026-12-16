using System.Text.RegularExpressions;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services;
public static class WorkCollaborationPolicy
{
    private static readonly Dictionary<string,string> Mimes=new(StringComparer.OrdinalIgnoreCase){[".pdf"]="application/pdf",[".doc"]="application/msword",[".docx"]="application/vnd.openxmlformats-officedocument.wordprocessingml.document",[".xls"]="application/vnd.ms-excel",[".xlsx"]="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",[".ppt"]="application/vnd.ms-powerpoint",[".pptx"]="application/vnd.openxmlformats-officedocument.presentationml.presentation",[".jpg"]="image/jpeg",[".jpeg"]="image/jpeg",[".png"]="image/png",[".txt"]="text/plain"};
    public static string Mime(string name)=>Mimes.GetValueOrDefault(Path.GetExtension(name))??throw new RequestRuleException("Loại tệp không được phép.");
    public static void File(string name,long size)
    {
        if(size is <1 or >10485760 || string.IsNullOrWhiteSpace(name) || name.Length>255 || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new RequestRuleException("Tên tệp không hợp lệ hoặc dung lượng vượt 10 MB.");
        _=Mime(name);
    }
    public static string FilePath(string root,string storedName)
    {
        if(!Regex.IsMatch(storedName,"^[a-fA-F0-9]{32}\\.(pdf|doc|docx|xls|xlsx|ppt|pptx|jpg|jpeg|png|txt)$",RegexOptions.CultureInvariant))throw new RequestRuleException("Đường dẫn tệp không hợp lệ.");
        var directory=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
        var path=Path.GetFullPath(Path.Combine(directory,storedName));
        if(!path.StartsWith(directory,StringComparison.OrdinalIgnoreCase))throw new RequestRuleException("Đường dẫn tệp vượt phạm vi cho phép.");
        return path;
    }
    public static void Restore(WorkTask task,WorkWorkspace? source,int actor,bool parentArchived,bool groupArchived)
    {
        if(!task.IsArchived || source?.IsArchived==true || parentArchived || groupArchived)throw new RequestRuleException("Khôi phục không gian, nhóm và công việc cha trước; chỉ khôi phục đúng bản ghi được chọn.");
        if(task.CreatedByEmployeeId!=actor && (source==null || !WorkWorkspaceAccess.CanManage(source,actor)))throw new UnauthorizedAccessException();
        WorkTaskWorkflowPolicy.ValidateFields(task,WorkTaskWorkflowPolicy.Rules(task));
    }
    public static string NoticeName(WorkNoticeKind kind)=>kind switch{WorkNoticeKind.Assigned=>"Được giao việc",WorkNoticeKind.Workflow=>"Tiếp nhận, nghiệm thu và yêu cầu",WorkNoticeKind.Comment=>"Bình luận",WorkNoticeKind.Mention=>"Được nhắc tên",WorkNoticeKind.DueSoon=>"Sắp đến hạn",_=>"Quá hạn"};
}
