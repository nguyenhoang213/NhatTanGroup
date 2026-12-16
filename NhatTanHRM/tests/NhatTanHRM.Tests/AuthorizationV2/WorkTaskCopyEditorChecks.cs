using System.Text.Json;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkTaskCopyEditorChecks
{
    public static void Run(Action<string, bool> check)
    {
        var source = new WorkTaskBlueprint { SourceWorkspaceId = 7, Nodes = [Node(1, null, 45), Node(2, 1, 46), Node(3, 2, 47)] };
        var original = WorkTaskBlueprintPolicy.Serialize(source);
        WorkTaskBlueprint Draft() => WorkTaskBlueprintPolicy.Read(original);
        var draft = Draft();
        draft.Nodes[0].Title = "Tên bản sao đã chỉnh"; draft.Nodes[0].Description = "Mô tả mới";
        draft.Nodes[1].Checklists = ["Checklist đã chỉnh"];
        draft.Nodes[0].ReportSchemaJson = JsonSerializer.Serialize(new[] { new WorkReportField { Key = "result", Name = "Kết quả", Type = WorkReportFieldType.Text } });
        var result = WorkTaskCopyEditorPolicy.Apply(source, WorkTaskBlueprintPolicy.Serialize(draft));
        check("Copy tabs retain edited titles, descriptions, child checklists and report definitions", result.Nodes[0].Title == "Tên bản sao đã chỉnh" && result.Nodes[0].Description == "Mô tả mới" && result.Nodes[1].Checklists.SequenceEqual(["Checklist đã chỉnh"]) && result.Nodes[0].ReportSchemaJson!.Contains("result"));
        check("Editing a copy leaves its captured source unchanged", WorkTaskBlueprintPolicy.Serialize(source) == original);
        draft = Draft(); draft.Standalone = true; draft.SourceWorkspaceId = 999;
        foreach (var node in draft.Nodes) { node.SourceTaskId += 500; node.SourceVersion = "spoofed"; node.OriginalAudience = [999]; node.Privacy = WorkTaskPrivacy.Public; node.LabelIds = [999]; }
        result = WorkTaskCopyEditorPolicy.Apply(source, WorkTaskBlueprintPolicy.Serialize(draft));
        check("Copy edits cannot spoof source identity, audience or workspace", !result.Standalone && result.SourceWorkspaceId == 7 && result.Nodes[0].SourceTaskId == 45 && result.Nodes[0].SourceVersion == "AQ==" && result.Nodes[0].OriginalAudience.SequenceEqual([42]));
        check("Copy edits cannot broaden source privacy or inject metadata labels", result.Nodes.All(node => node.Privacy == WorkTaskPrivacy.Private && node.LabelIds.Length == 0));
        draft = Draft(); draft.Nodes.RemoveAt(2);
        check("Whole-tree copy cannot silently drop a descendant", Rejected(source, draft));
        draft = Draft(); draft.Nodes[2].ParentKey = 1;
        check("Copy keeps source parent-child relationships", Rejected(source, draft));
        var single = new WorkTaskBlueprint { Nodes = [Node(1, null, 45)] };
        draft = WorkTaskBlueprintPolicy.Read(WorkTaskBlueprintPolicy.Serialize(single)); draft.Nodes.Add(Node(2, 1, 46));
        check("Single-task copy cannot inject a child via the client draft", Rejected(single, draft));
        var form = new WorkTaskSpawnModel { SourceTaskId = 45, SourceHash = "source", StartsAtLocal = new DateTime(2026, 12, 13, 9, 0, 0) };
        const string legacy = "{\"SourceTaskId\":45,\"TemplateVersionId\":null,\"SourceHash\":\"source\",\"DestinationWorkspaceId\":null,\"WorkGroupId\":null,\"Privacy\":3,\"AssigneeEmployeeId\":null,\"ReviewerEmployeeId\":null,\"DeadlineOffsetMinutes\":null,\"StartsAtLocal\":\"2026-12-13T09:00:00\",\"TimeZoneId\":\"Asia/Ho_Chi_Minh\"}";
        check("Existing copy request identifiers keep their prior idempotency payload", WorkTaskBlueprintService.RequestHash(form) == WorkTaskBlueprintPolicy.Hash(legacy));
        form.DraftTreeJson = WorkTaskBlueprintPolicy.Serialize(single); var first = WorkTaskBlueprintService.RequestHash(form);
        single.Nodes[0].Title = "Tên khác"; form.DraftTreeJson = WorkTaskBlueprintPolicy.Serialize(single);
        check("A changed copy draft cannot reuse the same request payload", first != WorkTaskBlueprintService.RequestHash(form));
        first = WorkTaskBlueprintService.RequestHash(form); form.PersonalGroupId = 8;
        check("Copy idempotency also protects the destination personal group", first != WorkTaskBlueprintService.RequestHash(form));
    }
    private static WorkBlueprintNode Node(int key, int? parent, int source) => new() { Key = key, ParentKey = parent, SourceTaskId = source,
        SourceVersion = "AQ==", Title = "Công việc " + key, AssigneeId = 42, OriginalAudience = [42], Privacy = WorkTaskPrivacy.Private, Weight = 1 };
    private static bool Rejected(WorkTaskBlueprint source, WorkTaskBlueprint draft)
    { try { WorkTaskCopyEditorPolicy.Apply(source, WorkTaskBlueprintPolicy.Serialize(draft)); return false; } catch (RequestRuleException) { return true; } }
}
