using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkTaskReportService
{
    public static bool Numeric(WorkReportFieldType type)=>type is WorkReportFieldType.Number or WorkReportFieldType.Money or WorkReportFieldType.Percentage;
    public static string TypeName(WorkReportFieldType type)=>type switch {WorkReportFieldType.Text=>"Văn bản",WorkReportFieldType.Number=>"Số",WorkReportFieldType.Money=>"Tiền tệ",WorkReportFieldType.Percentage=>"Phần trăm",WorkReportFieldType.Date=>"Ngày tháng",WorkReportFieldType.Choice=>"Lựa chọn",WorkReportFieldType.Multiline=>"Văn bản nhiều dòng",WorkReportFieldType.Boolean=>"Có / Không",WorkReportFieldType.MultiChoice=>"Nhiều lựa chọn",WorkReportFieldType.DateTime=>"Ngày giờ",WorkReportFieldType.Email=>"Email",WorkReportFieldType.Url=>"Đường dẫn",_=>"Tệp đính kèm"};
    public static string AggregateName(WorkReportAggregate op)=>op switch {WorkReportAggregate.Sum=>"Tổng",WorkReportAggregate.Average=>"Trung bình",WorkReportAggregate.Maximum=>"Lớn nhất",WorkReportAggregate.Minimum=>"Nhỏ nhất",WorkReportAggregate.Count=>"Đếm",WorkReportAggregate.WeightedAverage=>"Trung bình có trọng số",_=>"Không tổng hợp"};
    public static List<WorkReportField> Read(string json)
    {
        try {var fields=JsonSerializer.Deserialize<List<WorkReportField>>(json)??[];Validate(fields);return fields.OrderBy(f=>f.Order).ThenBy(f=>f.Key).ToList();}
        catch(JsonException){throw new RequestRuleException("Biểu mẫu báo cáo không hợp lệ.");}
    }
    public static void Validate(IReadOnlyList<WorkReportField> fields)
    {
        if(fields.Count>30 || fields.Any(f=>f==null || f.SourceNodeKeys==null || f.SourceTaskIds==null) || fields.Select(f=>f.Key).Distinct(StringComparer.Ordinal).Count()!=fields.Count || fields.Select(WorkReportSourcePolicy.Code).Distinct(StringComparer.Ordinal).Count()!=fields.Count)throw new RequestRuleException("Biểu mẫu tối đa 30 trường, ID và mã chỉ tiêu không được trùng.");
        foreach(var f in fields){
            if(!string.IsNullOrWhiteSpace(f.SourceWeightCode) && !Regex.IsMatch(f.SourceWeightCode,"^[a-zA-Z][a-zA-Z0-9_]{0,63}$"))throw new RequestRuleException("Mã trường trọng số không hợp lệ.");
            if(f.IndicatorCode!=null && !Regex.IsMatch(f.IndicatorCode,"^[a-zA-Z][a-zA-Z0-9_]{0,63}$") || f.Description?.Length>1000 || f.Help?.Length>1000 || f.DefaultValue?.Length>4000 ||
                f.Min>f.Max || f.MinLength is <0 or >4000 || f.MaxLength is <0 or >4000 || f.MinLength>f.MaxLength || f.Precision is <0 or >10 || f.SourceWeight is <=0 or >100000 ||
                !Enum.IsDefined(f.InputSource) || !Enum.IsDefined(f.SourceScope) || !Enum.IsDefined(f.SourceCondition) || f.SourceNodeKeys.Length>100 || f.SourceTaskIds.Length>100 ||
                f.InputSource==WorkReportInputSource.Aggregate && (f.Aggregate==WorkReportAggregate.None || string.IsNullOrWhiteSpace(f.SourceCode) || !Regex.IsMatch(f.SourceCode,"^[a-zA-Z][a-zA-Z0-9_]{0,63}$")))
                throw new RequestRuleException("Ràng buộc hoặc nguồn tổng hợp của trường báo cáo không hợp lệ.");
            if(f.Key==null || !Regex.IsMatch(f.Key,"^[a-zA-Z][a-zA-Z0-9_]{0,63}$") || string.IsNullOrWhiteSpace(f.Name) || f.Name.Length>120 || f.Unit?.Length>30 || f.Options?.Length>8000 || !Enum.IsDefined(f.Type) || !Enum.IsDefined(f.Aggregate) || f.Order is <0 or >1000)
                throw new RequestRuleException("Tên, mã, kiểu hoặc thứ tự trường báo cáo không hợp lệ.");
            if(f.Aggregate is not (WorkReportAggregate.None or WorkReportAggregate.Count) && !Numeric(f.Type))throw new RequestRuleException("Chỉ trường số, tiền và phần trăm được tính tổng, trung bình, lớn nhất hoặc nhỏ nhất.");
            if(f.Type is WorkReportFieldType.Choice or WorkReportFieldType.MultiChoice && (Choices(f).Length is <1 or >100 || Choices(f).Any(o=>o.Length>80)))throw new RequestRuleException("Trường lựa chọn cần 1–100 giá trị, mỗi giá trị tối đa 80 ký tự.");
            f.Name=f.Name.Trim();f.Unit=f.Unit?.Trim();
        }
        if(JsonSerializer.Serialize(fields).Length>32768)throw new RequestRuleException("Biểu mẫu vượt dung lượng cho phép.");
    }
    public static string[] Choices(WorkReportField f)=> (f.Options??"").Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToArray();
    public static async Task<Dictionary<string,string?>> Values(ApplicationDbContext db,int taskId,IReadOnlyList<WorkReportField> fields,IReadOnlyList<WorkReportValueInput> input,CancellationToken ct)
    {
        if(input.Count>30 || input.Select(v=>v.Key).Distinct(StringComparer.Ordinal).Count()!=input.Count || input.Any(v=>fields.All(f=>f.Key!=v.Key)))throw new RequestRuleException("Dữ liệu báo cáo không thuộc biểu mẫu hiện tại.");
        var result=new Dictionary<string,string?>();var files=new HashSet<long>();
        foreach(var f in fields){
            if(f.InputSource==WorkReportInputSource.Aggregate){if(input.Any(v=>v.Key==f.Key && !string.IsNullOrEmpty(v.Value)))throw new RequestRuleException("Không nhập trực tiếp trường tổng hợp.");continue;}
            var raw=input.SingleOrDefault(v=>v.Key==f.Key)?.Value?.Trim();
            if(string.IsNullOrEmpty(raw)){if(f.Required)throw new RequestRuleException("Nhập trường bắt buộc: "+f.Name);result[f.Key]=null;continue;}
            if(raw.Length>4000)throw new RequestRuleException("Nội dung trường quá dài: "+f.Name);
            if(raw.Length<(f.MinLength??0) || raw.Length>(f.MaxLength??4000))throw new RequestRuleException("Độ dài không hợp lệ: "+f.Name);
            if(Numeric(f.Type)){
                if(!decimal.TryParse(raw,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number) || number is < -1_000_000_000_000_000m or > 1_000_000_000_000_000m || f.Type==WorkReportFieldType.Percentage && number is <0 or >100)throw new RequestRuleException("Giá trị số không hợp lệ: "+f.Name);
                if(number<f.Min || number>f.Max || f.Precision.HasValue && decimal.Round(number,f.Precision.Value)!=number)throw new RequestRuleException("Giới hạn hoặc độ chính xác không hợp lệ: "+f.Name);
                raw=number.ToString(CultureInfo.InvariantCulture);
            }else if(f.Type==WorkReportFieldType.Date){if(!DateOnly.TryParseExact(raw,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw new RequestRuleException("Ngày không hợp lệ: "+f.Name);}
            else if(f.Type==WorkReportFieldType.Choice){if(!Choices(f).Contains(raw,StringComparer.Ordinal) || Choices(f).Any(o=>o.Length>80))throw new RequestRuleException("Lựa chọn không hợp lệ: "+f.Name);}
            else if(f.Type==WorkReportFieldType.MultiChoice){var selected=raw.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);if(selected.Distinct().Count()!=selected.Length || selected.Any(v=>!Choices(f).Contains(v)))throw new RequestRuleException("Lựa chọn không hợp lệ: "+f.Name);raw=string.Join('\n',selected);}
            else if(f.Type==WorkReportFieldType.Boolean && raw is not ("true" or "false"))throw new RequestRuleException("Chọn Có hoặc Không: "+f.Name);
            else if(f.Type==WorkReportFieldType.DateTime && !System.DateTime.TryParseExact(raw,"yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw new RequestRuleException("Ngày giờ không hợp lệ: "+f.Name);
            else if(f.Type==WorkReportFieldType.Email && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(raw))throw new RequestRuleException("Email không hợp lệ: "+f.Name);
            else if(f.Type==WorkReportFieldType.Url && (!Uri.TryCreate(raw,UriKind.Absolute,out var url) || url.Scheme is not ("https" or "http")))throw new RequestRuleException("Đường dẫn phải dùng https hoặc http: "+f.Name);
            else if(f.Type==WorkReportFieldType.File){if(!long.TryParse(raw,out var id) || id<1)throw new RequestRuleException("Chọn tệp đính kèm hợp lệ.");files.Add(id);}
            result[f.Key]=raw;
        }
        if(files.Count>0 && await db.WorkTaskAttachments.CountAsync(a=>files.Contains(a.Id) && a.WorkTaskId==taskId && !a.IsArchived,ct)!=files.Count)throw new RequestRuleException("Tệp không còn hoạt động hoặc không thuộc công việc này.");
        if(JsonSerializer.Serialize(result).Length>65536)throw new RequestRuleException("Báo cáo vượt dung lượng cho phép.");
        return result;
    }
    public static async Task SaveSchema(ApplicationDbContext db,WorkTask root,int actor,WorkReportFormModel form,CancellationToken ct)
    {
        Validate(form.Fields);
        if(form.Fields.Count==0 && WorkTaskWorkflowPolicy.Rules(root).ReportRequired==true)throw new RequestRuleException("Không thể bỏ biểu mẫu khi công việc đang bắt buộc nộp báo cáo.");
        if(form.ApplyToChildren && form.Fields.Any(f=>f.InputSource==WorkReportInputSource.Aggregate))throw new RequestRuleException("Không áp dụng cùng cấu hình tổng hợp vào mọi việc con. Chọn nguồn riêng cho từng công việc.");
        foreach(var field in form.Fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate)){
            var descendantIds=WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t=>!t.IsArchived),root.Id);
            var sources=await WorkWorkspaceAccess.Readable(db,actor).Where(t=>descendantIds.Contains(t.Id)).Include(t=>t.ReportSchema).ToListAsync(ct);
            if(field.SourceTaskIds.Length==0)field.SourceTaskIds=sources.Where(t=>field.SourceScope==WorkReportSourceScope.Children?t.ParentTaskId==root.Id:field.SourceScope==WorkReportSourceScope.Leaves?!sources.Any(c=>c.ParentTaskId==t.Id):field.SourceNodeKeys.Contains(t.Id)).Select(t=>t.Id).ToArray();
            if(field.SourceTaskIds.Length==0 || field.SourceTaskIds.Any(id=>sources.All(t=>t.Id!=id)))throw new RequestRuleException("Nguồn tổng hợp phải nằm trong cây và trong quyền xem.");
            foreach(var source in sources.Where(t=>field.SourceTaskIds.Contains(t.Id))){
                if(source.ReportSchema==null || !Read(source.ReportSchema.SchemaJson).Any(f=>WorkReportSourcePolicy.Code(f)==field.SourceCode && f.Type==field.Type && f.Unit==field.Unit))throw new RequestRuleException("Nguồn không tương thích mã chỉ tiêu, kiểu hoặc đơn vị.");
                if(!string.IsNullOrWhiteSpace(field.SourceWeightCode) && !Read(source.ReportSchema.SchemaJson).Any(f=>WorkReportSourcePolicy.Code(f)==field.SourceWeightCode && Numeric(f.Type)))throw new RequestRuleException("Trường trọng số không có trong công việc nguồn.");
            }
        }
        var tasks=new List<WorkTask>{root};
        if(form.ApplyToChildren){
            var ids=WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t=>!t.IsArchived),root.Id);
            tasks.AddRange(await WorkWorkspaceAccess.Writable(db,actor).Where(t=>ids.Contains(t.Id) && t.CreatedByEmployeeId==actor && t.WorkspaceId==root.WorkspaceId).OrderBy(t=>t.Id).Take(100).ToListAsync(ct));
            if(tasks.Count>100)throw new RequestRuleException("Chỉ áp dụng biểu mẫu cho tối đa 100 công việc mỗi lần.");
        }
        var keys=tasks.Select(t=>t.Id).ToArray();
        if(await db.WorkTaskOperationalRequests.AnyAsync(r=>keys.Contains(r.WorkTaskId) && r.Status==WorkOperationalStatus.Pending,ct))throw new RequestRuleException("Xử lý yêu cầu đang chờ trước khi đổi biểu mẫu.");
        var schemas=await db.WorkTaskReportSchemas.Where(s=>keys.Contains(s.WorkTaskId)).ToDictionaryAsync(s=>s.WorkTaskId,ct);
        var json=JsonSerializer.Serialize(form.Fields.OrderBy(f=>f.Order).ThenBy(f=>f.Key));
        foreach(var task in tasks){
            WorkTaskWorkflowPolicy.StructureChange(task);
            if(!schemas.TryGetValue(task.Id,out var schema)){schema=new(){Task=task,CreatedByEmployeeId=actor};db.WorkTaskReportSchemas.Add(schema);}else schema.Version++;
            var before=schema.SchemaJson;schema.SchemaJson=json;schema.UpdatedAtUtc=DateTime.UtcNow;task.UpdatedAtUtc=DateTime.UtcNow;
            db.WorkTaskHistories.Add(new(){WorkTaskId=task.Id,ActorEmployeeId=actor,Action="ReportFormChanged",BeforeJson=before,AfterJson=json});
        }
        await db.SaveChangesAsync(ct);
    }
    public static async Task ValidateCompletion(ApplicationDbContext db,int taskId,CancellationToken ct,int? actor=null)
    {
        var schema=await db.WorkTaskReportSchemas.AsNoTracking().SingleOrDefaultAsync(s=>s.WorkTaskId==taskId,ct);
        if(schema==null)return;
        var task=await db.WorkTasks.AsNoTracking().SingleAsync(t=>t.Id==taskId,ct);
        if(!(WorkTaskWorkflowPolicy.Rules(task).ReportRequired??Read(schema.SchemaJson).Any(f=>f.Required)))return;
        var submission=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>s.WorkTaskId==taskId && s.SchemaVersion==schema.Version).OrderByDescending(s=>s.Id).FirstOrDefaultAsync(ct);
        if(submission==null)throw new RequestRuleException("Cần nộp đủ báo cáo theo biểu mẫu trước khi hoàn thành hoặc gửi nghiệm thu.");
        if(actor.HasValue){var fields=Read(schema.SchemaJson);var calculated=await WorkReportCalculation.Calculate(db,taskId,actor.Value,fields,ct);if(fields.Any(f=>f.Required && f.InputSource==WorkReportInputSource.Aggregate && calculated.GetValueOrDefault(f.Key)==null))throw new RequestRuleException("Nguồn tổng hợp chưa đủ dữ liệu để hoàn thành.");}
    }
    public static async Task<List<WorkReportAggregateRow>> Aggregate(ApplicationDbContext db,WorkTask root,int actor,CancellationToken ct)
    {
        var readable=WorkWorkspaceAccess.Readable(db,actor);
        var descendants=WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t=>!t.IsArchived),root.Id);
        var allowed=readable.Where(t=>descendants.Contains(t.Id));
        var ids=readable.Select(t=>t.Id);
        // Aggregate raw reports from visible leaves once; never sum a parent's already-derived value.
        var latestIds=await allowed.Where(t=>!t.Children.Any(c=>ids.Contains(c.Id))).Select(t=>db.WorkTaskReportSubmissions.Where(s=>s.WorkTaskId==t.Id).OrderByDescending(s=>s.Id).Select(s=>(long?)s.Id).FirstOrDefault()).Where(id=>id!=null).Take(501).ToListAsync(ct);
        if(latestIds.Count>500)throw new RequestRuleException("Báo cáo vượt 500 công việc lá. Hãy chọn một nhánh nhỏ hơn.");
        var reports=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>latestIds.Contains(s.Id)).Select(s=>new{s.SchemaJson,s.ValuesJson}).ToListAsync(ct);
        var parsed=reports.Select(r=>(Fields:Read(r.SchemaJson),Values:JsonSerializer.Deserialize<Dictionary<string,string?>>(r.ValuesJson)??[])).ToList();
        var schema=await db.WorkTaskReportSchemas.AsNoTracking().Where(s=>s.WorkTaskId==root.Id).Select(s=>s.SchemaJson).SingleOrDefaultAsync(ct);
        var fields=schema==null?parsed.SelectMany(p=>p.Fields).GroupBy(f=>f.Key).Where(g=>g.Select(f=>(f.Type,f.Unit,f.Aggregate)).Distinct().Count()==1).Select(g=>g.First()).ToList():Read(schema);
        var calculated=await WorkReportCalculation.Calculate(db,root.Id,actor,fields,ct);
        var abstractSourceIds=fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate).SelectMany(f=>f.SourceTaskIds).Distinct().ToArray();
        var visibleSources=abstractSourceIds.Length==0?[]:await allowed.Where(t=>abstractSourceIds.Contains(t.Id)).Select(t=>t.Id).ToListAsync(ct);
        var rows=new List<WorkReportAggregateRow>();
        foreach(var field in fields.Where(f=>f.Aggregate!=WorkReportAggregate.None)){
            if(field.InputSource==WorkReportInputSource.Aggregate){rows.Add(new(field.Key,field.Name,field.Unit,field.Aggregate,decimal.TryParse(calculated.GetValueOrDefault(field.Key),NumberStyles.Number,CultureInfo.InvariantCulture,out var computed)?computed:null,field.SourceTaskIds.Count(visibleSources.Contains)));continue;}
            var values=parsed.Where(p=>p.Fields.Any(f=>f.Key==field.Key && f.Type==field.Type && f.Unit==field.Unit)).Select(p=>p.Values.GetValueOrDefault(field.Key)).Where(v=>!string.IsNullOrWhiteSpace(v)).ToArray();
            var numbers=values.Where(v=>decimal.TryParse(v,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out _)).Select(v=>decimal.Parse(v!,CultureInfo.InvariantCulture)).ToArray();
            decimal? value=field.Aggregate==WorkReportAggregate.Count?values.Length:numbers.Length==0?null:field.Aggregate switch {WorkReportAggregate.Sum=>numbers.Sum(),WorkReportAggregate.Average=>numbers.Average(),WorkReportAggregate.Maximum=>numbers.Max(),WorkReportAggregate.Minimum=>numbers.Min(),_=>null};
            rows.Add(new(field.Key,field.Name,field.Unit,field.Aggregate,value,values.Length));
        }
        return rows;
    }
}
