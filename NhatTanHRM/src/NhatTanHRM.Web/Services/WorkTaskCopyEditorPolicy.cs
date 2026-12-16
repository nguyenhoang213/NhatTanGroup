using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskCopyEditorPolicy
{
    public static WorkTaskBlueprint Apply(WorkTaskBlueprint source, string draftJson)
    {
        var edited = WorkTaskBlueprintPolicy.Read(draftJson);
        var originals = source.Nodes.ToDictionary(node => node.Key);
        if (edited.Nodes.Count != source.Nodes.Count || edited.Nodes.Any(node => !originals.TryGetValue(node.Key, out var original) || node.ParentKey != original.ParentKey))
            throw new RequestRuleException("Bản sao phải giữ đúng các công việc và cấu trúc nhánh đã chọn. Hãy mở lại đúng chế độ sao chép.");
        edited.Standalone = source.Standalone;
        edited.SourceWorkspaceId = source.SourceWorkspaceId;
        edited.TemplateDocumentNodes = null;
        edited.Dependencies = source.Dependencies.ToList();
        foreach (var node in edited.Nodes)
        {
            var original = originals[node.Key];
            node.SourceTaskId = original.SourceTaskId;
            node.SourceVersion = original.SourceVersion;
            node.OriginalAudience = original.OriginalAudience;
            node.Privacy = (WorkTaskPrivacy)Math.Max((int)original.Privacy, (int)node.Privacy);
            node.LabelIds = original.LabelIds;
            node.Fields = original.Fields;
            node.RequiredFieldIds = original.RequiredFieldIds;
            node.ReportLibraryVersionId = null;
            node.AssigneeMode = original.AssigneeMode;
        }
        WorkTaskBlueprintPolicy.Validate(edited);
        return edited;
    }
}
