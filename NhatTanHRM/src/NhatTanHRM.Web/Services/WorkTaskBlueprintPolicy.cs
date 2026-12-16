using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed class WorkTaskBlueprint
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TimeOnly? RecurringDeadlineTime { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WorkRecurringTitleDate? RecurringTitleDate { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,int>? TemplateDocumentNodes { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Standalone { get; set; }
    public int SchemaVersion { get; set; } = 1;
    public int? SourceWorkspaceId { get; set; }
    public List<WorkBlueprintNode> Nodes { get; set; } = [];
    public List<WorkBlueprintDependency> Dependencies { get; set; } = [];
}
public sealed class WorkBlueprintNode
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool HasOwnReportForm { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? ReportLibraryVersionId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public WorkAssigneeMode AssigneeMode { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ReportSchemaJson { get; set; }
    public int Key { get; set; }
    public int? ParentKey { get; set; }
    public int SourceTaskId { get; set; }
    public string SourceVersion { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int AssigneeId { get; set; }
    public int? ReviewerId { get; set; }
    public int[] Collaborators { get; set; } = [];
    public int[] Followers { get; set; } = [];
    public int[] OriginalAudience { get; set; } = [];
    public WorkTaskPrivacy Privacy { get; set; }
    public WorkTaskPriority Priority { get; set; }
    public WorkTaskProgressMethod ProgressMethod { get; set; }
    public decimal Weight { get; set; }
    public double? StartOffsetMinutes { get; set; }
    public double? DueOffsetMinutes { get; set; }
    public WorkTaskRules Rules { get; set; } = new();
    public int[] RequiredFieldIds { get; set; } = [];
    public List<string> Checklists { get; set; } = [];
    public int[] LabelIds { get; set; } = [];
    public List<WorkBlueprintField> Fields { get; set; } = [];
}
public sealed record WorkBlueprintField(int Id,WorkCustomFieldType Type,string Value,int Version=1);
public sealed record WorkBlueprintDependency(int PredecessorKey,int SuccessorKey);

public static class WorkTaskBlueprintPolicy
{
    public static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static string Serialize(WorkTaskBlueprint blueprint){Validate(blueprint);var json=JsonSerializer.Serialize(blueprint);if(json.Length>1048576)throw new RequestRuleException("Mẫu vượt giới hạn dung lượng 1 MB.");return json;}
    public static WorkTaskBlueprint Read(string json)
    {
        try{if(json.Length>1048576)throw new JsonException();var blueprint=JsonSerializer.Deserialize<WorkTaskBlueprint>(json)??throw new JsonException();Validate(blueprint);return blueprint;}
        catch(Exception error) when(error is JsonException or NullReferenceException or ArgumentException or InvalidOperationException){throw new RequestRuleException("Phiên bản mẫu không hợp lệ.");}
    }
    public static void Validate(WorkTaskBlueprint blueprint)
    {
        if (blueprint.RecurringTitleDate is { } titleDate) WorkRecurringTitlePolicy.Validate(titleDate);
        if(blueprint.Nodes==null || blueprint.Dependencies==null || blueprint.SchemaVersion!=1 || blueprint.Nodes.Count is <1 or >100 || blueprint.Nodes.Select(n=>n.Key).Distinct().Count()!=blueprint.Nodes.Count || blueprint.Nodes.Count(n=>n.ParentKey==null)!=1 ||
           blueprint.Nodes.Select(n=>n.SourceTaskId).Distinct().Count()!=blueprint.Nodes.Count || blueprint.Dependencies.Count>1000)
            throw new RequestRuleException("Mẫu phải có một gốc, tối đa 100 công việc và 1.000 quan hệ phụ thuộc.");
        var map=blueprint.Nodes.ToDictionary(n=>n.Key);
        if (blueprint.RecurringTitleDate is { } titleSettings)
            WorkRecurringTitlePolicy.Title(blueprint.Nodes.Single(n=>n.ParentKey==null).Title,new DateTime(2026,12,14,0,0,0,DateTimeKind.Utc),"Asia/Ho_Chi_Minh",titleSettings);
        foreach(var node in blueprint.Nodes){
            if(node.ReportSchemaJson!=null)WorkTaskReportService.Read(node.ReportSchemaJson);
            if(node.Rules?.ReportRequired==true && (node.ReportSchemaJson==null || WorkTaskReportService.Read(node.ReportSchemaJson).Count==0))throw new RequestRuleException("Công việc bắt buộc nộp báo cáo phải có biểu mẫu báo cáo.");
            if(node.Key<1 || node.SourceTaskId<1 || node.AssigneeId<1 || node.ReviewerId is <=0 || node.Rules==null || node.OriginalAudience.Length<1 || node.OriginalAudience.Any(id=>id<1) || !Enum.IsDefined(node.Privacy) || !Enum.IsDefined(node.Priority) || !Enum.IsDefined(node.ProgressMethod) || node.Weight is <=0 or >100000 ||
               string.IsNullOrWhiteSpace(node.Title) || node.Title.Length>250 || node.Description?.Length>10000 || node.Checklists.Count>200 || node.Checklists.Any(c=>string.IsNullOrWhiteSpace(c)||c.Length>500) ||
               node.Collaborators.Length>100 || node.Followers.Length>100 || node.Collaborators.Concat(node.Followers).Any(id=>id<1) || node.Collaborators.Concat(node.Followers).Distinct().Count()!=node.Collaborators.Length+node.Followers.Length ||
               node.LabelIds.Length>100 || node.LabelIds.Any(id=>id<1) || node.LabelIds.Distinct().Count()!=node.LabelIds.Length || node.RequiredFieldIds.Length>100 || node.RequiredFieldIds.Any(id=>id<1) ||
               node.Fields.Count>100 || node.Fields.Any(f=>f.Id<1 || f.Version<1 || !Enum.IsDefined(f.Type) || f.Value.Length>4000) || node.Fields.Select(f=>f.Id).Distinct().Count()!=node.Fields.Count ||
               node.StartOffsetMinutes is double start && !double.IsFinite(start) || node.DueOffsetMinutes is double due && !double.IsFinite(due))
                throw new RequestRuleException("Nội dung hoặc giới hạn mẫu công việc không hợp lệ.");
            var current=node;var seen=new HashSet<int>();
            for(var depth=1;;depth++){
                if(depth>8 || !seen.Add(current.Key))throw new RequestRuleException("Cây mẫu có vòng lặp hoặc vượt 8 cấp.");
                if(current.ParentKey==null)break;
                if(!map.TryGetValue(current.ParentKey.Value,out current!))throw new RequestRuleException("Thiếu công việc cha trong mẫu.");
            }
        }
        var edges=new List<(int From,int To)>();edges.AddRange(blueprint.Nodes.Where(n=>n.ParentKey.HasValue).Select(n=>(n.Key,n.ParentKey!.Value)));
        foreach(var edge in blueprint.Dependencies){
            if(!map.ContainsKey(edge.PredecessorKey)||!map.ContainsKey(edge.SuccessorKey)||edges.Contains((edge.PredecessorKey,edge.SuccessorKey)))throw new RequestRuleException("Quan hệ phụ thuộc trong mẫu không hợp lệ hoặc bị trùng.");
            WorkTaskMetadataPolicy.Dependency(edge.PredecessorKey,edge.SuccessorKey,edges);edges.Add((edge.PredecessorKey,edge.SuccessorKey));
        }
    }
    public static bool CanRead(WorkTaskBlueprint blueprint,int actor,WorkWorkspace? workspace)=>blueprint.SourceWorkspaceId==workspace?.Id && blueprint.Nodes.All(n=>
        workspace==null?n.OriginalAudience.Contains(actor):WorkWorkspaceAccess.IsMember(workspace,actor) &&
            (n.Privacy==WorkTaskPrivacy.Public || n.OriginalAudience.Contains(actor) || n.Privacy==WorkTaskPrivacy.Restricted && WorkWorkspaceAccess.CanManage(workspace,actor)));
    public static WorkWorkspaceSettings Rules(WorkTaskRules snapshot,WorkWorkspaceSettings? current)
    {
        var defaults=WorkTaskWorkflowPolicy.Defaults(current,false);
        return new(){RequireAcceptance=snapshot.Acceptance || defaults.Acceptance,DefaultRequiresReview=snapshot.Review || defaults.Review,
            RequireCompletedChecklist=snapshot.Checklist || defaults.Checklist,RequireCompletedChildren=snapshot.Children || defaults.Children,
            RequireResult=snapshot.Result || defaults.Result,RequireCancellationReason=snapshot.CancelReason || defaults.CancelReason,
            AllowReopen=snapshot.Reopen && defaults.Reopen,RequireDeadline=snapshot.Deadline || defaults.Deadline,RequireDescription=snapshot.Description || defaults.Description};
    }
    public static WorkTaskPrivacy Privacy(WorkTaskPrivacy original,WorkTaskPrivacy selected,WorkTaskPrivacy? destination)=>
        (WorkTaskPrivacy)Math.Max((int)original,Math.Max((int)selected,(int)(destination??WorkTaskPrivacy.Private)));
    public static void Destination(WorkTaskBlueprint blueprint,int? destination)
    {
        if(destination!=blueprint.SourceWorkspaceId && blueprint.Nodes.Any(n=>n.Fields.Count>0 || n.LabelIds.Length>0 || n.RequiredFieldIds.Length>0))
            throw new RequestRuleException("Mẫu đang dùng nhãn/trường riêng của nguồn. Chọn cùng không gian; không tự bỏ hoặc ánh xạ dữ liệu sang nguồn khác.");
    }
    public static WorkTask Reset(WorkBlueprintNode node,int actor,DateTime anchor,WorkWorkspace? destination,WorkTaskPrivacy selected,int? rootAssignee,int? rootReviewer,int? rootDeadline,bool ignoreWorkspacePrivacy=false)
    {
        try{
        var privacy=ignoreWorkspacePrivacy?(WorkTaskPrivacy)Math.Max((int)node.Privacy,(int)selected):Privacy(node.Privacy,selected,destination?.Settings.DefaultPrivacy);
        var task=new WorkTask{Title=node.Title,Description=node.Description,CreatedByEmployeeId=actor,AssignedToEmployeeId=node.ParentKey==null?rootAssignee??node.AssigneeId:node.AssigneeId,
            ReviewerEmployeeId=node.ParentKey==null?rootReviewer??node.ReviewerId:node.ReviewerId,WorkspaceId=destination?.Id,Workspace=destination,
            Privacy=destination==null?null:privacy,Visibility=destination!=null && privacy==WorkTaskPrivacy.Public?WorkTaskVisibility.Shared:WorkTaskVisibility.Private,
            Priority=node.Priority,ProgressMethod=node.ProgressMethod,Weight=node.Weight,RequiresReview=node.Rules.Review,
            StartAt=node.ParentKey==null?anchor:node.StartOffsetMinutes.HasValue?anchor.AddMinutes(node.StartOffsetMinutes.Value):null,
            DueAt=node.ParentKey==null && rootDeadline.HasValue?anchor.AddMinutes(rootDeadline.Value):node.DueOffsetMinutes.HasValue?anchor.AddMinutes(node.DueOffsetMinutes.Value):null};
        if(task.DueAt<task.StartAt)throw new RequestRuleException("Deadline của bản mới không thể trước thời điểm bắt đầu.");
        WorkTaskWorkflowPolicy.Snapshot(task,Rules(node.Rules,destination?.Settings));
        if(node.Rules.ReportRequired.HasValue || node.Rules.Notifications.HasValue || node.Rules.Reminders.HasValue)task.WorkflowRulesJson=JsonSerializer.Serialize(WorkTaskWorkflowPolicy.Rules(task) with{ReportRequired=node.Rules.ReportRequired,Notifications=node.Rules.Notifications,Reminders=node.Rules.Reminders});
        if(node.ReportSchemaJson!=null)task.ReportSchema=new(){SchemaJson=node.ReportSchemaJson,CreatedByEmployeeId=actor};
        WorkTaskEditor.SetParticipants(task,node.Collaborators,node.Followers);
        foreach(var (content,index) in node.Checklists.Select((value,index)=>(value,index)))task.Checklists.Add(new(){Content=content,SortOrder=index});
        return task;
        }catch(ArgumentOutOfRangeException){throw new RequestRuleException("Thời điểm tương đối trong mẫu vượt phạm vi ngày hợp lệ. Chọn thời điểm bắt đầu khác hoặc cập nhật mẫu.");}
    }
}
