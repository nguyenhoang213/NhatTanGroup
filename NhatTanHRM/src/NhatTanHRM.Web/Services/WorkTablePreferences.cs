using System.Text.Json;

namespace NhatTanHRM.Services;

public sealed record WorkTableColumn(string Id, int Width, bool Visible);
public static class WorkTablePreferences
{
    public static readonly string[] Ids = ["title", "assignee", "creator", "due", "priority", "progress", "status", "source", "actions"];
    public static readonly IReadOnlyDictionary<string,string> Labels = new Dictionary<string,string> {
        ["title"]="Công việc", ["assignee"]="Người phụ trách", ["creator"]="Người giao", ["due"]="Deadline", ["priority"]="Ưu tiên",
        ["progress"]="Tiến độ", ["status"]="Trạng thái", ["source"]="Không gian nguồn", ["actions"]="Thao tác"
    };
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    public static WorkTableColumn[] Defaults() => [new("title",320,true),new("assignee",170,true),new("creator",170,true),new("due",110,true),new("priority",100,true),new("progress",120,true),new("status",130,true),new("source",140,true),new("actions",40,true)];
    public static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return JsonSerializer.Serialize(Defaults(), Json);
        if (value.Length > 4000) throw new RequestRuleException("Cấu hình cột quá dài.");
        try {
            using var doc = JsonDocument.Parse(value);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() is < 1 or > 9) throw new JsonException();
            foreach (var item in doc.RootElement.EnumerateArray())
                if (item.ValueKind != JsonValueKind.Object || item.EnumerateObject().Any(p => p.Name is not ("id" or "width" or "visible"))) throw new JsonException();
            var columns = JsonSerializer.Deserialize<WorkTableColumn[]>(value, Json) ?? [];
            if (columns.Select(c=>c.Id).Distinct().Count()!=columns.Length || columns.Any(c=>!Ids.Contains(c.Id) || c.Width is < 40 or > 600)) throw new JsonException();
            if (columns.Any(c=>c.Id=="title" && (!c.Visible || c.Width<160))) throw new JsonException();
            var all = columns.Concat(Defaults().Where(d=>!columns.Any(c=>c.Id==d.Id))).ToArray();
            return JsonSerializer.Serialize(all.Where(c=>c.Id=="title").Concat(all.Where(c=>c.Id is not ("title" or "actions"))).Concat(all.Where(c=>c.Id=="actions")),Json);
        }
        catch (JsonException) { throw new RequestRuleException("Cấu hình cột không hợp lệ. Cột tên công việc phải hiển thị và rộng từ 160px."); }
    }
    public static string Read(string? value) { try { return Normalize(value); } catch(RequestRuleException) { return Normalize(null); } }
    public static WorkTableColumn[] Columns(string? value) => JsonSerializer.Deserialize<WorkTableColumn[]>(Read(value), Json)!;
    private static readonly HashSet<string> FilterKeys = ["groupBy","keyword","status","priority","groupId","workGroupId","sourceWorkspaceId","sort","assignee","creator","due","fromDate","toDate","datePreset","labelId","customStatusId","fieldId","fieldValue","kanbanGroup","calendarBasis","noDeadline"];
    public static string? NormalizeFilters(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        if (value.Length>4000) throw new RequestRuleException("Bộ lọc quá dài.");
        try {
            using var doc=JsonDocument.Parse(value);
            if(doc.RootElement.ValueKind!=JsonValueKind.Object) throw new JsonException();
            if(doc.RootElement.EnumerateObject().Any(p=>!FilterKeys.Contains(p.Name) || p.Value.ValueKind!=JsonValueKind.String || p.Value.GetString()!.Length>250)) throw new JsonException();
            if (doc.RootElement.TryGetProperty("groupBy", out var grouping) && !WorkPersonalGrouping.Valid(grouping.GetString())) throw new JsonException();
            return JsonSerializer.Serialize(doc.RootElement);
        } catch(JsonException) { throw new RequestRuleException("Bộ lọc lưu không hợp lệ."); }
    }
    public static IReadOnlyDictionary<string,string> Filters(string? value) {
        try { var normalized=NormalizeFilters(value); return normalized==null ? new Dictionary<string,string>() : JsonSerializer.Deserialize<Dictionary<string,string>>(normalized)!; }
        catch(RequestRuleException) { return new Dictionary<string,string>(); }
    }
}
