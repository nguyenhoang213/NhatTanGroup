using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed partial class WorkTaskAnalyticsService(ApplicationDbContext db,PermissionService permissions)
{
    public async Task<PermissionScopeSnapshot> Scope(string user,CancellationToken ct)=>
        await permissions.GetScopeAsync(user,"WorkManagement.View",ct)??throw new UnauthorizedAccessException();
    public async Task<WorkAnalyticsPage> Page(string user,WorkAnalyticsFilter filter,CancellationToken ct)
    {
        var scope=await Scope(user,ct);
        if(scope.EmployeeId==null && !scope.SystemWorkObserver)throw new UnauthorizedAccessException();
        var actor=scope.EmployeeId??-1;
        filter=WorkTaskAnalyticsQuery.Normalize(filter,DateTime.UtcNow);
        var pref=await db.WorkUserPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==user,ct);
        var layout=WorkAnalyticsLayout.Read(pref?.ManagementDashboardJson);
        filter=filter with{Tab=filter.Tab??layout.Tab};
        var archiveScope=scope.SystemWorkObserver?null:await permissions.GetScopeAsync(user,"WorkManagement.Delete",ct);
        if(filter.IncludeArchived && archiveScope==null)throw new UnauthorizedAccessException();
        var allowed=WorkTaskAnalyticsQuery.Allowed(db,scope,filter.IncludeArchived,archiveScope);
        var q=WorkTaskAnalyticsQuery.Apply(db,allowed,filter);
        var model=new WorkAnalyticsPage{Filter=filter,Layout=layout,Actor=actor,SystemObserver=scope.SystemWorkObserver,PreferenceVersion=pref==null?"":Convert.ToBase64String(pref.RowVersion)};
        model.CanViewArchived=archiveScope!=null;
        model.CanViewEmptyEmployees=await permissions.GetScopeAsync(user,"Employees.View",ct)!=null;
        await Options(allowed,model,ct);
        var export=await permissions.GetScopeAsync(user,"WorkReports.Export",ct);
        if(scope.EmployeeId.HasValue && export!=null){var exportable=WorkspaceReportQuery.Scope(q,export).Where(t=>t.WorkspaceId==null || !t.Workspace!.IsArchived && (t.Workspace.OwnerEmployeeId==actor || t.Workspace.Members.Any(m=>m.EmployeeId==actor && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || t.Workspace.Settings.MembersCanViewReports && t.Workspace.Settings.MembersCanExport));
            model.CanExport=!await q.AnyAsync(t=>!exportable.Any(e=>e.Id==t.Id),ct);}
        if(filter.Tab=="overview"){
            if(layout.Shows("stats") || layout.Shows("onTime"))model.Summary=await WorkTaskAnalyticsQuery.Summary(q,filter.AsOf!.Value).SingleOrDefaultAsync(ct)??new();
            if(layout.Shows("status")){
                model.Statuses=await WorkTaskAnalyticsQuery.Groups(q,"status",filter.AsOf!.Value).ToListAsync(ct);
                foreach(var g in model.Statuses){var status=(WorkTaskStatus)int.Parse(g.Name);var custom=model.CustomStatuses.FirstOrDefault(s=>s.Id==g.Id && s.Status==status);g.Name=custom?.Name??WorkTaskStatusText.Get(status);g.Color=custom?.Color??StatusColor(status);g.Code=((int)status).ToString();}
            }
            if(layout.Shows("branch"))model.Branches=await Grouped(q,"branch",filter,ct);
            if(layout.Shows("workspace"))model.Workspaces=await Grouped(q,"workspace",filter,ct);
            if(layout.Shows("employee"))model.Employees=await EmployeeGroups(q,filter,ct);
            if(layout.Shows("priority")){
                // Preserve customized workspace priority labels rather than renaming all workspaces alike.
                var priorities=await q.GroupBy(t=>new{t.WorkspaceId,t.Priority}).Select(g=>new{g.Key.WorkspaceId,g.Key.Priority,Count=g.Count()}).ToListAsync(ct);
                model.Priorities=priorities.Select(g=>new WorkAnalyticsGroup{Id=(int)g.Priority,Code=g.WorkspaceId?.ToString()??"0",Total=g.Count,
                    Name=WorkTaskMetadataDisplay.Priority(g.Priority,g.WorkspaceId,model.CustomPriorities),Color=model.CustomPriorities.FirstOrDefault(p=>p.WorkspaceId==g.WorkspaceId && p.Priority==g.Priority)?.Color??PriorityColor(g.Priority)}).ToList();
            }
            if(layout.Shows("overdue")){
                string[] labels=["1–3 ngày","4–7 ngày","8–14 ngày","15–30 ngày","Trên 30 ngày"];
                for(var band=0;band<5;band++)model.Overdue.Add(new(){Id=band,Name=labels[band],Total=await WorkTaskAnalyticsQuery.Apply(db,allowed,filter with{OverdueBand=band},true).CountAsync(ct),Color="#dc2626"});
            }
            if(layout.Shows("timeline"))model.Timeline=await Timeline(WorkTaskAnalyticsQuery.Apply(db,allowed,filter,false),filter,ct);
            if(layout.Shows("attention")){
                var now=filter.AsOf!.Value.AddHours(7);var until=now.AddDays(7);
                model.Attention=await Rows(q.Where(t=>t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled && (t.DueAt<=until || t.Status==WorkTaskStatus.PendingReview)).OrderBy(t=>t.DueAt).ThenBy(t=>t.Id).Take(8),ct);
            }
        }else if(filter.Tab=="all"){
            model.Total=await q.CountAsync(ct);
            if(model.Total==0)return model;
            var selected=Order(q,filter.Sort).Skip((filter.Page-1)*WorkAnalyticsPage.PageSize).Take(WorkAnalyticsPage.PageSize);
            var rows=await Rows(selected,ct);var rowIds=rows.Select(t=>t.Id).ToArray();
            if(rows.Count==0)return model;
            // Traverse IDs/FKs only, then apply the full ACL exactly once before materializing names.
            // A context path is attached only while every intervening parent is visible.
            var ancestors=WorkTaskTreeQuery.Ancestors(db.WorkTasks.AsNoTracking(),db.WorkTasks.Where(t=>rowIds.Contains(t.Id)));
            var context=await Rows(allowed.Where(t=>ancestors.Contains(t.Id) && !rowIds.Contains(t.Id)),ct);
            foreach(var row in context)row.Context=true;
            var map=rows.Concat(context).DistinctBy(t=>t.Id).ToDictionary(t=>t.Id);
            var needed=rowIds.ToHashSet();
            foreach(var row in rows){var parent=row.ParentId;for(var depth=0;parent.HasValue && depth<8 && map.TryGetValue(parent.Value,out var ancestor);depth++){needed.Add(ancestor.Id);parent=ancestor.ParentId;}}
            map=map.Where(p=>needed.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value);
            foreach(var row in map.Values)if(row.ParentId is int parent && map.TryGetValue(parent,out var p))p.Children.Add(row);
            model.Rows=map.Values.Where(t=>t.ParentId==null || !map.ContainsKey(t.ParentId.Value)).ToList();
            await RowMetadata(map.Values,model,user,ct);
        }else if(filter.Tab=="groups"){
            var groups=WorkTaskAnalyticsQuery.Groups(q.Where(t=>t.WorkspaceId!=null),"workspace",filter.AsOf!.Value);
            model.Total=await groups.CountAsync(ct);
            model.Workspaces=await OrderGroups(groups,filter.Sort).Skip((filter.Page-1)*WorkAnalyticsPage.PageSize).Take(WorkAnalyticsPage.PageSize).ToListAsync(ct);
            var ids=model.Workspaces.Select(g=>g.Id!.Value).ToArray();
            var membersAllowed=await permissions.AllowsAsync(user,"PersonalWorkTasks.View",new(actor),ct) && await permissions.AllowsAsync(user,"PersonalWorkTasks.SharedView",new(actor),ct);
            var spaces=await WorkWorkspaceAccess.Memberships(db,actor).AsNoTracking().Where(w=>membersAllowed && ids.Contains(w.Id)).Select(w=>new{w.Id,Owner=w.Owner.LastName+" "+w.Owner.FirstName,Members=w.Members.Count(m=>m.IsActive)+1}).ToListAsync(ct);
            var people=await db.WorkWorkspaceMembers.AsNoTracking().Where(m=>membersAllowed && ids.Contains(m.WorkspaceId) && m.IsActive).Select(m=>new{m.WorkspaceId,m.Role,Name=m.Employee.LastName+" "+m.Employee.FirstName}).ToListAsync(ct);
            foreach(var g in model.Workspaces){var info=spaces.FirstOrDefault(w=>w.Id==g.Id);g.Owner=membersAllowed?info?.Owner:null;g.Members=membersAllowed?info?.Members:null;g.Managers=membersAllowed?string.Join(", ",people.Where(p=>p.WorkspaceId==g.Id && p.Role==WorkWorkspaceRole.Manager).Select(p=>p.Name)):null;
                if(membersAllowed)model.WorkspaceMembers[g.Id!.Value]=people.Where(p=>p.WorkspaceId==g.Id).Select(p=>p.Name).Prepend(g.Owner??"").ToList();}
            var subgroups=await db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId!=null && ids.Contains(g.WorkspaceId.Value) && !g.IsArchived).OrderBy(g=>g.SortOrder).Select(g=>new{g.WorkspaceId,g.Id,g.Name}).ToListAsync(ct);
            model.WorkspaceGroups=subgroups.GroupBy(g=>g.WorkspaceId!.Value).ToDictionary(g=>g.Key,g=>g.Select(s=>new WorkAnalyticsOption(s.Id,s.Name)).ToList());
        }else{
            var groups=EmployeeQuery(q,filter.Role,filter.AsOf!.Value);
            if(filter.IncludeEmptyEmployees){
                var employeeScope=await permissions.GetScopeAsync(user,"Employees.View",ct)??throw new UnauthorizedAccessException();
                var people=db.Employees.AsNoTracking();
                if(scope.V2Scope==null || employeeScope.V2Scope==null)throw new UnauthorizedAccessException();
                people=people.Where(scope.V2Scope.Predicate<Employee>(e=>e.EmployeeID,e=>e.BranchID,e=>e.DepartmentID))
                    .Where(employeeScope.V2Scope.Predicate<Employee>(e=>e.EmployeeID,e=>e.BranchID,e=>e.DepartmentID));
                if(filter.BranchIds.Length>0)people=people.Where(e=>filter.BranchIds.Contains(e.BranchID??0));
                if(filter.DepartmentIds.Length>0)people=people.Where(e=>filter.DepartmentIds.Contains(e.DepartmentID??0));
                if(filter.PositionIds.Length>0)people=people.Where(e=>filter.PositionIds.Contains(e.PositionID??0));
                if(!string.IsNullOrWhiteSpace(filter.Keyword))people=people.Where(e=>(e.LastName+" "+e.FirstName).Contains(filter.Keyword) || e.EmployeeCode.Contains(filter.Keyword));
                var empty=people.Where(e=>!groups.Any(g=>g.Id==e.EmployeeID)).Select(e=>new WorkAnalyticsGroup{Id=e.EmployeeID,Name=e.LastName+" "+e.FirstName});
                // Shape projection before UNION so SQL can combine aggregate rows and empty employees.
                var material=await groups.ToListAsync(ct);material.AddRange(await empty.ToListAsync(ct));
                model.Total=material.Count;model.Employees=SortGroups(material,filter.Sort).Skip((filter.Page-1)*WorkAnalyticsPage.PageSize).Take(WorkAnalyticsPage.PageSize).ToList();
            }else{model.Total=await groups.CountAsync(ct);model.Employees=await OrderGroups(groups,filter.Sort).Skip((filter.Page-1)*WorkAnalyticsPage.PageSize).Take(WorkAnalyticsPage.PageSize).ToListAsync(ct);}
            await EmployeeMetadata(model.Employees,ct);
        }
        return model;
    }
    public async Task<string> Save(string user,WorkAnalyticsPreferenceForm form,CancellationToken ct)
    {
        var scope=await Scope(user,ct);if(scope.EmployeeId==null && !scope.SystemWorkObserver)throw new UnauthorizedAccessException();var layout=WorkAnalyticsLayout.Parse(form.Configuration);
        return await WorkDashboardPreferences.Save(db,user,form,false,ct);
    }
    public static string StatusColor(WorkTaskStatus status)=>status switch{WorkTaskStatus.Completed=>"#16a34a",WorkTaskStatus.InProgress=>"#2563eb",WorkTaskStatus.PendingReview=>"#9333ea",WorkTaskStatus.Blocked=>"#dc2626",WorkTaskStatus.OnHold=>"#d97706",_=>"#64748b"};
    public static string PriorityColor(WorkTaskPriority priority)=>priority switch{WorkTaskPriority.Urgent=>"#dc2626",WorkTaskPriority.High=>"#d97706",WorkTaskPriority.Normal=>"#2563eb",_=>"#64748b"};
    private static IOrderedQueryable<WorkTask> Order(IQueryable<WorkTask> q,string sort)=>sort switch{"name"=>q.OrderBy(t=>t.Title).ThenBy(t=>t.Id),"due"=>q.OrderBy(t=>t.DueAt==null).ThenBy(t=>t.DueAt).ThenBy(t=>t.Id),"priority"=>q.OrderByDescending(t=>t.Priority).ThenBy(t=>t.Id),_=>q.OrderByDescending(t=>t.CreatedAtUtc).ThenBy(t=>t.Id)};
    private static IOrderedQueryable<WorkAnalyticsGroup> OrderGroups(IQueryable<WorkAnalyticsGroup> q,string sort)=>sort switch{"total"=>q.OrderByDescending(g=>g.Total).ThenBy(g=>g.Id),"overdue"=>q.OrderByDescending(g=>g.Overdue).ThenBy(g=>g.Id),"completion"=>q.OrderByDescending(g=>g.Total==0?0:100m*g.Completed/g.Total).ThenBy(g=>g.Id),_=>q.OrderBy(g=>g.Name).ThenBy(g=>g.Id)};
    private static IEnumerable<WorkAnalyticsGroup> SortGroups(IEnumerable<WorkAnalyticsGroup> q,string sort)=>sort switch{"total"=>q.OrderByDescending(g=>g.Total),"overdue"=>q.OrderByDescending(g=>g.Overdue),"completion"=>q.OrderByDescending(g=>g.CompletionRate),_=>q.OrderBy(g=>g.Name)};
    private static Task<List<WorkAnalyticsGroup>> Grouped(IQueryable<WorkTask> q,string dimension,WorkAnalyticsFilter f,CancellationToken ct)=>OrderGroups(WorkTaskAnalyticsQuery.Groups(q,dimension,f.AsOf!.Value),f.Sort).ToListAsync(ct);
}
