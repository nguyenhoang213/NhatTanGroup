using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services;

public static class WorkReportCalculation
{
    public static Task<Dictionary<string,string?>> Calculate(ApplicationDbContext db,int taskId,int actor,IReadOnlyList<WorkReportField> fields,CancellationToken ct) =>
        Calculate(db,taskId,WorkWorkspaceAccess.Readable(db,actor),fields,ct);

    public static async Task<Dictionary<string,string?>> Calculate(ApplicationDbContext db,int taskId,IQueryable<WorkTask> readable,IReadOnlyList<WorkReportField> fields,CancellationToken ct)
    {
        var result=new Dictionary<string,string?>();if(fields.All(f=>f.InputSource!=WorkReportInputSource.Aggregate))return result;
        var ids=WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t=>!t.IsArchived),taskId);
        var tasks=await readable.Where(t=>ids.Contains(t.Id)).AsNoTracking().Include(t=>t.ReportSchema).Take(501).ToListAsync(ct);
        if(tasks.Count>500)throw new RequestRuleException("Chọn nhánh tối đa 500 công việc để tổng hợp.");
        var keys=tasks.Select(t=>t.Id).ToArray();
        var reports=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>keys.Contains(s.WorkTaskId) && s.Id==db.WorkTaskReportSubmissions.Where(r=>r.WorkTaskId==s.WorkTaskId).Max(r=>r.Id)).ToDictionaryAsync(s=>s.WorkTaskId,ct);
        string? Value(WorkReportField field,int root,HashSet<(int,string)> visited){
            if(!visited.Add((root,field.Key)))throw new RequestRuleException("Nguồn tổng hợp có vòng lặp.");
            var values=new List<(decimal? Number,decimal Weight,string Raw)>();var expected=field.SourceTaskIds.Distinct().ToArray();
            foreach(var id in expected){
                var task=tasks.SingleOrDefault(t=>t.Id==id);
                if(task==null || !reports.TryGetValue(id,out var report) || report.SchemaVersion!=task.ReportSchema?.Version || field.SourceCondition==WorkReportSourceCondition.Accepted && task.Status!=WorkTaskStatus.Completed){if(field.RequireAllSources)return null;continue;}
                var source=WorkTaskReportService.Read(report.SchemaJson).SingleOrDefault(f=>WorkReportSourcePolicy.Code(f)==field.SourceCode && f.Type==field.Type && f.Unit==field.Unit);
                if(source==null){if(field.RequireAllSources)return null;continue;}
                var raw=source.InputSource==WorkReportInputSource.Aggregate?Value(source,id,new(visited)):(JsonSerializer.Deserialize<Dictionary<string,string?>>(report.ValuesJson)??[]).GetValueOrDefault(source.Key);
                if(string.IsNullOrWhiteSpace(raw)){if(field.RequireAllSources)return null;continue;}
                var weight=field.UseTaskWeights?task.Weight:field.SourceWeight;
                if(!string.IsNullOrWhiteSpace(field.SourceWeightCode)){
                    var weightField=WorkTaskReportService.Read(report.SchemaJson).SingleOrDefault(f=>WorkReportSourcePolicy.Code(f)==field.SourceWeightCode && WorkTaskReportService.Numeric(f.Type));
                    var weightRaw=weightField==null?null:weightField.InputSource==WorkReportInputSource.Aggregate?Value(weightField,id,new(visited)):(JsonSerializer.Deserialize<Dictionary<string,string?>>(report.ValuesJson)??[]).GetValueOrDefault(weightField.Key);
                    if(!decimal.TryParse(weightRaw,NumberStyles.Number,CultureInfo.InvariantCulture,out weight) || weight<=0){if(field.RequireAllSources)return null;continue;}
                }
                values.Add((decimal.TryParse(raw,NumberStyles.Number,CultureInfo.InvariantCulture,out var n)?n:null,weight,raw));
            }
            if(expected.Length==0 || values.Count==0)return null;
            var numeric=values.Where(v=>v.Number.HasValue).ToArray();
            decimal? total=field.Aggregate switch{
                WorkReportAggregate.Count=>values.Count,
                WorkReportAggregate.Sum=>numeric.Length==0?null:numeric.Sum(v=>v.Number!.Value),
                WorkReportAggregate.Average=>numeric.Length==0?null:numeric.Average(v=>v.Number!.Value),
                WorkReportAggregate.Maximum=>numeric.Length==0?null:numeric.Max(v=>v.Number),
                WorkReportAggregate.Minimum=>numeric.Length==0?null:numeric.Min(v=>v.Number),
                WorkReportAggregate.WeightedAverage=>numeric.Length==0 || numeric.Sum(v=>v.Weight)<=0?null:numeric.Sum(v=>v.Number!.Value*v.Weight)/numeric.Sum(v=>v.Weight),_=>null};
            return total.HasValue?decimal.Round(total.Value,field.Precision??4).ToString(CultureInfo.InvariantCulture):null;
        }
        foreach(var f in fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate))result[f.Key]=Value(f,taskId,[]);
        return result;
    }
}
