using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed partial class ExecutiveDashboardService(ApplicationDbContext db, PermissionService permissions,
    PersonalAttendanceReport attendance,Payroll.PayrollReportingService payrollReporting,IConfiguration configuration)
{
    public static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    { ["personnel"]="Nhân sự", ["attendance"]="Chấm công", ["work"]="Công việc", ["payroll"]="Tiền lương",
      ["requests"]="Đơn từ", ["reports"]="Báo cáo cơ sở", ["alerts"]="Cảnh báo điều hành" };
    public static readonly IReadOnlyDictionary<string, string> MetricGroups = new Dictionary<string, string>
    { ["employees"]="personnel", ["present"]="attendance", ["attendance"]="attendance", ["inProgress"]="work",
      ["overdue"]="work", ["onTime"]="work", ["payroll"]="payroll", ["requests"]="requests", ["reports"]="reports" };
    public static string Permission(string group) => Groups.ContainsKey(group)
        ? "ExecutiveDashboard." + char.ToUpperInvariant(group[0]) + group[1..] : throw new RequestRuleException("Nhóm dữ liệu không hợp lệ.");
    public static ExecutiveFilter Normalize(ExecutiveFilter filter, DateTime utc)
    {
        var today=DateOnly.FromDateTime(utc.AddHours(7)); var from=filter.From??new DateOnly(today.Year,today.Month,1);
        var to=filter.To??new DateOnly(today.Year,today.Month,1).AddMonths(1).AddDays(-1);
        if(from.Year<2000 || to.Year>2099 || to<from || to.DayNumber-from.DayNumber>365 || filter.BranchId is <=0 ||
           filter.DepartmentId is <=0 || filter.TemplateId is <=0 || filter.ScheduleId is <=0 || filter.Page is <1 or >100000)
            throw new RequestRuleException("Chọn khoảng thời gian tối đa một năm và bộ lọc hợp lệ.");
        var asOf=filter.AsOf??utc;
        if(asOf>utc.AddMinutes(1) || asOf<utc.AddHours(-2)) throw new RequestRuleException("Mốc dữ liệu đã hết hạn. Vui lòng làm mới dashboard.");
        return filter with {From=from,To=to,AsOf=DateTime.SpecifyKind(asOf,DateTimeKind.Utc)};
    }
    public static decimal? Rate(decimal numerator, decimal denominator) => denominator>0?Math.Round(100m*numerator/denominator,2):null;
    private int ApprovalWarningDays=>Math.Clamp(configuration.GetValue<int?>("ExecutiveDashboard:ApprovalWarningDays")??7,1,365);
    private static string FilterQuery(ExecutiveFilter f)=>QueryString.Create(new Dictionary<string,string?>
    { ["from"]=f.From?.ToString("yyyy-MM-dd"),["to"]=f.To?.ToString("yyyy-MM-dd"),["branchId"]=f.BranchId?.ToString(),["departmentId"]=f.DepartmentId?.ToString(),
      ["templateId"]=f.TemplateId?.ToString(),["scheduleId"]=f.ScheduleId?.ToString(),["asOf"]=f.AsOf?.ToString("O",System.Globalization.CultureInfo.InvariantCulture) }).ToString();
    private static DateOnly Today(ExecutiveFilter f)=>DateOnly.FromDateTime(f.AsOf!.Value.AddHours(7));
    private static DateTime UtcStart(DateOnly date)=>date.ToDateTime(TimeOnly.MinValue).AddHours(-7);
    private static DateOnly Month(DateOnly date)=>new(date.Year,date.Month,1);
    private static DateOnly EffectiveEnd(ExecutiveFilter f)=>f.To!.Value<Today(f)?f.To.Value:Today(f);
    private static (DateOnly From,DateOnly To) Previous(ExecutiveFilter f)
    {var length=Math.Max(1,EffectiveEnd(f).DayNumber-f.From!.Value.DayNumber+1);return(f.From.Value.AddDays(-length),f.From.Value.AddDays(-1));}
    private async Task<PermissionScopeSnapshot> Scope(string user,string code,CancellationToken ct) =>
        await permissions.GetScopeAsync(user,code,ct)??throw new UnauthorizedAccessException();
    private async Task<PermissionScopeSnapshot[]> Scopes(string user,string group,string source,CancellationToken ct) =>
        [await Scope(user,"ExecutiveDashboard.View",ct),await Scope(user,Permission(group),ct),await Scope(user,source,ct)];
    private static IQueryable<T> Apply<T>(IQueryable<T> query,IEnumerable<PermissionScopeSnapshot> scopes,
        Expression<Func<T,int?>> employee,Expression<Func<T,int?>> branch,Expression<Func<T,int?>> department)
    {foreach(var scope in scopes)query=query.Where(scope.V2Scope?.Predicate(employee,branch,department)??(_=>false));return query;}
    private IQueryable<Employee> People(ExecutiveFilter f,PermissionScopeSnapshot[] scopes) =>
        Apply(db.Employees.AsNoTracking(),scopes,e=>e.EmployeeID,e=>e.BranchID,e=>e.DepartmentID)
            .Where(e=>(f.BranchId==null||e.BranchID==f.BranchId)&&(f.DepartmentId==null||e.DepartmentID==f.DepartmentId));
    private async Task<IQueryable<WorkTask>> Tasks(string user,ExecutiveFilter f,string group,bool report,CancellationToken ct)
    {
        var source=await Scope(user,"WorkManagement.View",ct);
        var scopes=await Scopes(user,group,report?"WorkReports.View":"WorkManagement.View",ct);
        var query=Apply(WorkTaskAnalyticsQuery.Allowed(db,source),scopes,t=>t.AssignedToEmployeeId,t=>t.BranchId,t=>t.DepartmentId)
            .Where(t=>(f.BranchId==null||t.BranchId==f.BranchId)&&(f.DepartmentId==null||t.DepartmentId==f.DepartmentId)&&t.CreatedAtUtc<=f.AsOf);
        if(report && source.EmployeeId is int employee)
        {
            if(!await permissions.AllowsAsync(user,"PersonalWorkTasks.View",new(employee),ct))throw new UnauthorizedAccessException();
            if(!await permissions.AllowsAsync(user,"PersonalWorkTasks.SharedView",new(employee),ct))query=query.Where(t=>t.WorkspaceId==null);
            query=query.Where(t=>t.WorkspaceId==null || t.Workspace!.OwnerEmployeeId==employee ||
                t.Workspace.Members.Any(m=>m.EmployeeId==employee&&m.IsActive&&m.Role==WorkWorkspaceRole.Manager)||t.Workspace.Settings.MembersCanViewReports);
        }
        // Unlinked SuperAdmin observes public work only, exactly as WorkManagement does.
        if(report && source.EmployeeId is null && !source.SystemWorkObserver)query=query.Where(_=>false);
        return query;
    }
    private async Task ValidateScope(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var scope=await Scope(user,"ExecutiveDashboard.View",ct);
        if(f.BranchId.HasValue && scope.V2Scope is {} v && v.Kind is not (Models.AuthorizationV2.DataScopeV2.All or Models.AuthorizationV2.DataScopeV2.Self) &&
           (v.Kind==Models.AuthorizationV2.DataScopeV2.CustomBranches?!v.CustomBranches.Contains(f.BranchId.Value):v.BranchId!=f.BranchId))throw new UnauthorizedAccessException();
        if(f.DepartmentId.HasValue && scope.V2Scope is {Kind:Models.AuthorizationV2.DataScopeV2.OwnDepartment} own && own.DepartmentId!=f.DepartmentId)throw new UnauthorizedAccessException();
    }
    public async Task<ExecutivePage> Page(string user,ExecutiveFilter filter,CancellationToken ct)
    {
        var f=Normalize(filter,DateTime.UtcNow);await ValidateScope(user,f,ct);var scope=await Scope(user,"ExecutiveDashboard.View",ct);
        var branches=db.Branches.AsNoTracking();var s=scope.V2Scope!;
        if(!scope.Company)branches=s.Kind==Models.AuthorizationV2.DataScopeV2.CustomBranches?branches.Where(b=>s.CustomBranches.Contains(b.BranchId)):
            s.Kind==Models.AuthorizationV2.DataScopeV2.Self?branches.Where(b=>db.Employees.Any(e=>e.EmployeeID==s.EmployeeId&&e.BranchID==b.BranchId)):branches.Where(b=>b.BranchId==s.BranchId);
        var branchOptions=await branches.InDisplayOrder().Select(b=>new ExecutiveOption(b.BranchId,b.BranchName)).ToArrayAsync(ct);
        var departments=db.Departments.AsNoTracking();
        if(!scope.Company){var ids=People(f,[scope]).Where(e=>e.DepartmentID!=null).Select(e=>e.DepartmentID);departments=departments.Where(d=>ids.Contains(d.DepartmentId));}
        var departmentOptions=await departments.OrderBy(d=>d.DepartmentName).Select(d=>new ExecutiveOption(d.DepartmentId,d.DepartmentName)).ToArrayAsync(ct);
        var allowed=new List<string>();foreach(var group in Groups.Keys)if(await permissions.GetScopeAsync(user,Permission(group),ct)!=null)allowed.Add(group);
        var row=await db.WorkUserPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==user,ct);
        return new(f,branchOptions,departmentOptions,allowed,Hidden(row?.ManagementDashboardJson),row==null?"":Convert.ToBase64String(row.RowVersion));
    }
    public static string[] Hidden(string? json)
    {try{return(JsonNode.Parse(json??"{}")?["executive"]?["hidden"]?.Deserialize<string[]>()??[]).Where(g=>!string.IsNullOrWhiteSpace(g)&&(Groups.ContainsKey(g)||g=="comparison")).Distinct().ToArray();}catch(Exception error) when(error is JsonException or InvalidOperationException){return [];}}
    public static string MergePreference(string? json,string[] hidden)
    {
        if(hidden==null||hidden.Length>8||hidden.Any(g=>string.IsNullOrWhiteSpace(g)||!Groups.ContainsKey(g)&&g!="comparison"))throw new RequestRuleException("Cấu hình dashboard không hợp lệ.");
        JsonObject root;try{root=JsonNode.Parse(json??"{}") as JsonObject??new();}catch(JsonException){root=new();}
        root["executive"]=JsonSerializer.SerializeToNode(new{hidden=hidden.Distinct().ToArray()});var result=root.ToJsonString();
        if(result.Length>16000)throw new RequestRuleException("Cấu hình vượt dung lượng lưu trữ.");return result;
    }
    public async Task<string> SavePreference(string user,ExecutivePreferenceForm form,CancellationToken ct)
    {
        await Scope(user,"ExecutiveDashboard.View",ct);var row=await db.WorkUserPreferences.SingleOrDefaultAsync(p=>p.UserId==user,ct);
        if((row==null?"":Convert.ToBase64String(row.RowVersion))!=form.RowVersion)throw new DbUpdateConcurrencyException();
        if(row==null){row=new(){UserId=user};db.WorkUserPreferences.Add(row);}
        row.ManagementDashboardJson=MergePreference(row.ManagementDashboardJson,form.Hidden);
        await db.SaveChangesAsync(ct);return Convert.ToBase64String(row.RowVersion);
    }
    public async Task<ExecutiveBlock> Block(string user,string group,ExecutiveFilter filter,CancellationToken ct)
    {
        var f=Normalize(filter,DateTime.UtcNow);await ValidateScope(user,f,ct);await Scope(user,Permission(group),ct);
        return group switch {"personnel"=>await Personnel(user,f,ct),"attendance"=>await Attendance(user,f,ct),"work"=>await Work(user,f,ct),
            "payroll"=>await Payroll(user,f,ct),"requests"=>await Requests(user,f,ct),"reports"=>await Reports(user,f,ct),"alerts"=>await Alerts(user,f,ct),_=>throw new RequestRuleException("Nhóm không hợp lệ.")};
    }
    private static ExecutiveBlock New(string group,ExecutiveFilter f)=>new(){Group=group,AsOf=f.AsOf!.Value};
    private static ExecutiveChart Chart(string key,string title,string type,IEnumerable<string> labels,string series,IEnumerable<decimal?> values,string? note=null)=>
        new(key,title,type,labels.ToArray(),[new(series,values.ToArray())],note);
}
