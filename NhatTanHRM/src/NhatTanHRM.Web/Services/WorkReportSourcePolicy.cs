using System.Text.Json;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;
public static class WorkReportSourcePolicy
{
    public static string Code(WorkReportField f)=>string.IsNullOrWhiteSpace(f.IndicatorCode)?f.Key:f.IndicatorCode;
    public static List<WorkBlueprintNode> Sources(WorkTaskBlueprint tree,WorkBlueprintNode parent,WorkReportField field)
    {
        bool Descendant(WorkBlueprintNode n){var key=n.ParentKey;while(key.HasValue){if(key==parent.Key)return true;key=tree.Nodes.Single(x=>x.Key==key).ParentKey;}return false;}
        var children=tree.Nodes.Where(Descendant).ToList();
        return field.SourceScope switch{
            WorkReportSourceScope.Children=>children.Where(n=>n.ParentKey==parent.Key).ToList(),
            WorkReportSourceScope.Leaves=>children.Where(n=>!tree.Nodes.Any(c=>c.ParentKey==n.Key)).ToList(),
            _=>children.Where(n=>field.SourceNodeKeys.Contains(n.Key)).ToList()
        };
    }
    public static void ValidateTree(WorkTaskBlueprint tree)
    {
        foreach(var node in tree.Nodes.Where(n=>n.ReportSchemaJson!=null)){
            foreach(var field in WorkTaskReportService.Read(node.ReportSchemaJson!).Where(f=>f.InputSource==WorkReportInputSource.Aggregate)){
                var sources=Sources(tree,node,field);
                if(sources.Count==0 || field.SourceTaskIds.Length>0 || field.SourceScope==WorkReportSourceScope.Selected && field.SourceNodeKeys.Any(k=>sources.All(s=>s.Key!=k)))
                    throw new RequestRuleException("Nguồn tổng hợp bị thiếu hoặc nằm ngoài cây công việc. Hãy chọn lại nguồn trước khi sử dụng.");
                foreach(var source in sources){
                    var fields=source.ReportSchemaJson==null?[]:WorkTaskReportService.Read(source.ReportSchemaJson);
                    if(!string.IsNullOrWhiteSpace(field.SourceWeightCode) && !fields.Any(f=>Code(f)==field.SourceWeightCode && WorkTaskReportService.Numeric(f.Type)))
                        throw new RequestRuleException("Trường trọng số phải là chỉ tiêu số trong các công việc nguồn.");
                    if(!fields.Any(f=>Code(f)==field.SourceCode && f.Type==field.Type && f.Unit==field.Unit))
                        throw new RequestRuleException("Mã nguồn tổng hợp không tồn tại hoặc không tương thích về kiểu dữ liệu/đơn vị.");
                }
            }
        }
    }
    public static void Map(WorkTaskBlueprint tree,WorkBlueprintPlan plan)
    {
        var tasks=tree.Nodes.Select((n,i)=>(n.Key,Task:plan.Tasks[i])).ToDictionary(p=>p.Key,p=>p.Task);
        foreach(var node in tree.Nodes.Where(n=>n.ReportSchemaJson!=null)){
            var fields=WorkTaskReportService.Read(node.ReportSchemaJson!);
            foreach(var field in fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate))field.SourceTaskIds=Sources(tree,node,field).Select(n=>tasks[n.Key].Id).ToArray();
            tasks[node.Key].ReportSchema!.SchemaJson=JsonSerializer.Serialize(fields);
        }
    }
}
