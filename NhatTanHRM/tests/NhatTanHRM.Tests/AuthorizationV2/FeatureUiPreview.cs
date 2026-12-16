using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.AuthorizationV2;

// Opt-in local Razor preview. No application Program, SQL connection, Worker or real employee data.
internal static class FeatureUiPreview
{
    public static async Task RunAsync()
    {
        var root = Path.GetFullPath("src/NhatTanHRM.Web");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development", ContentRootPath = root, WebRootPath = Path.Combine(root,"wwwroot"), ApplicationName = typeof(MyScheduleController).Assembly.FullName });
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(MyScheduleController).Assembly);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<AdministrativeAddressService>();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase("feature-ui-ram"));
        builder.Services.AddSingleton<IAuthorizationStoreV2, PreviewStore>();
        builder.Services.AddScoped<AuthorizationEngineV2>();
        builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricAccess>();
        builder.Services.AddScoped<PermissionService>(s => new(s.GetRequiredService<ApplicationDbContext>(),s.GetRequiredService<IHttpContextAccessor>(),null!,new(s.GetRequiredService<IAuthorizationStoreV2>())));
        builder.Services.AddScoped<SidebarServiceV2>();
        var app = builder.Build();
        var previewFiles = new List<string>();
        app.Lifetime.ApplicationStopped.Register(()=>{foreach(var path in previewFiles)if(File.Exists(path))File.Delete(path);});
        app.Use(async (context,next) =>
        {
            if (!new[] { "/preview", "/css", "/js", "/lib" }.Any(prefix => context.Request.Path.StartsWithSegments(prefix))) { context.Response.StatusCode=404;return; }
            context.User = new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"preview")],"RAM"));
            await next();
        });
        app.UseStaticFiles();
        app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
        app.MapGet("/preview/{page}", async (string page,HttpContext context,ApplicationDbContext db,IRazorViewEngine engine,ITempDataProvider temp) =>
        {
            if (!await db.Branches.AnyAsync())
            {
                db.Branches.Add(new Branch { BranchId=7,BranchCode="RAM7",BranchName="Chi nhánh mẫu",isActive=true });
                db.Employees.AddRange(new Employee { EmployeeID=42,EmployeeCode="RAM42",LastName="Trưởng",FirstName="nhánh mẫu",BranchID=7,isActive=true },
                    new Employee { EmployeeID=43,EmployeeCode="RAM43",LastName="HCNS",FirstName="mẫu",BranchID=7,isActive=true });
                db.Users.Add(new ApplicationUser { Id="preview",UserName="preview",EmployeeID=42,isActive=true });
                db.CandidateApplicants.Add(new CandidateApplicant { Id=12,CandidateCode="UV12",FullName="Nguyễn Văn Mẫu",AppliedPosition="Nhân viên phục vụ",Status=CandidateStatus.Hired,Branches=[new() { BranchId=7 }] });
                await db.SaveChangesAsync();
            }
            var day = new DateOnly(2026,12,8);
            var branches = new[] { new Branch { BranchId=7,BranchCode="RAM7",BranchName="Chi nhánh mẫu",isActive=true } };
            object model;
            var previewTempData = new TempDataDictionary(context, temp);
            string view, controller;
            var bag = new ViewDataDictionary(new EmptyModelMetadataProvider(),new ModelStateDictionary());
            bag["Branches"] = branches; bag["BranchId"] = 7;
            switch(page)
            {
                case "work-reports":
                    controller="WorkReports";view="_Content";
                    var reportTab=context.Request.Query["tab"].FirstOrDefault()??"employees";
                    var reportDimension=reportTab=="workspaces"?"workspace":"employee";
                    model=new WorkspaceReportPage{Filter=WorkspaceReportQuery.Normalize(new(){Tab=reportTab,DatePreset="all"},DateTime.UtcNow),GroupCount=1,
                        Groups=[new(){Id=reportDimension=="workspace"?10:42,Name=reportDimension=="workspace"?"Không gian mẫu":"Nhân viên mẫu",Total=3,Leaves=2,OpenLeaves=2,Progress=35,Overdue=1}],
                        Options=new(){["branch"]=[],["employee"]=[new(42,"Nhân viên mẫu")],["workspace"]=[new(10,"Không gian mẫu")]}};break;
                case "work-report-subject":
                    controller="WorkReports";view="_Subject";
                    var subjectFilter=WorkspaceReportQuery.Normalize(new(){Tab="details",DrillDimension=context.Request.Query["drillDimension"].FirstOrDefault()??"employee",DrillId=42,DatePreset="all"},DateTime.UtcNow);
                    var observedRows=new List<WorkTaskListItem>{
                        new(901,"RAM901","Công việc riêng tư của nhân viên",WorkTaskStatus.InProgress,WorkTaskPriority.High,35,DateTime.Today.AddDays(-1),"Nhân viên mẫu","Người giao mẫu",null,"Cá nhân",1,true,AssignedToEmployeeId:42,WorkspaceName:"Cá nhân"),
                        new(902,"RAM902","Công việc con riêng tư",WorkTaskStatus.InProgress,WorkTaskPriority.Normal,20,DateTime.Today.AddDays(1),"Nhân viên mẫu","Người giao mẫu",null,"Cá nhân",0,false,ParentTaskId:901,AssignedToEmployeeId:42,WorkspaceName:"Cá nhân"),
                        new(903,"RAM903","Đối chiếu kết quả trong không gian",WorkTaskStatus.Completed,WorkTaskPriority.Normal,100,DateTime.Today,"Nhân viên mẫu","Người giao mẫu",null,"Kiểm tra",0,false,AssignedToEmployeeId:42,WorkspaceId:10,WorkspaceName:"Không gian mẫu")};
                    var observedTree=new Dictionary<int,IReadOnlyList<WorkTaskListItem>>{{901,[observedRows[1]]}};
                    bag["ReportFilter"]=subjectFilter;bag["ChildrenByTask"]=observedTree;
                    model=new WorkReportSubject{Filter=subjectFilter,Name=subjectFilter.DrillDimension=="workspace"?"Không gian mẫu":"Nhân viên mẫu",View=context.Request.Query["view"].FirstOrDefault()??"list",GroupBy=context.Request.Query["groupBy"].FirstOrDefault()??"source",Total=3,Tasks=observedRows,Children=observedTree,Summary=new(){Total=3,Completed=1,Overdue=1,AverageProgress=60}};break;
                case "work-report-detail":
                    controller="MyWork";view="Details";bag["ReportReadOnly"]=true;bag["ManagedDetailController"]="WorkReports";bag["WorkflowCapabilities"]=new HashSet<string>();
                    model=new WorkTask{Id=901,Code="RAM901",Title="Công việc riêng tư của nhân viên",AssignedToEmployeeId=42,CreatedByEmployeeId=42,RowVersion=[1],
                        AssignedToEmployee=new(){EmployeeID=42,EmployeeCode="RAM42",LastName="Nhân viên",FirstName="mẫu"},CreatedByEmployee=new(){EmployeeID=42,EmployeeCode="RAM42",LastName="Người giao",FirstName="mẫu"},Progress=35};break;
                case "employee-edit-avatar":
                    controller="Employee";view="Edit";
                    model=new EmployeeEditViewModel {Employee=new Employee {EmployeeID=42,EmployeeCode="RAM42",LastName="Nhân viên",FirstName="Mẫu"},Profile=new EmployeeProfile {EmployeeID=42,AvatarPath="/uploads/employees/header-preview.png"}};
                    break;
                case "account-avatar":
                case "account-avatar-empty":
                    controller="Shared";view="_AccountMenu";model=true;
                    var headerEmployee=await db.Employees.Include(e=>e.Profile).SingleAsync(e=>e.EmployeeID==42);
                    headerEmployee.Profile??=new EmployeeProfile {EmployeeID=42};
                    headerEmployee.Profile.AvatarPath=page=="account-avatar"?"/uploads/employees/header-preview.png":null;
                    await db.SaveChangesAsync();
                    break;
                case "my-profile":
                case "my-profile-empty":
                    controller="MyProfile";view="Index";
                    model=new Employee {EmployeeID=42,EmployeeCode="RAM42",LastName="Nhân viên",FirstName="Mẫu",Profile=new EmployeeProfile {EmployeeID=42,AvatarPath=page=="my-profile"?"/uploads/employees/not-a-real-preview.jpg":null}};
                    break;
                case "attendance-devices":
                    controller="Attendance";view="Index";
                    bag["EditScope"]=await context.RequestServices.GetRequiredService<PermissionService>().GetScopeAsync("preview","AttendanceDevices.Edit");
                    model=new AttendanceController.Dashboard([
                        new(new AttendanceDevice {Id=9,Code="RAM9",Name="Máy đang hoạt động",BranchId=7,IsActive=true,IsRegistered=true,IsupDeviceId="RAM9"},"Chi nhánh mẫu",12),
                        new(new AttendanceDevice {Id=10,Code="RAM10",Name="Máy đã dừng",BranchId=7,IsActive=false,IsRegistered=true,IsupDeviceId="RAM10"},"Chi nhánh mẫu",15)],[],"registered");
                    if (!await db.AttendanceDevices.AnyAsync(d=>d.Id==9))
                    {
                        db.AttendanceDevices.AddRange(((AttendanceController.Dashboard)model).Registered.Select(r=>r.Device));
                        await db.SaveChangesAsync();
                    }
                    break;
                case "task-cards":
                    controller = "MyWork"; view = "Index";
                    if (!await db.WorkTasks.AnyAsync(task => task.Id == 810))
                    {
                        db.WorkTasks.AddRange(new WorkTask { Id = 810, Code = "RAM810", Title = "Kiểm thẻ", CreatedByEmployeeId = 42, AssignedToEmployeeId = 42, Privacy = WorkTaskPrivacy.Private, Status = WorkTaskStatus.InProgress },
                            new WorkTask { Id = 811, Code = "RAM811", Title = "Báo cáo tuần", CreatedByEmployeeId = 42, AssignedToEmployeeId = 42, Privacy = WorkTaskPrivacy.Private, Status = WorkTaskStatus.Completed },
                            new WorkTask { Id = 812, Code = "RAM812", Title = "Công việc con", CreatedByEmployeeId = 42, AssignedToEmployeeId = 42, ParentTaskId = 810, Privacy = WorkTaskPrivacy.Private });
                        await db.SaveChangesAsync();
                    }
                    bag["CurrentEmployeeId"] = 42; bag["CanCreateChildRow"] = true; bag["CanCreate"] = true;
                    bag["CanCreatePersonalGroups"] = true; bag["CanChangeTaskStatus"] = true;
                    var firstTask = new WorkTaskListItem(810, "RAM810", "Kiểm thẻ", WorkTaskStatus.InProgress, WorkTaskPriority.Normal,
                        100, day.ToDateTime(new TimeOnly(12, 0)), "Nguyễn Như Hoàng", "Nguyễn Như Hoàng", null, null, 1, true,
                        CreatedByEmployeeId: 42, AssignedToEmployeeId: 42);
                    var secondTask = new WorkTaskListItem(811, "RAM811", "Báo cáo tuần với tiêu đề dài để kiểm tra xuống dòng trên điện thoại", WorkTaskStatus.Completed, WorkTaskPriority.Normal,
                        100, day.ToDateTime(new TimeOnly(17, 0)), "Nhân viên mẫu", "Người giao mẫu", null, null, 0, false);
                    var childTask = new WorkTaskListItem(812, "RAM812", "Kiểm tra chi tiết công việc con", WorkTaskStatus.Todo, WorkTaskPriority.Normal,
                        0, day.ToDateTime(new TimeOnly(15, 0)), "Nhân viên mẫu", "Người giao mẫu", null, null, 0, false, ParentTaskId: 810);
                    var childTree = new Dictionary<int, IReadOnlyList<WorkTaskListItem>> { [810] = new[] { childTask } };
                    bag["ChildrenByTask"] = childTree;
                    model = new MyWorkViewModel { Page = 1, PageSize = 25, Total = 3, Tasks = new[] { firstTask, secondTask },
                        DisplayGroups = WorkPersonalGrouping.Build("source",new[]{firstTask,secondTask,childTask}.Select(t=>new WorkPersonalGroupingFact(t.Id,t.ParentTaskId,1,null,t.Status,t.Priority,t.Progress,t.Id!=810)).ToList(),
                            [firstTask,secondTask,childTask],[new(1,"Viễn thông","#dc2626",3,false,0)],[],false,new Dictionary<int,IReadOnlyList<string>>()),
                        Groups = new[] { new WorkPersonalGroupItem(1, "Viễn thông", "#dc2626", 3, false, 0) },
                        PersonalGroupByTask = new Dictionary<int, int?> { [810] = 1, [811] = 1, [812] = 1 }, ChildrenByTask = childTree };
                    break;
                case "copy-dialog":
                    controller = "MyWork"; view = "_CopyTaskDialog";
                    var wholeTree = context.Request.Query["includeChildren"] == "true";
                    WorkBlueprintNode CopyNode(int key,int? parent,int id,string title)=>new() { Key=key,ParentKey=parent,SourceTaskId=id,SourceVersion="AQ==",Title=title,Description="Mô tả từ nguồn",AssigneeId=42,OriginalAudience=[42],Privacy=WorkTaskPrivacy.Private,Priority=WorkTaskPriority.Normal,Weight=1,StartOffsetMinutes=0,DueOffsetMinutes=120,Checklists=["Checklist nguồn"] };
                    var copyTree = new WorkTaskBlueprint { Nodes = [CopyNode(1,null,810,"Công việc nguồn")] };
                    copyTree.Nodes[0].ReportSchemaJson=JsonSerializer.Serialize(new[] { new WorkReportField { Key="result",Name="Kết quả",Type=WorkReportFieldType.Text } });
                    if (wholeTree) copyTree.Nodes.AddRange([CopyNode(2,1,812,"Công việc con"),CopyNode(3,2,813,"Công việc cháu")]);
                    bag["Employees"]=new[] {new WorkEmployeeLookup(42,"RAM42","Nhân viên mẫu",null,null)};
                    bag["Blueprint"] = copyTree;
                    model = new WorkTaskSpawnModel { SourceTaskId = 810, IncludeChildren = wholeTree, Title = "Công việc nguồn", StartsAtLocal = new DateTime(2026, 12, 13, 8, 0, 0), SourceHash = "synthetic-source-version" };
                    break;
                case "profile-comparison":
                case "my-profile-comparison":
                case "profile-file-comparison":
                case "my-profile-file-comparison":
                    controller = page.StartsWith("my-",StringComparison.Ordinal) ? "MyProfile" : "EmployeeChangeRequests";
                    view = controller == "EmployeeChangeRequests" ? "Details" : "RequestDetails";
                    var approver = new Employee { EmployeeID = 43, LastName = "Người", FirstName = "duyệt mẫu" };
                    bag["ApprovalTimeline"] = new ApprovalInstance { Id = 901, Status = ApprovalInstanceStatus.Pending, CurrentStep = 1,
                        Steps = [new() { StepOrder = 1, Status = ApprovalStepStatus.Pending, Approvers = [new() { EmployeeId = 43, UserId = "reviewer", Employee = approver }] },
                            new() { StepOrder = 2, Status = ApprovalStepStatus.Waiting }] };
                    model = new EmployeeChangeRequest { RequestID = 902, EmployeeID = 42,
                        Employee = new Employee { EmployeeID = 42, EmployeeCode = "RAM42", LastName = "Nhân viên", FirstName = "mẫu" }, Status = "Pending", RequestDate = DateTime.Now,
                        Details = [new() { FieldKey = "PermanentProvinceCode", OldValue = "null", NewValue = "\"01\"" },
                            new() { FieldKey = "BankAccount.Add", OldValue = "null", NewValue = JsonSerializer.Serialize(new { BankName = "Ngân hàng mẫu", AccountNumber = "001234", IsPrimary = true, Note = (string?)null }) },
                            new() { FieldKey = "IdentityIssueDate", OldValue = "null", NewValue = "\"2026-12-13T00:00:00\"" },
                            new() { FieldKey = "FirstName", OldValue = "\"Tên cũ\"", NewValue = JsonSerializer.Serialize("<script>window.profileUnsafe=true</script>") }] };
                    if(page.Contains("file-comparison",StringComparison.Ordinal))
                    {
                        var request=(EmployeeChangeRequest)model;
                        string Fixture(string folder,string extension,byte[] bytes)
                        {
                            var relative="/uploads/"+folder+"/"+Guid.NewGuid().ToString("N")+extension;
                            var path=Path.Combine(root,"wwwroot",relative.TrimStart('/'));
                            Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,bytes);previewFiles.Add(path);return relative;
                        }
                        var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6p1sAAAAASUVORK5CYII=");
                        var old=Fixture("employees",".png",png);
                        var proposed=Fixture("pending-employee-documents/42",".png",png);
                        var pdf=Fixture("pending-employee-documents/42",".pdf",System.Text.Encoding.UTF8.GetBytes("%PDF-1.4\npreview"));
                        request.Details.Add(new(){DetailID=101,FieldKey="Profile.AvatarPath",OldValue=JsonSerializer.Serialize(old),NewValue=JsonSerializer.Serialize(proposed)});
                        request.Details.Add(new(){DetailID=102,FieldKey="Document.Add",NewValue=JsonSerializer.Serialize(new{DocumentName="Hồ sơ đề xuất",DocumentType="PDF",FileName="Hồ sơ tiếng Việt.pdf",FileSize=100,FilePath=pdf,StoredFileName=Path.GetFileName(pdf)})});
                    }
                    break;
                case "paging":
                {
                    controller="Shared";view="_ServerPaging";
                    var size=int.TryParse(context.Request.Query["pageSize"],out var requestedSize)&&requestedSize is 25 or 50 or 100?requestedSize:25;
                    model=new PageInfo(Math.Clamp(int.TryParse(context.Request.Query["page"],out var currentPage)?currentPage:1,1,5000/size),size,5000);break;
                }
                case "device-details":
                    controller="Shared";view="RecordDetails";
                    model=new RecordDetailsViewModel("Chi tiết thiết bị chấm công","Attendance",13,
                        [new("Mã thiết bị","TB00013"),new("Tên thiết bị","Thiết bị mẫu"),new("ISUP Device ID","RAMTEST")],"Device");break;
                case "messages":
                    controller="Shared";view="_PageMessages";model=new object();
                    previewTempData["Success"]="Cập nhật tài khoản thành công!";
                    previewTempData["SuccessMessage"]="Cập nhật tài khoản thành công!";
                    if(context.Request.Query.ContainsKey("error"))previewTempData["Error"]="Không thể xóa chức vụ: đang có 3 nhân viên sử dụng.";
                    break;
                case "workflows":
                    controller="Branch";view="Workflows";
                    model=new ApprovalWorkflowPage([new(7,"Chi nhánh mẫu"),new(8,"Cơ sở mẫu thứ hai")],7,ApprovalRequestTypes.WorkSchedule);break;
                case "schedule": controller="WorkSchedule";view="Index";model=new object();break;
                case "attendance":
                    controller="PersonalAttendance";view="Index";
                    bag["CanEditReceivedPunch"] = context.Request.Query["adminEdit"] == "true";
                    var month=day.AddDays(1-day.Day);var punchDay=month.AddDays(1);
                    var densePunches=Enumerable.Range(0,15).Select(i=>new DateTimeOffset(punchDay.ToDateTime(new TimeOnly(8,0)),TimeSpan.FromHours(7)).AddMinutes(i*35)).ToArray();
                    bag["ManagedAttendanceEmployee"]="NVTEST · Nhân viên kiểm tra giao diện";bag["ManagedAttendanceEmployeeId"]=42;
                    model=new PersonalAttendanceViewModel(month,new Dictionary<DateOnly,IReadOnlyList<WorkSchedule>>(),
                        new Dictionary<DateOnly,IReadOnlyList<DateTimeOffset>>{{punchDay,densePunches}},
                        new Dictionary<DateOnly,IReadOnlyList<string>>(),new Dictionary<DateOnly,IReadOnlyList<string>>(),
                        new Dictionary<DateOnly,IReadOnlyList<PersonalShiftResult>>())
                        { PunchEvidence = densePunches.Select((time,index)=>new AttendancePunchEvidence(901+index,time,9,7,42)).ToArray() };break;
                case "punch-edit":
                    controller="ManagedAttendance";view="_EditPunch";
                    model=new AttendancePunchEditModel { Id=901,EmployeeId=42,
                        OriginalTime=new DateTimeOffset(day.Year,day.Month,2,8,7,31,TimeSpan.FromHours(7)),
                        LocalTime=new DateTime(day.Year,day.Month,2,8,7,31) };break;
                case "login":
                    controller="Account";view="Login";model=new object();break;
                case "probation-convert":
                    controller="CandidateApplicants";view="ConvertToProbation";
                    model=new CandidateProbationForm { Id=12,RowVersion="AQ==",LastName="Nguyễn Văn",FirstName="Mẫu",StartsOn=day,
                        Candidate=new CandidateApplicant { Id=12,CandidateCode="UV12",FullName="Nguyễn Văn Mẫu",AppliedPosition="Nhân viên phục vụ",Status=CandidateStatus.Hired },
                        Branches=[new("Chi nhánh mẫu","7")],Departments=[new("Nhà hàng","1")],Positions=[new("Nhân viên phục vụ","1")] };break;
                case "probation-confirm":
                    controller="Employee";view="ConfirmOfficial";
                    model=new ConfirmOfficialForm { Id=42,RowVersion="AQ==",OfficialFrom=day,
                        Employee=new Employee { EmployeeID=42,EmployeeCode="NV42",LastName="Nguyễn Văn",FirstName="Mẫu",Branch=branches[0],EmploymentStage=EmploymentStage.Probation,ProbationStartDate=day.AddDays(-30),ProbationEndDate=day } };break;
                case "resign":
                    controller="Employee";view="Resign";model=new EmployeeResignationForm { Id=43,RowVersion="AQ==",
                        Employee=new Employee { EmployeeID=43,EmployeeCode="NV43",LastName="Nhân viên",FirstName="Mẫu" } };break;
                case "approvers":
                    controller="Branch";view="_WorkflowPanel";model=new BranchWorkflowPanel { BranchId=int.TryParse(context.Request.Query["id"],out var panelBranch)?panelBranch:7,RequestTypeCode=ApprovalRequestTypes.Find(context.Request.Query["requestType"].ToString())?.Code??ApprovalRequestTypes.WorkSchedule,DefaultLevel1=[42],DefaultLevel2=[43],ApproverNames=new Dictionary<int,string>{{42,"Trưởng chi nhánh mẫu"},{43,"HCNS mẫu"}},DefaultRequestTypes=[ApprovalRequestTypes.WorkSchedule],CanEdit=context.Request.Query["readOnly"]!="1",
                        AllRequestTypes=context.Request.Query["allRequestTypes"]=="true",
                        Employees=context.Request.Query["allRequestTypes"]=="true" ? [new BranchEmployeeRow(42,"RAM42","Nhân viên mẫu","Nhân sự","Chuyên viên",null,true,null)] : [],
                        EmployeeWorkflows=new Dictionary<int,IReadOnlyList<BranchEmployeeWorkflow>> { [42]=ApprovalRequestTypes.All.Select(t=>new BranchEmployeeWorkflow(42,t.Code,[],t.Code==ApprovalRequestTypes.Overtime ? [42] : [43],t.Code==ApprovalRequestTypes.Overtime ? "override" : "default",t.Code!=ApprovalRequestTypes.Payroll,t.Code is ApprovalRequestTypes.Payroll or ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.WorkSchedule)).ToArray() }
                    };break;
                case "closing":
                    controller="AttendanceClosing";view="_Branch";model=new AttendanceClosingBranch(1,7,"Chi nhánh mẫu",day.AddDays(1-day.Day),AttendanceClosingStatus.Draft,0,"AQ==",false,null,[],new HashSet<string>{"LockEditing","History"});break;
                case "calendar":
                    controller="MySchedule";view="Index";
                    if (!await db.WorkTasks.AnyAsync()) { db.WorkTasks.Add(new WorkTask { Id=801,Code="RAM801",Title="Kiểm tra chất lượng phục vụ chi nhánh",CreatedByEmployeeId=42,AssignedToEmployeeId=42,Status=WorkTaskStatus.InProgress,Progress=45,Priority=WorkTaskPriority.High }); await db.SaveChangesAsync(); }
                    model=new MyScheduleController.PersonalSchedule(day.AddDays(-1),day.AddDays(5),day,day,false,[],[],[]) { CalendarTasks = new Dictionary<DateOnly,IReadOnlyList<PersonalScheduleTaskPreview>> { [day]=[new() { Id=801,Title="Kiểm tra chất lượng phục vụ chi nhánh",Code="RAM801",Status=WorkTaskStatus.InProgress,Progress=45,Priority=WorkTaskPriority.High,StartAt=day.ToDateTime(new(8,0)),DueAt=day.ToDateTime(new(17,0)) }] } };break;
                case "article":
                    controller="News";view="Details";bag["CanManage"]=true;bag["CanPublish"]=true;
                    model=new NewsArticle { Id=1,Title="Thông báo lịch làm việc cuối năm",Summary="Cập nhật kế hoạch làm việc và các hoạt động dành cho nhân viên.",Body="Kính gửi toàn thể nhân viên,\n\nChi nhánh chủ động rà soát lịch làm việc và gửi HCNS xác nhận.\n\n<script>alert('encoded')</script>",AllEmployees=true,CreatedAt=DateTimeOffset.UtcNow };break;
                default: return Results.NotFound();
            }
            var route = new RouteData();route.Values["controller"]=controller;route.Values["action"]="Index";
            var action = new ActionContext(context,route,new ActionDescriptor());
            var found=engine.GetView(null,$"~/Views/{controller}/{view}.cshtml",false);
            if (!found.Success) throw new InvalidOperationException("Missing Razor preview: "+view);
            bag.Model=model;
            using var writer = new StringWriter();
            var vc=new ViewContext(action,found.View,bag,previewTempData,writer,new HtmlHelperOptions());
            await found.View.RenderAsync(vc);
            if (context.Request.Query.ContainsKey("fragment")) return Results.Content(writer.ToString(),"text/html; charset=utf-8");
            var scripts = page=="schedule" ? "<script src='/js/schedule-reviews.js'></script><script src='/js/work-shift.js' defer></script><script src='/js/work-schedule.js' defer></script>" : page=="attendance" ? "<script src='/js/personal-attendance.js'></script>" : "";
            if(page=="work-reports")scripts="<link rel='stylesheet' href='/css/work-analytics.css'><link rel='stylesheet' href='/css/work-reports.css'><script src='/js/work-charts.js'></script><script src='/js/work-task-editing.js'></script><script src='/js/work-management.js'></script><script src='/js/work-reports.js'></script>";
            return Results.Content("<!doctype html><html lang='vi'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'><link rel='stylesheet' href='/lib/bootstrap/dist/css/bootstrap.min.css'><link rel='stylesheet' href='/css/work-management.css'><link rel='stylesheet' href='/css/work-schedule.css'><link rel='stylesheet' href='/css/branch-workflow.css'><link rel='stylesheet' href='/css/news.css'><style>body{font-family:Arial;background:#f5f7fb;padding:24px}</style></head><body>"+writer+"<script src='/lib/bootstrap/dist/js/bootstrap.bundle.min.js'></script><script src='/js/ui-lifecycle.js'></script>"+scripts+"</body></html>","text/html");
        });
        await app.RunAsync("http://127.0.0.1:6063");
    }
    private sealed class PreviewStore : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)
        {
            var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,true,p.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(new(id,true,null,1,true,true,42,true,7,null),new(DataScopeV2.All,42,7,null,new HashSet<int>()),permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
}
