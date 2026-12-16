using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

// RAM-only visual fixture. The website service and SQL are checked separately against existing data.
internal static class WorkAnalyticsFixture
{
    public static WorkAnalyticsPage Page(HttpContext http)
    {
        var query=http.Request.Query;
        if(query.ContainsKey("observer"))http.Session.SetString("wa-observer",query["observer"]=="1"?"1":"0");
        int[] Ids(string key)=>query[key].Select(s=>int.Parse(s!)).ToArray();
        DateOnly? Date(string key)=>DateOnly.TryParse(query[key],out var d)?d:null;
        var layout=WorkAnalyticsLayout.Read(http.Session.GetString("wa-layout"));
        var filter=WorkTaskAnalyticsQuery.Normalize(new(){Tab=query["tab"].FirstOrDefault()??layout.Tab,DatePreset=query["datePreset"].FirstOrDefault()??"thisMonth",FromDate=Date("fromDate"),ToDate=Date("toDate"),DateBasis=query["dateBasis"].FirstOrDefault()??"activity",Keyword=query["keyword"],
            BranchIds=Ids("branchIds"),WorkspaceIds=Ids("workspaceIds"),EmployeeIds=Ids("employeeIds"),CreatorIds=Ids("creatorIds"),CustomStatusIds=Ids("customStatusIds"),
            Statuses=query["statuses"].Select(s=>Enum.Parse<WorkTaskStatus>(s!)).ToArray(),Priorities=query["priorities"].Select(s=>Enum.Parse<WorkTaskPriority>(s!)).ToArray(),
            PersonId=int.TryParse(query["personId"],out var person)?person:null,OverdueBand=int.TryParse(query["overdueBand"],out var band)?band:null,
            Metric=query["metric"].FirstOrDefault()??"all",Page=int.TryParse(query["page"],out var p)?p:1,GroupView=query["groupView"].FirstOrDefault()??"list",Role=query["role"].FirstOrDefault()??"assignee"},DateTime.UtcNow);
        var now=filter.AsOf!.Value;var local=now.AddHours(7);
        Employee Employee(int id)=>new(){EmployeeID=id,EmployeeCode="NV00"+id,LastName=id==1?"Nguyễn":"Trần",FirstName=id==1?"Hoàng":"Linh",BranchID=id,Branch=new(){BranchId=id,BranchName=id==1?"Nhật Tân":"Hà Nội"},DepartmentID=1,Department=new(){DepartmentId=1,DepartmentName="Văn phòng"}};
        var all=Enumerable.Range(1,32).Select(i=>{
            var e=Employee(i%2+1);var status=(WorkTaskStatus)(i%7);var due=i%9==0?(DateTime?)null:local.Date.AddDays(i%12-8).AddHours(17);
            return new WorkTask{Id=i,Code="HIDDEN-"+i,Title=i==1?"Báo cáo vận hành tháng":i==2?"Tổng hợp doanh thu":i==3?"Đối chiếu báo cáo chi nhánh":"Theo dõi công việc số "+i,
                ParentTaskId=i is 2 or 3?i-1:null,AssignedToEmployeeId=e.EmployeeID,AssignedToEmployee=e,CreatedByEmployeeId=1,CreatedByEmployee=Employee(1),
                WorkspaceId=i%2+1,Workspace=new(){Id=i%2+1,Name=i%2==0?"Văn phòng":"Khách sạn",OwnerEmployeeId=1},BranchId=e.BranchID,Branch=e.Branch,DepartmentId=1,Department=e.Department,
                CreatedAtUtc=now.AddDays(-i),StartAt=local.AddDays(-i),DueAt=due,CompletedAt=status==WorkTaskStatus.Completed?now.AddDays(-i%5):null,CompletedDueAt=status==WorkTaskStatus.Completed?due:null,
                Status=status,CustomStatusId=status==WorkTaskStatus.InProgress?10:null,Priority=(WorkTaskPriority)(i%4),Progress=status==WorkTaskStatus.Completed?100:i%5*20,RowVersion=[1],Visibility=WorkTaskVisibility.Shared,Privacy=WorkTaskPrivacy.Public};
        }).ToList();
        var q=WorkTaskAnalyticsQuery.Apply(null!,all.AsQueryable(),filter);
        var model=new WorkAnalyticsPage{Filter=filter,Layout=layout,Actor=1,SystemObserver=http.Session.GetString("wa-observer")=="1",CanExport=false,PreferenceVersion=http.Session.GetString("wa-version")??"",
            Summary=WorkTaskAnalyticsQuery.Summary(q,now).SingleOrDefault()??new(),Total=q.Count(),
            CustomStatuses=[new(){Id=10,WorkspaceId=2,Name="Đang xử lý",Status=WorkTaskStatus.InProgress,Color="#2563eb"}]};
        foreach(var key in new[]{"BranchIds","WorkspaceIds"})model.Options[key]=[new(1,key=="BranchIds"?"Nhật Tân":"Văn phòng"),new(2,key=="BranchIds"?"Hà Nội":"Khách sạn")];
        foreach(var key in new[]{"EmployeeIds","CreatorIds","ParticipantIds","FollowerIds","PersonId"})model.Options[key]=[new(1,"Nguyễn Hoàng · NV001"),new(2,"Trần Linh · NV002")];
        model.Options["DepartmentIds"]=[new(1,"Văn phòng")];model.Options["PositionIds"]=[];model.Options["GroupIds"]=[];model.Options["LabelIds"]=[];model.Options["CustomStatusIds"]=[new(10,"Đang xử lý")];
        model.Statuses=WorkTaskAnalyticsQuery.Groups(q,"status",now).ToList();
        foreach(var s in model.Statuses){s.Code=s.Name;s.Name=s.Id==10?"Đang xử lý":WorkTaskStatusText.Get((WorkTaskStatus)int.Parse(s.Name));s.Color=WorkTaskAnalyticsService.StatusColor((WorkTaskStatus)int.Parse(s.Code));}
        model.Branches=WorkTaskAnalyticsQuery.Groups(q,"branch",now).ToList();model.Workspaces=WorkTaskAnalyticsQuery.Groups(q,"workspace",now).ToList();model.Employees=WorkTaskAnalyticsQuery.Groups(q,"employee",now).ToList();
        foreach(var s in model.Workspaces){s.Owner="Nguyễn Hoàng";s.Managers="Trần Linh";s.Members=2;model.WorkspaceGroups[s.Id!.Value]=[new(1,"Vận hành")];model.WorkspaceMembers[s.Id.Value]=["Nguyễn Hoàng","Trần Linh"];}
        foreach(var e in model.Employees){e.Code="NV00"+e.Id;e.Branch=e.Id==1?"Nhật Tân":"Hà Nội";e.Department="Văn phòng";}
        model.Priorities=WorkTaskAnalyticsQuery.Groups(q,"priority",now).ToList();foreach(var g in model.Priorities){g.Name=WorkTaskStatusText.Get((WorkTaskPriority)g.Id!.Value);g.Code="0";g.Color=WorkTaskAnalyticsService.PriorityColor((WorkTaskPriority)g.Id.Value);}
        string[] labels=["1–3 ngày","4–7 ngày","8–14 ngày","15–30 ngày","Trên 30 ngày"];
        for(var i=0;i<5;i++)model.Overdue.Add(new(){Id=i,Name=labels[i],Total=WorkTaskAnalyticsQuery.Apply(null!,all.AsQueryable(),filter with{OverdueBand=i}).Count()});
        var from=filter.FromDate??DateOnly.FromDateTime(local.AddDays(-30));var to=filter.ToDate??DateOnly.FromDateTime(local);
        var unbounded=WorkTaskAnalyticsQuery.Apply(null!,all.AsQueryable(),filter,false);
        for(var d=from;d<=to;d=d.AddDays(1)){
            var a=d.ToDateTime(TimeOnly.MinValue);var b=a.AddDays(1);var completed=unbounded.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt!.Value.AddHours(7)>=a && t.CompletedAt.Value.AddHours(7)<b);
            model.Timeline.Add(new(d,d,d.ToString("dd/MM"),unbounded.Count(t=>t.CreatedAtUtc.AddHours(7)>=a && t.CreatedAtUtc.AddHours(7)<b),completed.Count(),unbounded.Count(t=>t.DueAt>=a && t.DueAt<b),completed.Count(t=>t.CompletedAt!.Value.AddHours(7)<=t.CompletedDueAt),completed.Count(t=>t.CompletedAt!.Value.AddHours(7)>t.CompletedDueAt)));
        }
        WorkAnalyticsRow Row(WorkTask t)=>new(){Id=t.Id,Title=t.Title,ParentId=t.ParentTaskId,Assignee=t.AssignedToEmployee.LastName+" "+t.AssignedToEmployee.FirstName,Creator="Nguyễn Hoàng",AssigneeId=t.AssignedToEmployeeId,CreatorId=1,Workspace=t.Workspace!.Name,WorkspaceId=t.WorkspaceId,Branch=t.Branch!.BranchName,Department="Văn phòng",Status=t.Status,CustomStatusId=t.CustomStatusId,Priority=t.Priority,Progress=t.Progress,DueAt=t.DueAt,CreatedAt=t.CreatedAtUtc,StartAt=t.StartAt,CompletedAt=t.CompletedAt,Version="AQ=="};
        if(filter.Tab=="all"){
            var rows=q.Skip((filter.Page-1)*25).Take(25).Select(Row).ToDictionary(t=>t.Id);
            foreach(var r in rows.Values.ToArray()){var parent=r.ParentId;while(parent.HasValue && !rows.ContainsKey(parent.Value)){var t=all.Single(t=>t.Id==parent);var context=Row(t);context.Context=true;rows.Add(t.Id,context);parent=t.ParentTaskId;}}
            foreach(var r in rows.Values)if(r.ParentId.HasValue && rows.TryGetValue(r.ParentId.Value,out var parent))parent.Children.Add(r);
            model.Rows=rows.Values.Where(t=>t.ParentId==null || !rows.ContainsKey(t.ParentId.Value)).ToList();
        }
        model.Attention=q.Where(t=>t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled).Take(8).AsEnumerable().Select(Row).ToList();
        if(filter.Tab=="groups")model.Total=model.Workspaces.Count;if(filter.Tab=="employees")model.Total=model.Employees.Count;
        return model;
    }
}
