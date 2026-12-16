// Offline Razor UI fixture. Never registers DbContext, Identity or application controllers/routes.
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

var repo=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../"));
// Run from the repository; only local fixture/static files are served.
repo=Directory.GetCurrentDirectory();
while(!Directory.Exists(Path.Combine(repo,"src", "NhatTanHRM.Web","Views")))repo=Directory.GetParent(repo)?.FullName??throw new Exception("Repository root not found");
var builder=WebApplication.CreateBuilder(new WebApplicationOptions{Args=args,ContentRootPath=repo,WebRootPath=Path.Combine(repo,"src/NhatTanHRM.Web/wwwroot")});
builder.Logging.ClearProviders();builder.Logging.AddConsole();
// Session/antiforgery keys are fixture-only; never open the user's persistent key ring.
builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
builder.WebHost.UseUrls("http://localhost:5076");
// Compile the repository's linked Razor views with framework Tag Helpers only.
// Production authorization Tag Helpers require SQL metadata; policy is tested by WorkspaceTests.
builder.Services.AddControllersWithViews();
builder.Services.Configure<RazorViewEngineOptions>(options=>options.ViewLocationExpanders.Add(new SystemWorkViewLocations()));
builder.Services.AddSingleton<IUrlHelperFactory,FixtureUrlFactory>();
builder.Services.AddDistributedMemoryCache();builder.Services.AddSession();
foreach(var registration in builder.Services.Where(s=>s.ServiceType==typeof(IHostedService)&&
    s.ImplementationType?.FullName=="Microsoft.AspNetCore.DataProtection.Internal.DataProtectionHostedService").ToArray())
    builder.Services.Remove(registration);
var app=builder.Build();app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions{FileProvider=new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.Combine(repo,"artifacts/work-ui/icons")),RequestPath="/fixture-icons"});
app.UseRouting();app.UseSession();
var person=new Employee{EmployeeID=1,EmployeeCode="NV001",LastName="Nguyễn Như",FirstName="Hoàng",isActive=true};
WorkTask Make(int id,int? parent,string title)=>new(){Id=id,Code="UI-"+id,Title=title,ParentTaskId=parent,CreatedByEmployeeId=1,AssignedToEmployeeId=1,
    CreatedByEmployee=person,AssignedToEmployee=person,Status=WorkTaskStatus.InProgress,Priority=WorkTaskPriority.Normal,Progress=20,ProgressMethod=WorkTaskProgressMethod.Manual,
    RowVersion=BitConverter.GetBytes(id),StartAt=new(2026,12,5,8,0,0),DueAt=new(2026,12,9,17,0,0),Description="Nội dung công việc cần thực hiện, theo dõi và báo cáo.",AcceptanceState=WorkAcceptanceState.NotRequired};
var tasks=new List<WorkTask>{Make(1,null,"Xuất thẻ"),Make(2,1,"Công việc con cấp 2"),Make(3,2,"Công việc con cấp 3"),Make(4,3,"Công việc con cấp 4"),Make(5,4,"Công việc con cấp 5 — Tên dài cần hiển thị đầy đủ khi theo dõi tiến độ và kiểm tra căn chỉnh"),Make(6,1,"Công việc lá cùng cấp"),Make(7,null,"Công việc độc lập")};
foreach(var task in tasks)task.Children=tasks.Where(t=>t.ParentTaskId==task.Id).ToList();
tasks[0].Checklists=[new(){Id=11,WorkTaskId=1,Content="Kiểm tra thông tin nhân viên",SortOrder=1},new(){Id=12,WorkTaskId=1,Content="Xác nhận danh sách",IsCompleted=true,SortOrder=2}];
tasks[0].Comments=[new(){Id=1,WorkTaskId=1,Employee=person,EmployeeId=1,Content="Đã kiểm tra thông tin. Vui lòng đối chiếu trước khi hoàn thành."}];
tasks[0].Attachments=[new(){Id=1,WorkTaskId=1,OriginalName="Danh sách nhân sự.xlsx",Size=24576,UploadedByEmployee=person,UploadedByEmployeeId=1}];
tasks[0].History=[new(){Id=1,ActorEmployee=person,Action="Created"},new(){Id=2,ActorEmployee=person,Action="ProgressUpdated",Note="Cập nhật báo cáo tiến độ"}];
var space=new WorkWorkspaceTab(1,"Văn phòng","#dc2626","bi-people",12,true,0,false,"AQ==");
var workspaceFixture=new List<WorkWorkspaceTab>{space};
var workspaceRequests=new Dictionary<Guid,int>();
var requests=new HashSet<Guid>();
app.MapMethods("/{**path}",["GET","POST"],async (HttpContext http)=>{
    var parts=http.Request.Path.Value!.Trim('/').Split('/');var controller=parts.ElementAtOrDefault(0)??"MyWork";var action=parts.ElementAtOrDefault(1)??"Index";
    http.Request.RouteValues["controller"]=controller;http.Request.RouteValues["action"]=action;
    http.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,"offline-ui-fixture")],"OfflineFixture"));
    bool limited=http.Request.Query["limited"]=="1" || http.Session.GetString("limited")=="1";
    if(http.Request.Query.ContainsKey("limited")){limited=http.Request.Query["limited"]=="1";http.Session.SetString("limited",limited?"1":"0");}
    if(http.Request.Query.ContainsKey("fixtureDelete"))http.Session.SetString("fixtureDelete",http.Request.Query["fixtureDelete"]=="1"?"1":"0");
    if(http.Request.Method=="POST"){
        if(limited && !(controller=="WorkReports" && action=="SaveDashboard"))return Results.StatusCode(403);
        var form=await http.Request.ReadFormAsync();
        if(controller=="MyWork" && action=="PreviewRecurring"){
            var schedule=new WorkRecurringSchedule{Frequency=Enum.Parse<WorkRepeatFrequency>(form["Frequency"]!),Interval=int.Parse(form["Interval"]!),
                Weekdays=form["Weekdays"].Aggregate(0,(mask,day)=>mask|(1<<int.Parse(day!))),
                StartsAtLocal=DateOnly.Parse(form["StartDate"]!).ToDateTime(TimeOnly.Parse(form["StartTime"]!))};
            WorkRecurrencePolicy.Validate(schedule);
            var dates=Enumerable.Range(0,14).Select(i=>WorkRecurrencePolicy.At(schedule,i)).OfType<WorkRepeatSlot>().Take(5).Select(s=>s.ScheduledAtUtc.AddHours(7).ToString("yyyy-MM-dd")).ToArray();
            var titleSettings=WorkRecurringTitlePolicy.Settings(form["TitlePeriodUnit"].FirstOrDefault()??"None",int.TryParse(form["TitlePeriodOffset"],out var titleOffset)?titleOffset:0,form["TitleDateFormat"].FirstOrDefault()??"{dd}/{MM}/{yyyy}");
            var titles=Enumerable.Range(0,14).Select(i=>WorkRecurrencePolicy.At(schedule,i)).OfType<WorkRepeatSlot>().Take(5).Select(s=>WorkRecurringTitlePolicy.Title(form["Name"].ToString(),s.ScheduledAtUtc,schedule.TimeZoneId,titleSettings)).ToArray();
            return Results.Json(new{finite=true,periods=dates.Length,tasks=dates.Length,dates,titles});
        }
        if(controller=="Workspaces"){
            if(action=="Create"){
                if(form["Name"]=="FAIL")return Results.BadRequest("Không thể tạo không gian thử.");
                if(!Guid.TryParse(form["RequestId"],out var requestId))return Results.BadRequest();
                if(workspaceRequests.TryGetValue(requestId,out var existing))return Results.Json(new{id=existing});
                var newId=workspaceFixture.Max(w=>w.Id)+1;
                workspaceFixture.Add(new(newId,form["Name"].ToString(),form["Color"].ToString(),"bi-people",1,false,newId,false,"AQ=="));
                workspaceRequests[requestId]=newId;return Results.Json(new{id=newId});
            }
            if(action is "Archive" or "Restore"){
                var index=workspaceFixture.FindIndex(w=>w.Id==int.Parse(form["id"]!));
                if(index<0)return Results.NotFound();var currentSpace=workspaceFixture[index];
                if(form["rowVersion"]!=currentSpace.RowVersion)return Results.Conflict("Dữ liệu đã thay đổi.");
                var version=Convert.ToBase64String(BitConverter.GetBytes(Guid.NewGuid().GetHashCode()));
                workspaceFixture[index]=currentSpace with{IsArchived=action=="Archive",RowVersion=version};
                http.Response.Headers["X-Workspace-Version"]=version;return Results.Ok();
            }
        }
        if(controller=="WorkReports" && action=="SaveDashboard"){
            if(form["RowVersion"]!=(http.Session.GetString("wr-version")??""))return Results.Conflict();
            var report=WorkReportLayout.Parse(form["Configuration"]);http.Session.SetString("wr-layout",System.Text.Json.JsonSerializer.Serialize(report));
            var version=Guid.NewGuid().ToString("N");http.Session.SetString("wr-version",version);return Results.Json(new{rowVersion=version});
        }
        if(controller=="WorkManagement" && action=="SaveDashboard"){
            var expected=http.Session.GetString("wa-version")??"";
            if(form["rowVersion"]!=expected)return Results.Conflict();
            var config=WorkAnalyticsLayout.Parse(form["configuration"]);
            http.Session.SetString("wa-layout",System.Text.Json.JsonSerializer.Serialize(config));
            var next=Guid.NewGuid().ToString("N");http.Session.SetString("wa-version",next);return Results.Json(new{rowVersion=next});
        }
        int Number(string name)=>int.TryParse(form[name],out var v)?v:0;
        var id=Number("TaskId");if(id==0)id=Number("Id");if(id==0)id=Number("taskId");if(id==0)id=1;
        var current=tasks.SingleOrDefault(t=>t.Id==id)??tasks[0];
        if(action=="SetDeadline"){
            if(form["RowVersion"]!=Convert.ToBase64String(current.RowVersion))return Results.Conflict("Công việc đã thay đổi.");
            current.DueAt=DateTime.TryParse(form["DueAt"],out var deadline)?deadline:null;
            current.RowVersion=BitConverter.GetBytes(Guid.NewGuid().GetHashCode());
            return Results.Json(new{id=current.Id});
        }
        if(action=="Create"){
            if(form["Title"]=="FAIL")return Results.BadRequest(new{errors=new Dictionary<string,string[]>{{"Title",["Không thể lưu dữ liệu thử."]}}});
            Guid.TryParse(form["RequestId"],out var key);if(requests.Contains(key))return Results.Json(new{id=tasks.Last().Id,title=tasks.Last().Title});
            var child=Make(tasks.Max(t=>t.Id)+1,Number("ParentTaskId")==0?null:Number("ParentTaskId"),form["Title"].ToString());tasks.Add(child);
            if(child.ParentTaskId is int parent){var p=tasks.Single(t=>t.Id==parent);p.Children.Add(child);if(Number("SourceChecklistId") is int checklistId && checklistId>0)p.Checklists=p.Checklists.Where(c=>c.Id!=checklistId).ToList();}
            requests.Add(key);return Results.Json(new{id=child.Id,title=child.Title});
        }
        if(action=="ChangeStatus"){current.Status=Enum.Parse<WorkTaskStatus>(form["Status"]!);return Results.Json(new{id,status=current.Status.ToString()});}
        if(action=="UpdateProgress"){current.Progress=decimal.Parse(form["Progress"]!);return Results.Json(new{id});}
        if(action=="Edit"){
            if(form["Title"]=="FAIL")return Results.BadRequest(new{errors=new Dictionary<string,string[]>{{"Title",["Không thể lưu dữ liệu thử."]}}});
            current.Title=form["Title"].ToString();current.ProgressMethod=Enum.Parse<WorkTaskProgressMethod>(form["ProgressMethod"]!);return Results.Json(new{id});
        }
        if(action=="ToggleChecklist"){var item=tasks.SelectMany(t=>t.Checklists).Single(c=>c.Id==Number("id"));item.IsCompleted=!item.IsCompleted;return Results.Json(new{id=1});}
        if(action=="AddChecklist"){tasks[0].Checklists.Add(new(){Id=100+tasks[0].Checklists.Count,WorkTaskId=1,Content=form["Content"].ToString(),SortOrder=100});return Results.Json(new{id=1});}
        if(action=="SaveTabs")return Results.Json(new{tabs=new[]{new{workspaceId=1,rowVersion="Ag==",isPinned=true,sortOrder=0}}});
        if(action=="SavePreference"){
            var filters=WorkTablePreferences.NormalizeFilters(form["filterJson"]);
            http.Session.SetString("personalFilters",filters??"{}");
            return Results.Json(new{rowVersion="Ag=="});
        }
        return Results.Json(new{id});
    }
    if(action is "SearchEmployees" or "MentionPeople" or "WorkflowPeople")return Results.Json(Enumerable.Range(1,45).Select(i=>new{id=i,name="Nhân viên "+i,code="NV"+i,branch="Nhật Tân",department="Văn phòng"}));
    if(controller=="MyWork" && action=="Export"){
        if(limited)return Results.StatusCode(403);
        var exportQuery=tasks.AsQueryable();var keyword=http.Request.Query["keyword"].ToString();if(keyword.Length>0)exportQuery=exportQuery.Where(t=>t.Title.Contains(keyword));
        var rows=WorkspaceReportQuery.Facts(exportQuery,new(){AsOf=DateTime.UtcNow}).ToList();
        return Results.File(WorkTaskListExcel.Create(rows,"Existing RAM test tasks",http.Request.QueryString.ToString()),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Cong-viec-cua-toi.xlsx");
    }
    var values=new ViewDataDictionary(new EmptyModelMetadataProvider(),new ModelStateDictionary());
    values["CanExportWorkList"]=!limited;values["WorkListExportUrl"]="/MyWork/Export"+http.Request.QueryString;
    values["CurrentEmployeeId"]=1;values["OwnerEmployeeId"]=1;values["CurrentEmployeeName"]="Nguyễn Như Hoàng";
    values["CanInlineDeadline"]=!limited;values["DeadlineEditableWorkspaceIds"]=new HashSet<int>{1};
    if(http.Request.Query["fixtureNonCreator"]=="1")values["CurrentEmployeeId"]=2;
    foreach(var flag in new[]{"CanCreate","CanCreateShared","CanCreateWorkspace","CanSaveTabs","CanCreatePersonalGroups","CanCreateSharedGroup","CanCreateChildRow","CanChangeTaskStatus","CanArchiveTask","CanProgress","CanChecklist","CanComment","CanCreateChild","CanAct","CanCancel","CanAttach","CanDownload","CanEditTask","CanCopyTask","ChildCanProgress","CanReport"})values[flag]=!limited;
    values["CanBulk"]=false;values["CanGroup"]=false;values["CanDelete"]=!limited && http.Session.GetString("fixtureDelete")=="1";values["CanMovePersonal"]=false;values["ArchiveAllowedWorkspaceIds"]=new HashSet<int>{1};values["PersonalGroups"]=new List<WorkPersonalGroupItem>();
    values["Employees"]=new List<WorkEmployeeLookup>{new(1,"NV001","Nguyễn Như Hoàng","Nhật Tân","Văn phòng")};values["Groups"]=new List<WorkPersonalGroupItem>{new(1,"Viễn thông","#dc2626",7,false,0,[1],20)};
    values["WorkspaceVersion"]="AQ==";values["ColumnsJson"]=WorkTablePreferences.Read(null);values["PreferenceVersion"]="";values["ChildArchivedSources"]=new HashSet<int>();values["WorkflowCapabilities"]=new HashSet<string>();values["ReviewerName"]="Không yêu cầu";
    values["SavedFiltersJson"]=http.Session.GetString("personalFilters")??"{}";
    string view;object model;
    var selected=tasks.SingleOrDefault(t=>t.Id==(int.TryParse(parts.ElementAtOrDefault(2),out var idValue)?idValue:1))??tasks[0];
    if(http.Request.Query.ContainsKey("workflow")){
        selected=Make(selected.Id,selected.ParentTaskId,selected.Title);selected.AssignedToEmployeeId=2;
        var actor=int.TryParse(http.Request.Query["actor"],out var fixtureActor)?fixtureActor:2;
        values["CurrentEmployeeId"]=actor;values["CanCancel"]=actor==1;values["CanWorkflowCancel"]=actor==1;
        values["WorkflowSource"]=new WorkWorkspace{OwnerEmployeeId=3};
        values["WorkflowCapabilities"]=new HashSet<string>{"RequestExtension","RequestTransfer","RequestCancel","DecideExtension","DecideTransfer","DecideCancel"};
        if(actor==1)values["WorkflowCapabilities"]=new HashSet<string>{"DecideExtension","DecideTransfer","DecideCancel"};
        if(Enum.TryParse<WorkOperationalKind>(http.Request.Query["workflow"],out var operation))
            values["OperationalRequests"]=new[]{new WorkTaskOperationalRequest{Id=1,Kind=operation,RequestedByEmployeeId=2,WorkTaskId=selected.Id,Reason="Lý do yêu cầu",OriginalDueAt=selected.DueAt,ProposedDueAt=selected.DueAt!.Value.AddDays(1),OriginalAssigneeEmployeeId=2,RowVersion=[1]}};
    }
    if(controller=="SystemWork"){
        foreach(var key in values.Keys.Where(k=>k.StartsWith("Can") || k.StartsWith("ChildCan")).ToArray())values[key]=false;
        values["SystemWorkPage"]=true;
        values["Employees"]=new[]{new WorkEmployeeLookup(1,"NV001","Nguyễn Như Hoàng","Văn phòng",null),new WorkEmployeeLookup(2,"NV002","Đỗ Ngọc Anh","Nhật Tân",null),new WorkEmployeeLookup(3,"NV003","Nguyễn Thị Liên","Nhật Tân",null)};
        values["TaskWorkspaces"]=new[]{space,new WorkWorkspaceTab(2,"Nhà hàng","#16a34a","bi-people",5,false,1,false,"AQ==")};
        var ws=int.TryParse(http.Request.Query["workspaceId"],out var systemWorkspace)?systemWorkspace:(int?)null;
        if(action=="Create"){
            model=new SystemWorkCreateModel{Space="shared",WorkspaceId=ws??1,WorkspaceVersion="AQ==",Privacy=WorkTaskPrivacy.Public};
            view="/Views/SystemWork/Create.cshtml";
        }else if(action=="Details"){
            selected=Make(100,null,"Công việc hệ thống");selected.CreatedByEmployeeId=null;selected.CreatedByEmployee=null;selected.History=[new(){Action="Created",ActorUserId="offline-ui-fixture"}];
            model=selected;view="/Views/MyWork/Details.cshtml";
        }else{
            var spaces=(WorkWorkspaceTab[])values["TaskWorkspaces"]!;
            model=new MyWorkViewModel{Space="shared",Workspaces=spaces,WorkspaceId=ws,SelectedWorkspace=spaces.FirstOrDefault(w=>w.Id==ws),ViewMode=http.Request.Query["view"].ToString() is "kanban" or "calendar"?http.Request.Query["view"].ToString():"list",Tasks=[Row(tasks[0]) with{Creator="Hệ thống",CreatedByEmployeeId=null,WorkspaceId=1,WorkspaceName=space.Name}],Counters=new(){Total=1,FilteredTotal=1,InProgress=1},Total=1,Page=1,PageSize=25,CalendarDate=new DateOnly(2026,12,14)};
            view="/Views/SystemWork/Index.cshtml";
        }
    }else if(controller=="WorkReports" && action!="Details"){
        model=WorkReportsFixture.Page(http,tasks);view="/Views/WorkReports/Index.cshtml";
        if(action=="Export")return Results.File(WorkspaceReportExcel.Create((WorkspaceReportPage)model),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Bao-cao-cong-viec.xlsx");
    }else if(controller=="WorkManagement" && action!="Details"){
        view="/Views/WorkManagement/Index.cshtml";model=WorkAnalyticsFixture.Page(http);
    }else if(controller=="Home"){
        view="/Views/Home/_DashboardRequests.cshtml";
        model=http.Request.Query["empty"]=="1"?Array.Empty<DashboardRequest>():new List<DashboardRequest>{
            new(1,DateTime.Now,"Pending","Đơn xin nghỉ","WorkRequests","Details"),
            new(2,DateTime.Now,"Pending","Đơn tăng ca","WorkRequests","Details"),
            new(3,DateTime.Now,"Pending","Giải trình chấm công","AttendanceExplanation","Details"),
            new(4,DateTime.Now,"Pending"),
            new(1,DateTime.Now,"Pending","Gia hạn: Công việc","MyWork","Details"),
            new(2,DateTime.Now,"Pending","Chuyển giao: Công việc","MyWork","Details"),
            new(3,DateTime.Now,"Pending","Hủy công việc: Công việc","MyWork","Details"),
            new(4,DateTime.Now,"Pending","Mở lại: Công việc","MyWork","Details"),
            new(5,DateTime.Now,"Pending","Nghiệm thu: Công việc","MyWork","Details"),
            new(1,DateTime.Now,"Pending","Bảng lương 12/2026 · Chờ duyệt cấp 1","Payroll","Index",1,2026,12)};
    }else if(controller=="AttendanceClosing"){
        // Render the real Razor/JS with in-memory values only. No application service or SQL writes.
        var month=new DateOnly(2026,11,1);
        AttendanceClosingPerson ClosingPerson(int id,string code,string name,int? department,string? departmentName,string? issue){
            var days=Enumerable.Range(0,30).Select(n=>new AttendanceClosingDay(month.AddDays(n),1m,1m,0m,0m,0m,0m,1m,0m,0m,0m,0m,0m,"")).ToArray();
            days[0]=days[0] with {HasCorrection=true,CheckIn=new DateTimeOffset(2026,11,1,8,0,0,TimeSpan.FromHours(7)),
                CheckOut=new DateTimeOffset(2026,11,1,17,0,0,TimeSpan.FromHours(7)),CheckOutExplained=true,CheckOutExplanationReason="Quên chấm công"};
            days[2]=days[2] with {HasCorrection=true,Total=.5m};
            return new(id,code,name,new(days){DepartmentId=department,DepartmentName=departmentName},
                issue is null?[]:[new(id,month,issue,issue=="Late"?"Có đi muộn vượt dung sai.":"Thiếu lượt chấm.",issue!="Late")]);
        }
        var branch=new AttendanceClosingBranch(1,1,"Chi nhánh mô phỏng",month,AttendanceClosingStatus.Draft,0,"AQ==",false,DateTimeOffset.UtcNow,
            [ClosingPerson(1,"NV001","Đặng Ánh",10,"Kế toán","MissingPunch"),ClosingPerson(2,"NV002","Nguyễn Bình",20,"Nhân sự","Late"),
             ClosingPerson(3,"NV003","Trần Châu",10,"Kế toán",null),ClosingPerson(4,"NV004","Lê Dũng",null,null,null)],
            new HashSet<string>{"Confirm","Submit","Export","Recalculate"});
        if(action=="Branch"){view="/Views/AttendanceClosing/_Branch.cshtml";model=branch;}
        else {view="/Views/AttendanceClosing/Index.cshtml";model=new AttendanceClosingPage(month,1,null,[branch],[new(1,branch.Name)]);}
    }else if(controller=="MySchedule"){
        var today=new DateOnly(2026,12,7);
        var selectedDate=DateOnly.TryParse(http.Request.Query["date"],out var requestedDate)?requestedDate:today;
        var month=http.Request.Query["view"]=="month";
        var first=month?new DateOnly(selectedDate.Year,selectedDate.Month,1):selectedDate.AddDays(-(((int)selectedDate.DayOfWeek+6)%7));
        var last=month?first.AddMonths(1).AddDays(-1):first.AddDays(6);
        var selectedTasks=tasks.Select(t=>new PersonalScheduleTask(t.Id,t.Code,t.Title,t.Status,t.AcceptanceState,t.Priority,t.Progress,t.Id==7?null:t.StartAt,t.Id==7?null:t.DueAt,t.Id==1?"Không gian chung":null)).ToArray();
        if(http.Request.Query["empty"]=="1")selectedTasks=[];
        model=new NhatTanHRM.Controllers.MyScheduleController.PersonalSchedule(first,last,today,selectedDate,month,[],[],[])
        {Tasks=limited?null:new(selectedDate,selectedTasks,http.Request.Query["more"]=="1"),
         CalendarTasks=limited?new Dictionary<DateOnly,IReadOnlyList<PersonalScheduleTaskPreview>>():PersonalScheduleTasks.CalendarQuery(selectedTasks.Select(task=>new WorkTask{Id=task.Id,Title=task.Title,Status=task.Status,Priority=task.Priority,StartAt=task.StartAt,DueAt=task.DueAt,CompletedAt=task.CompletedAt}).AsQueryable(),first,last,today).ToArray().GroupBy(task=>task.Day).ToDictionary(group=>group.Key,group=>(IReadOnlyList<PersonalScheduleTaskPreview>)group.ToArray())};
        view="/Views/MySchedule/Index.cshtml";
    }else if(controller=="PersonalAttendance"){
        var day=new DateOnly(2026,12,1);
        var config=new ShiftConfiguration("Attendance audit",null,"#dc2626",1m,5,5,15,30,30,15,
            [new ShiftPeriod("08:00","17:00",0,0,true,true,[new ShiftBreak("12:00","13:00",0,0,false)])]);
        var schedule=new WorkSchedule{Id=9001,WorkDate=day,WorkMinutes=480,Status=WorkScheduleStatus.Published,
            Configuration=System.Text.Json.JsonSerializer.Serialize(config,ShiftRules.Json)};
        var input=new DateTimeOffset(2026,12,1,8,5,0,TimeSpan.FromHours(7));
        var output=new DateTimeOffset(2026,12,1,17,0,0,TimeSpan.FromHours(7));
        var results=PersonalAttendanceCalculator.Calculate([schedule],[input,output],
            [(new DateTime(2026,12,1,10,0,0),new DateTime(2026,12,1,14,0,0))],
            approvedPaidLeave:[(new DateTime(2026,12,1,10,0,0),new DateTime(2026,12,1,14,0,0))]);
        model=new PersonalAttendanceViewModel(day,new Dictionary<DateOnly,IReadOnlyList<WorkSchedule>>{{day,[schedule]}},
            new Dictionary<DateOnly,IReadOnlyList<DateTimeOffset>>{{day,[input,input,output]}},
            new Dictionary<DateOnly,IReadOnlyList<string>>(),new Dictionary<DateOnly,IReadOnlyList<string>>(),
            new Dictionary<DateOnly,IReadOnlyList<PersonalShiftResult>>{{day,results}})
            {PunchEvidence=[new(1,input,1,1),new(2,input,2,1),new(3,output,1,1)]};
        view="/Views/PersonalAttendance/Index.cshtml";
    }else if(controller=="MyWork"&&action=="RecurringManagerUi"){
        view="/Views/MyWork/_RecurringManager.cshtml";
        model=new WorkRecurringManagerPage{CanCreate=true,Total=1,Counts=new Dictionary<string,int>{{"all",1},{"running",1},{"paused",0},{"ended",0}},Schedules=[new(1,"Đối soát hàng ngày","Hằng ngày",WorkRecurringCreationMode.Scheduled,true,DateTime.UtcNow.AddDays(1),1,"running","AQ==",true,true,true)]};
    }else if(controller=="MyWork"&&action=="RecurringUi"){
        values["RecurringPeople"]=new List<WorkEmployeeLookup>{new(1,"Nguyễn Như Hoàng","NV001","Văn phòng","IT"),new(2,"Đỗ Ngọc Ánh","NV002","Văn phòng","Kế toán"),new(3,"Nguyễn Thị Liên","NV003","Văn phòng","Nhân sự")};
        values["RecurringSpaces"]=workspaceFixture.ToList();values["RecurringGroups"]=new List<WorkRepeatGroup>();values["RecurringFiles"]=new List<WorkRecurringTemplateFile>();
        values["CanAttachRecurring"]=false;values["CanDesignRecurringReport"]=http.Request.Query["fixtureReport"]=="1";
        view="/Views/MyWork/_RecurringEditor.cshtml";model=new WorkRecurringDraftModel{Name="Đối soát hằng tuần",AssigneeEmployeeId=1,Followers=[2],StartDate=new(2026,12,14),StartTime=new(9,0),DeadlineValue=23,DeadlineUnit="hours",TitlePeriodUnit="Day"};
    }else if(controller=="Workspaces"&&action=="Create"){view="/Views/Workspaces/Create.cshtml";model=new WorkWorkspaceForm();}
    else if(controller=="Workspaces"&&action=="Settings"){
        var selectedSpace=workspaceFixture.Single(w=>w.Id==int.Parse(parts[2]));
        model=new WorkWorkspaceDetails{Form=new(){Id=selectedSpace.Id,Name=selectedSpace.Name,Color=selectedSpace.Color,RowVersion=selectedSpace.RowVersion},
            Role=WorkWorkspaceRole.Owner,IsArchived=selectedSpace.IsArchived,Permissions=new HashSet<string>{"Edit","Archive","Restore","Configure"},
            People=[new(1,"Nguyễn Như Hoàng","NV001",WorkWorkspaceRole.Owner,true)]};
        view="/Views/Workspaces/Settings.cshtml";
    }
    else if(action=="Details"){
        if(controller is "WorkManagement" or "WorkReports"){
            values["ManagedDetailController"]=controller;
            if(http.Session.GetString("wa-observer")=="1"){
                foreach(var key in values.Keys.Where(k=>k.StartsWith("Can") || k.StartsWith("ChildCan")).ToArray())values[key]=false;
                values["CurrentEmployeeId"]=null;values["SystemWorkObserver"]=true;
            }
        }
        if(http.Request.Query["scenario"].ToString() is "checklist" or "children" or "both" or "none"){
            var scenario=http.Request.Query["scenario"].ToString();var copy=Make(selected.Id,selected.ParentTaskId,selected.Title);
            copy.Children=scenario is "children" or "both"?selected.Children:[];
            copy.Checklists=scenario is "checklist" or "both"?[new(){Id=201,WorkTaskId=copy.Id,Content="Mục đã hoàn thành",IsCompleted=true},new(){Id=202,WorkTaskId=copy.Id,Content="Mục chưa hoàn thành"}]:[];
            copy.ProgressMethod=Enum.TryParse<WorkTaskProgressMethod>(http.Request.Query["method"],out var method)?method:WorkTaskProgressMethod.Manual;
            copy.Progress=WorkTaskEditingPolicy.DerivedProgress(copy,copy.Children,copy.Checklists.Count(c=>c.IsCompleted),copy.Checklists.Count);selected=copy;
        }
        values["CanProgress"]=!limited && selected.ProgressMethod==WorkTaskProgressMethod.Manual && !(controller=="WorkManagement" && http.Session.GetString("wa-observer")=="1");
        if(http.Request.Query["fixtureReport"]=="1"){
            selected.Status=WorkTaskStatus.Completed;selected.Progress=100;values["CanProgress"]=false;
            values["WorkReport"]=new WorkReportDetail{Fields=[new(){Key="sales1",Name="Doanh số Hoàng Long Phát",Type=WorkReportFieldType.Money},new(){Key="sales2",Name="Doanh số Nhật Tân",Type=WorkReportFieldType.Money}],Values=new(){["sales1"]="1920600000",["sales2"]="2098900000"}};
        }
        view="/Views/MyWork/Details.cshtml";model=selected;
    }
    else if(action=="Edit"){
        values["CanChangeDeadline"]=http.Request.Query["assignee"]!="1";
        view="/Views/MyWork/Edit.cshtml";model=new WorkTaskEditModel{Id=selected.Id,Title=selected.Title,Description=selected.Description,AssignedToEmployeeId=1,ParentTaskId=selected.ParentTaskId,RowVersion=Convert.ToBase64String(selected.RowVersion),Priority=selected.Priority,ProgressMethod=selected.ProgressMethod,Weight=1,Space="personal"};
    }
    else if(action=="Create"){
        var parentId=int.TryParse(http.Request.Query["parentTaskId"],out var parent)?parent:(int?)null;var itemId=int.TryParse(http.Request.Query["sourceChecklistId"],out var ci)?ci:(int?)null;
        var form=new WorkTaskCreateModel{AssignedToEmployeeId=1,ParentTaskId=parentId,SourceChecklistId=itemId,ChecklistTaskVersion="AQ==",Title=itemId.HasValue?tasks.SelectMany(t=>t.Checklists).First(c=>c.Id==itemId).Content:""};
        if(parentId.HasValue)values["ParentTaskTitle"]=tasks.Single(t=>t.Id==parentId).Title;
        view="/Views/MyWork/Create.cshtml";model=form;
    }else{
        var tree=tasks.Where(t=>t.ParentTaskId.HasValue).GroupBy(t=>t.ParentTaskId!.Value).ToDictionary(g=>g.Key,g=>(IReadOnlyList<WorkTaskListItem>)g.Select(Row).ToList());
        var roots=tasks.Where(t=>t.ParentTaskId==null).Select(Row).ToList();
        if(http.Request.Query["fixtureUndated"]=="1")roots=roots.Select(t=>t with{StartAt=null,DueAt=null}).ToList();
        if(http.Request.Query["fixtureCompleted"]=="1"){
            var today=DateOnly.FromDateTime(DateTime.Now);
            roots=roots.Select(t=>t with{StartAt=today.AddDays(-3).ToDateTime(TimeOnly.MinValue),DueAt=today.AddDays(5).ToDateTime(TimeOnly.MinValue),Status=WorkTaskStatus.Completed,Progress=100,CompletedAt=today.AddDays(-1).ToDateTime(new TimeOnly(8,0)).AddHours(-7)}).ToList();
        }
        if(!string.IsNullOrEmpty(http.Request.Query["keyword"]))roots=roots.Where(t=>t.Title.Contains(http.Request.Query["keyword"].ToString())).ToList();
        if(http.Request.Query["page"]=="2")roots=[Row(tasks[6])];
        values["ChildrenByTask"]=tree;values["UngroupedCount"]=0;
        var range=WorkTaskDateRange.Resolve(http.Request.Query["datePreset"],DateOnly.TryParse(http.Request.Query["fromDate"],out var rangeStart)?rangeStart:null,DateOnly.TryParse(http.Request.Query["toDate"],out var rangeEnd)?rangeEnd:null,DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)));
        var matching=range.Apply(tasks.AsQueryable(),DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7))).Select(t=>t.Id).ToHashSet();
        roots=roots.Where(t=>matching.Contains(t.Id)).ToList();
        var selectedSpace=http.Request.Query["space"]=="shared"?workspaceFixture.Single(w=>w.Id==(int.TryParse(http.Request.Query["workspaceId"],out var workspaceChoice)?workspaceChoice:1)):null;
        if(selectedSpace?.IsArchived==true){values["CanCreateShared"]=false;values["CanCreateSharedGroup"]=false;}
        values["WorkspaceVersion"]=selectedSpace?.RowVersion??"";
        var groupingMode=http.Request.Query["groupBy"].FirstOrDefault()??WorkTablePreferences.Filters(http.Session.GetString("personalFilters")).GetValueOrDefault("groupBy")??"source";
        var groupingFixture=http.Request.Query["fixtureGrouping"]=="1";
        var personalGroups=new WorkPersonalGroupItem[]{new(1,"Viễn thông","#dc2626",7,false,0,[1],20)};
        var groupSpaces=groupingFixture?new WorkWorkspaceTab[]{space,new(2,"Viễn Thông","#2563eb","bi-people",3,false,1,false,"AQ==")}:workspaceFixture.ToArray();
        var groupItems=tasks.Where(t=>matching.Contains(t.Id)).Select(Row).ToList();
        if(groupingFixture)groupItems=groupItems.Select(t=>t with{WorkspaceId=t.Id==7?null:t.Id==6?2:1,WorkspaceName=t.Id==7?null:t.Id==6?"Viễn Thông":space.Name}).ToList();
        if(!string.IsNullOrEmpty(http.Request.Query["keyword"]))groupItems=groupItems.Where(t=>t.Title.Contains(http.Request.Query["keyword"].ToString())).ToList();
        var groupingFacts=groupItems.Select(t=>new WorkPersonalGroupingFact(t.Id,t.ParentTaskId,groupingFixture?(t.Id==4?1:null):1,t.WorkspaceId,t.Status,t.Priority,t.Progress,!tasks.Any(c=>c.ParentTaskId==t.Id))).ToList();
        var displayedGroupItems=http.Request.Query["page"]=="2"?groupItems.Where(t=>t.Id==7).ToList():groupItems;
        var displayGroups=WorkPersonalGrouping.Build(groupingMode,groupingFacts,displayedGroupItems,personalGroups,groupSpaces,true,new Dictionary<int,IReadOnlyList<string>>());
        model=new MyWorkViewModel{GroupBy=groupingMode,DisplayGroups=displayGroups,FromDate=range.From,ToDate=range.To,DatePreset=range.Preset,Space=selectedSpace!=null?"shared":"personal",WorkspaceId=selectedSpace?.Id,SelectedWorkspace=selectedSpace,
            Workspaces=workspaceFixture.ToArray(),Groups=[new(1,"Viễn thông","#dc2626",7,false,0,[1],20)],SharedGroups=[new(1,"Viễn thông","#dc2626",7,false,20)],Tasks=roots,ChildrenByTask=tree,
            PersonalGroupByTask=tasks.ToDictionary(t=>t.Id,t=>(int?)1),Counters=new(){Total=7,InProgress=6,Completed=1},Total=30,Page=1,PageSize=25,Tab="all",TabCounts=new Dictionary<string,int>{{"all",7},{"assigned",7},{"created",7},{"following",0},{"collaborating",0},{"reviewing",0}},ViewMode=http.Request.Query["view"].ToString() is "kanban" or "calendar"?http.Request.Query["view"].ToString():"list",CalendarDate=DateOnly.TryParse(http.Request.Query["date"],out var calendarDay)?calendarDay:DateOnly.FromDateTime(DateTime.Now),CalendarMode=http.Request.Query["calendarMode"].ToString() is "day" or "week" or "month"?http.Request.Query["calendarMode"].ToString():"month",Keyword=http.Request.Query["keyword"]};view="/Views/MyWork/Index.cshtml";
    }
    values.Model=model;
    var context=new ActionContext(http,new Microsoft.AspNetCore.Routing.RouteData(),new ActionDescriptor());context.RouteData.Values["controller"]=controller is "WorkManagement" or "WorkReports" && action=="Details"?"MyWork":controller;context.RouteData.Values["action"]=action;
    var engine=http.RequestServices.GetRequiredService<IRazorViewEngine>();var found=engine.GetView(null,view,false);if(!found.Success)throw new Exception(string.Join('\n',found.SearchedLocations));
    using var writer=new StringWriter();var vc=new ViewContext(context,found.View,values,new TempDataDictionary(http,http.RequestServices.GetRequiredService<ITempDataProvider>()),writer,new HtmlHelperOptions());
    await found.View.RenderAsync(vc);var html=writer.ToString();
    if(controller!="Workspaces" && (action=="Index" || action=="Create" && !http.Request.Headers.ContainsKey("X-Work-Modal") || action=="Edit" && !http.Request.Headers.ContainsKey("X-Work-Panel"))&&!http.Request.Headers.ContainsKey("X-Work-List")){
        var scripts=controller=="WorkReports"?new[]{"work-child-draft","work-task-metadata","work-task-editing","work-management","work-task-reports","work-composer","work-task-form","work-charts","work-reports"}:controller=="WorkManagement"?new[]{"work-child-draft","work-task-metadata","work-task-editing","work-management","work-task-reports","work-composer","work-task-form","work-charts","work-analytics"}:controller=="AttendanceClosing"?new[]{"attendance-closing"}:controller=="PersonalAttendance"?new[]{"personal-attendance"}:new[]{"work-child-draft","work-task-metadata","work-task-editing","workspace-customization","work-management","work-deadline","work-report-numbers","work-task-reports","work-people-picker","work-composer","work-task-form","work-create","workspaces","work-tools","work-recurring","work-personal-groups"};
        html="<!doctype html><html lang='vi'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><link rel='stylesheet' href='/lib/bootstrap/dist/css/bootstrap.min.css'><link rel='stylesheet' href='/fixture-icons/bootstrap-icons.css'><link rel='stylesheet' href='/css/app-layout.css'><link rel='stylesheet' href='/css/work-management.css'><link rel='stylesheet' href='/css/dashboard.css'><link rel='stylesheet' href='/css/work-analytics.css'><link rel='stylesheet' href='/css/work-reports.css'></head><body><div class='ui-preview-sidebar' style='width:250px;position:fixed;inset:0 auto 0 0;background:white;border-right:1px solid #e2e8f0;padding:22px;color:#334155'><b style='color:#dc2626'>Nhật Tân HRMS</b><hr>Không gian công việc</div><main class='ui-preview-main content' style='margin-left:250px;padding:16px;background:#f5f7fb;min-height:100vh'><header style='padding:10px 0 20px;font-weight:600'>Công việc của tôi</header>"+html+"</main><style>@media(max-width:767px){.ui-preview-sidebar{display:none}.ui-preview-main{margin-left:0!important;padding:6px!important}}</style><script src='/js/ui-lifecycle.js'></script><script src='/js/ajax-lists.js'></script><script src='/lib/bootstrap/dist/js/bootstrap.bundle.min.js'></script><script src='/lib/chartjs/chart.umd.min.js'></script>"+string.Join("",scripts.Select(s=>"<script src='/js/"+s+".js'></script>"))+"</body></html>";
    }
    html=html.Replace("</head>","<link rel='stylesheet' href='/css/work-people-picker.css'></head>");
    html=html.Replace("</body>","<script src='/js/work-recurring-title.js'></script></body>");
    return Results.Content(html,"text/html; charset=utf-8");
});
WorkTaskListItem Row(WorkTask t)=>new(t.Id,t.Code,t.Title,t.Status,t.Priority,t.Progress,t.DueAt,"Nguyễn Như Hoàng","Nguyễn Như Hoàng",null,"Viễn thông",t.Children.Count,false,t.ParentTaskId,1,1,1,null,null,null,t.RowVersion,false,StartAt:t.StartAt,CompletedAt:t.CompletedAt);
await app.RunAsync();

sealed class FixtureUrlFactory:IUrlHelperFactory{public IUrlHelper GetUrlHelper(ActionContext c)=>new FixtureUrl(c);}
sealed class FixtureUrl(ActionContext context):IUrlHelper{
 public ActionContext ActionContext=>context;
 public string? Action(UrlActionContext c){var values=new Microsoft.AspNetCore.Routing.RouteValueDictionary(c.Values);var controller=c.Controller??context.RouteData.Values["controller"]?.ToString()??"MyWork";var action=c.Action??context.RouteData.Values["action"]?.ToString()??"Index";var url="/"+controller+(action=="Index"?"":"/"+action);if(values.Remove("id",out var id)&&id!=null)url+="/"+id;return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(url,values.ToDictionary(v=>v.Key,v=>(string?)Convert.ToString(v.Value,System.Globalization.CultureInfo.InvariantCulture)));}
 public string? Content(string? p)=>p?.Replace("~/","/");public bool IsLocalUrl(string? u)=>u?.StartsWith('/')==true;public string? Link(string? n,object? v)=>RouteUrl(new(){Values=v});public string? RouteUrl(UrlRouteContext c)=>Action(new(){Values=c.Values});
}
