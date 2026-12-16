using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using NhatTanHRM.Services.Biometrics;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Tests.AuthorizationV2;

// Extension of the existing HTTP/RAM checks. Real MVC, Identity cookies, CSRF and V2 policies;
// no production Program, SQL provider, hosted business worker, device or external mail connection.
internal static class SystemHttpChecks
{
    private sealed record Result(string Area, string Name, string Status, int? HttpStatus = null, string? Detail = null);
    private static readonly List<Result> Results = [];
    private static readonly string Output = Path.GetFullPath("artifacts/full-system-20261208");
    private static readonly ConcurrentDictionary<string, Exception> Errors = new();
    private static readonly string Password = "SyntheticSystem123";

    public static async Task RunAsync(bool sqlReadOnly = false, bool serveReadUi = false, bool scheduleOnly = false, bool serveScheduleUi = false)
    {
        Directory.CreateDirectory(Output);
        var root = Path.Combine(Output, "ram-files", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "wwwroot"));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
            EnvironmentName = "Development", ContentRootPath = root, WebRootPath = Path.Combine(root, "wwwroot"),
            ApplicationName = typeof(HomeController).Assembly.FullName });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Documents:StoragePath"] = Path.Combine(root, "PrivateUploads", "Documents");
        builder.Logging.ClearProviders();
        builder.Configuration["WorkRecurring:Enabled"] = "false";
        foreach (var type in ApprovalRequestTypes.All) builder.Configuration["ApprovalWorkflow:Enabled:" + type.Code] = "true";
        var memory = "system-http-" + Guid.NewGuid();
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddDbContext<ApplicationDbContext>(o => {
            if(sqlReadOnly)o.UseSqlServer("Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM System ReadOnly HTTP;ApplicationIntent=ReadOnly")
                .AddInterceptors(new ReadOnlyGuard());
            else o.UseInMemoryDatabase(memory).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
        });
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o => {
            o.Password.RequiredLength = 8; o.Password.RequireNonAlphanumeric = false;
        }).AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        builder.Services.ConfigureApplicationCookie(o => {
            o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/AccessDenied";
            o.Cookie.Name = ".SystemHttpSynthetic.Identity";
        });
        builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton(new DatabaseStartupStatus(true, []));
        builder.Services.AddAuthorizationV2();
        builder.Services.AddScoped<PermissionService>();
        builder.Services.AddSingleton(new AdministrativeAddressService(Path.GetFullPath("src/NhatTanHRM.Web/Data/AdministrativeAddress"),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AdministrativeAddressService>.Instance));
        builder.Services.AddScoped<AdministrativeAddressPersistence>();
        builder.Services.AddScoped<ApprovalWorkflowService>();
        builder.Services.AddScoped<EmployeeSeparationService>();
        builder.Services.AddScoped<CompanyDocumentStorage>();
        builder.Services.AddScoped<CompanyDocumentService>();
        builder.Services.AddScoped<WorkRequestFinalApprovalService>();
        builder.Services.AddScoped<AttendanceExplanationFinalApprovalService>();
        builder.Services.AddScoped<EmployeeChangeRequestFinalApprovalService>();
        builder.Services.AddScoped<EmployeeAccountEmailService>();
        builder.Services.AddScoped<CandidateProbationService>();
        builder.Services.AddScoped<WorkRequestAttachmentService>();
        builder.Services.AddScoped<WorkRequestNotificationAccess>();
        builder.Services.AddScoped<PersonalAttendanceReport>();
        builder.Services.AddScoped<AttendancePunchEditor>();
        builder.Services.AddScoped<AttendanceClosingService>();
        builder.Services.AddScoped<WorkTaskAutoStartService>();
        builder.Services.AddScoped<NotificationInbox>();
        builder.Services.AddScoped<DashboardService>();
        builder.Services.AddScoped<ExecutiveDashboardService>();
        builder.Services.AddScoped<PasswordRecoveryService>();
        builder.Services.AddSingleton<IPasswordRecoveryEmailSender, NoMail>();
        builder.Services.AddSingleton<BrowserPushStore>();
        builder.Services.AddSingleton<BrowserPushSender>();
        builder.Services.AddHttpClient();
        builder.Services.AddScoped<BiometricAccess>();
        builder.Services.AddScoped<BiometricAutoSync>();
        builder.Services.AddScoped<EmployeeBiometricService>();
        builder.Services.AddScoped<BiometricBulkCoordinator>();
        builder.Services.AddSingleton<BiometricTemplateProtector>();
        builder.Services.AddSingleton<IBiometricWorkerClient, NoDevice>();
        builder.Services.AddSingleton<PayrollFormulaEngine>();
        builder.Services.AddScoped<PayrollCalculationService>();
        builder.Services.AddScoped<PayrollSetupService>();
        builder.Services.AddScoped<PayrollBatchService>();
        builder.Services.AddSingleton<PayrollPayslipPdf>();
        builder.Services.AddScoped<PayrollReportingService>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        builder.Services.AddControllersWithViews(o => {
            o.Filters.AddService<AuthorizationIdentityFilterV2>();
            o.Filters.AddService<AuthorizationEnforcementFilterV2>();
        }).AddApplicationPart(typeof(HomeController).Assembly);
        await using var app = builder.Build();
        app.Use(async (context, next) => {
            try { await next(context); }
            catch (Exception error) {
                Errors[context.TraceIdentifier] = error;
                context.Response.Clear(); context.Response.StatusCode = 500;
                context.Response.Headers["X-System-Exception"] = context.TraceIdentifier;
                await context.Response.WriteAsync("Synthetic HTTP test exception.");
            }
        });
        app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
        app.UseMiddleware<AuthorizationUploadBoundaryV2>();
        app.UseStaticFiles(new StaticFileOptions { FileProvider = new CompositeFileProvider(
            new PhysicalFileProvider(Path.Combine(root, "wwwroot")), new PhysicalFileProvider(Path.GetFullPath("src/NhatTanHRM.Web/wwwroot"))) });
        app.MapControllers();
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        var readSecret=Guid.NewGuid().ToString("N");
        if(sqlReadOnly)app.MapPost("/__system/read-actor",async(HttpContext context,UserManager<ApplicationUser> users,SignInManager<ApplicationUser> signIn)=>{
            if(context.Request.Headers["X-Read-Secret"]!=readSecret)return Microsoft.AspNetCore.Http.Results.NotFound();
            var id=await context.Request.ReadFromJsonAsync<string>();
            var user=id==null?null:await users.FindByIdAsync(id);
            if(user==null || !user.isActive)return Microsoft.AspNetCore.Http.Results.NotFound();
            // Fixture-local cookie only: SignInAsync neither changes grants nor persists login state.
            await signIn.SignInAsync(user,false);return Microsoft.AspNetCore.Http.Results.NoContent();
        });
        if(!sqlReadOnly)await Seed(app.Services);
        if (serveScheduleUi && !sqlReadOnly)
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.WorkTasks.Add(new() { Id = 9001, Title = "RAM deadline modal", CreatedByEmployeeId = 1,
                AssignedToEmployeeId = 1, Status = WorkTaskStatus.InProgress,
                StartAt = new DateTime(2026, 12, 14, 8, 0, 0), DueAt = new DateTime(2026, 12, 16, 17, 0, 0), RowVersion = [1] });
            await db.SaveChangesAsync();
        }
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        if (serveScheduleUi)
        {
            Console.WriteLine("SYNTHETIC_SCHEDULE_UI=" + address);
            await app.WaitForShutdownAsync();
            return;
        }
        if(sqlReadOnly && serveReadUi)
        {
            using var scope=app.Services.CreateScope();
            var actors=await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.AsNoTracking()
                .Where(u=>u.isActive && (u.LockoutEnd==null || u.LockoutEnd<DateTimeOffset.UtcNow))
                .OrderBy(u=>u.EmployeeID.HasValue).Select(u=>new {u.Id,u.EmployeeID}).Take(8).ToArrayAsync();
            var directory=Path.GetFullPath("artifacts/mobile-review-20261209");Directory.CreateDirectory(directory);
            var session=Path.Combine(directory,"read-session.json");
            await File.WriteAllTextAsync(session,JsonSerializer.Serialize(new {address,secret=readSecret,actors}));
            try { await app.WaitForShutdownAsync(); } finally { File.Delete(session); }
            return;
        }
        if(sqlReadOnly){await SqlReadChecks(app.Services,address,readSecret);await app.StopAsync();return;}
        HttpClient Client() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true }) {
            BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(30) };
        using var anonymous = Client(); using var admin = Client(); using var hr = Client();
        using var employee = Client(); using var outsider = Client(); using var branch = Client();
        foreach (var (client, name) in new[] { (admin,"super"), (hr,"hr"), (employee,"employee"), (outsider,"outsider"), (branch,"branch") })
            await Login(client, name);
        if (scheduleOnly)
        {
            await ScheduleModalChecks(app.Services, admin, hr, employee);
            await app.StopAsync();
            if (Results.Any(r => r.Status == "FAIL")) throw new InvalidOperationException(JsonSerializer.Serialize(Results.Where(r => r.Status == "FAIL")));
            Console.WriteLine("PASS: real MVC schedule/modal HTTP checks; RAM data only.");
            return;
        }
        using (var inactive = Client()) {
            await Expect("Account", "Inactive account cannot log in", inactive, "/Account/Login", [200],
                new() { ["userName"]="inactive",["password"]=Password });
            await Expect("Account", "Inactive account still challenges after login attempt", inactive, "/Employee", [302,401]);
        }
        var actions = app.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
            .Where(a => a.ControllerTypeInfo.Assembly == typeof(HomeController).Assembly).ToArray();
        await File.WriteAllTextAsync(Path.Combine(Output,"mvc-inventory.json"),JsonSerializer.Serialize(actions.Select(a => new {
            Controller=a.ControllerName, Action=a.ActionName, Route=a.AttributeRouteInfo?.Template,
            Parameters=a.Parameters.Select(p=>new { p.Name,Type=p.ParameterType.Name }) }),new JsonSerializerOptions { WriteIndented=true }));
        // Exercise every registered GET declaration, including not-found/invalid-input paths. These are
        // robustness probes, not claims that every successful business workflow was exercised.
        foreach (var entry in EndpointRegistryV2.All.Where(e => e.Verb is "GET" or "*")) {
            if(entry.Controller=="EmployeeBiometrics")continue; // Devices are offline; excluded by the user.
            var action = actions.FirstOrDefault(a=>a.ControllerName==entry.Controller && a.ActionName==entry.Action);
            if (action == null) continue;
            var path = PathFor(action);
            if (entry.Controller == "Home" && entry.Action == "Error") continue;
            await Expect(entry.Controller,"Registered GET robustness " + entry.Action, admin,path,[200,204,301,302,400,401,403,404,405]);
            if (!AuthorizationPublicEndpointV2.IsPublic(entry,action))
                await Expect(entry.Controller,"Anonymous GET blocked " + entry.Action,anonymous,path,[302,401,403]);
        }
        // Positive personal pages are separate from an unlinked SuperAdmin's denial responses.
        foreach (var path in new[] { "/", "/MyProfile", "/MyProfile/RequestChange", "/MyProfile/MyRequests", "/MySchedule", "/PersonalAttendance",
            "/EmployeeContract/Mine", "/MyWork", "/MyWork/Create", "/WorkRequests", "/WorkRequests?kind=1", "/AttendanceExplanation",
            "/Notifications", "/MyPayslips", "/WorkReports?mode=personal", "/Workspaces/Create", "/Account/ChangePassword" })
            await Expect("Personal","Linked employee page " + path,employee,path,[200]);
        foreach(var size in new[]{25,50,100})
        {
            using var pagingResponse=await Expect("Paging","Work page size "+size,employee,"/MyWork?pageSize="+size,[200]);
            var pagingHtml=await pagingResponse.Content.ReadAsStringAsync();
            Record("Paging","Work selector retains "+size,Regex.IsMatch(pagingHtml,"<option(?=[^>]*value=\""+size+"\")(?=[^>]*selected)[^>]*>",RegexOptions.IgnoreCase));
        }
        using(var outsidePage=await Expect("Paging","Work clamps an out-of-range page",employee,"/MyWork?pageSize=100&page=99999",[200]))
        {
            var html=await outsidePage.Content.ReadAsStringAsync();
            var current=Regex.Match(html,"aria-current=\"page\"[^>]*>\\s*([0-9]+)");
            Record("Paging","Clamped work page remains selectable",current.Success&&int.Parse(current.Groups[1].Value)<99999);
        }
        using(var invalidSize=await Expect("Paging","Work handles an unsupported page size",employee,"/MyWork?pageSize=-1",[200]))
            Record("Paging","Unsupported size falls back to 25",Regex.IsMatch(await invalidSize.Content.ReadAsStringAsync(),"<option(?=[^>]*value=\"25\")(?=[^>]*selected)[^>]*>",RegexOptions.IgnoreCase));
        foreach (var path in new[] { "/Employee", "/AccountManagement", "/Branch/Create", "/Payroll", "/AttendanceClosing", "/AuthorizationV2/Defaults" })
            await Expect("Authorization","Employee cannot manage " + path,employee,path,[302,401,403]);
        foreach (var path in new[] { "/Employee/Details/4", "/Employee/Edit/4", "/EmployeeContract/Details/2", "/Branch/Edit/2" })
            await Expect("Authorization","Own-branch actor cannot read another branch " + path,branch,path,[302,403,404]);
        // Every mutation endpoint must challenge anonymous callers before model binding/persistence.
        foreach (var entry in EndpointRegistryV2.All.Where(e=>e.Verb=="POST")) {
            if(entry.Controller=="EmployeeBiometrics")continue;
            var action = actions.FirstOrDefault(a=>a.ControllerName==entry.Controller && a.ActionName==entry.Action);
            if (action == null || AuthorizationPublicEndpointV2.IsPublic(entry,action)) continue;
            await Expect(entry.Controller,"Anonymous POST blocked " + entry.Action,anonymous,PathFor(action),[302,401,403],new(),false);
        }
        foreach (var path in new[] { "/Department/Create", "/Position/Create", "/ContractType/Create", "/Employee/Create", "/AccountManagement/Create",
            "/EmployeeContract/Create", "/CandidateApplicants/Create", "/WorkRequests/Create", "/MyWork/Create", "/CompanyHolidays/Edit" })
            await Expect("CSRF","Authenticated mutation without token " + path,hr,path,[400],new(),false);
        foreach(var action in actions.Where(a=>a.ControllerName=="AuthorizationV2" && a.MethodInfo.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute),true).Length>0)){
            var path=PathFor(action);
            await Expect("Authorization admin","Anonymous administration POST blocked "+action.ActionName,anonymous,path,[302,401,403],new(),false);
            await Expect("Authorization admin","Ordinary employee administration POST blocked "+action.ActionName,employee,path,[302,401,403],new(),false);
            await Expect("Authorization admin","SuperAdmin administration POST requires CSRF "+action.ActionName,admin,path,[400],new(),false);
        }
        foreach(var path in new[]{"/AuthorizationV2/Defaults","/AuthorizationV2/Roles","/AuthorizationV2/Accounts","/AuthorizationV2/Account/employee","/AuthorizationV2/Preview/employee"})
            await Expect("Authorization admin","Actual administration editor "+path,admin,path,[200]);
        await ProbationHttpWrites(app.Services,admin,employee);
        await PersonnelWrites(app.Services,admin,hr,employee,outsider);
        await DocumentHttpWrites(app.Services,admin,branch,employee,anonymous);
        await app.StopAsync();
        await File.WriteAllTextAsync(Path.Combine(Output,"system-http-checks.json"),JsonSerializer.Serialize(Results,new JsonSerializerOptions { WriteIndented=true }));
        var failures=Results.Count(r=>r.Status=="FAIL");var limited=Results.Count(r=>r.Status=="LIMITED");
        Console.WriteLine($"SYSTEM HTTP: {Results.Count(r=>r.Status=="PASS")} passed, {failures} failed, {limited} provider-limited; {actions.Select(a=>a.ControllerName).Distinct().Count()} MVC controllers discovered. No SQL/worker/device accessed.");
        if(failures>0) throw new Exception("System HTTP checks failed; inspect system-http-checks.json.");
    }

    private static async Task DocumentHttpWrites(IServiceProvider services,HttpClient admin,HttpClient branch,HttpClient employee,HttpClient anonymous)
    {
        await Expect("Documents","Folder create POST through MVC",admin,"/Documents/Folder",[302],new(){["Name"]="HTTP documents",["BranchId"]="1",["DepartmentId"]="1"});
        int folderId;
        using(var scope=services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var folder=await db.CompanyDocumentFolders.SingleAsync(f=>f.Name=="HTTP documents");folderId=folder.Id;folder.RowVersion=[1];await db.SaveChangesAsync();
        }
        async Task Upload(string title,string name,byte[] bytes,bool token=true)
        {
            using var body=new MultipartFormDataContent();
            body.Add(new StringContent(folderId.ToString()),"FolderId");body.Add(new StringContent(title),"Title");
            if(token)body.Add(new StringContent((await Token(admin,"/Documents/Create"))!),"__RequestVerificationToken");
            body.Add(new ByteArrayContent(bytes),"File",name);
            using var response=await admin.PostAsync("/Documents/Create",body);
            Record("Documents",token?"Multipart upload reaches the document controller":"Multipart upload without CSRF is rejected",
                (int)response.StatusCode==(token?302:400) && (!token || response.Headers.Location?.OriginalString.StartsWith("/Documents/Details/",StringComparison.Ordinal)==true),
                response.Headers.Location?.OriginalString ?? await response.Content.ReadAsStringAsync());
        }
        await Upload("<script>document-fixture</script>","http.pdf",System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\nHTTP fixture"));
        int id;long versionId;int count;
        using(var scope=services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row=await db.CompanyDocuments.Include(d=>d.Versions).SingleAsync(d=>d.FolderId==folderId);row.RowVersion=[1];await db.SaveChangesAsync();
            id=row.Id;versionId=row.Versions.Single().Id;count=await db.CompanyDocuments.CountAsync();
        }
        using(var response=await Expect("Documents","Details render through Razor",admin,"/Documents/Details/"+id,[200]))
        {
            var html=await response.Content.ReadAsStringAsync();
            Record("Documents","Title is HTML encoded",html.Contains("&lt;script&gt;document-fixture&lt;/script&gt;")&&!html.Contains("<script>document-fixture</script>"));
            Record("Documents","Details display a protected version download",html.Contains("/Documents/Download/"+versionId)&&html.Contains("download="));
        }
        using(var response=await Expect("Documents","Private download returns uploaded bytes",admin,"/Documents/Download/"+versionId,[200]))
        {
            Record("Documents","Download is an attachment with no-store and nosniff",response.Content.Headers.ContentDisposition?.DispositionType=="attachment"&&response.Headers.CacheControl?.NoStore==true&&response.Headers.GetValues("X-Content-Type-Options").Contains("nosniff"));
            Record("Documents","Download preserves actual uploaded PDF bytes",(await response.Content.ReadAsByteArrayAsync()).SequenceEqual(System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\nHTTP fixture")));
        }
        await Expect("Documents","Anonymous private download is challenged",anonymous,"/Documents/Download/"+versionId,[302,401]);
        await Expect("Documents","No grant does not reveal the document library",employee,"/Documents",[302,403]);
        using(var scope=services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var folder=await db.CompanyDocumentFolders.SingleAsync(f=>f.Id==folderId);folder.BranchId=2;await db.SaveChangesAsync();
        }
        await Expect("Documents","Branch-scoped direct metadata is denied",branch,"/Documents/Details/"+id,[404]);
        await Expect("Documents","Branch-scoped direct version download is denied",branch,"/Documents/Download/"+versionId,[404]);
        await Upload("No CSRF","blocked.pdf",System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\nblocked"),false);
        await Expect("Documents","Archive with stale RowVersion preserves file",admin,"/Documents/Archive",[302],new(){["id"]=id.ToString(),["rowVersion"]="Ag==",["archived"]="true"});
        using(var scope=services.CreateScope())
            Record("Documents","Stale archive leaves document active and upload without CSRF leaves no row",!await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().CompanyDocuments.Where(d=>d.Id==id).Select(d=>d.IsArchived).SingleAsync()&&await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().CompanyDocuments.CountAsync()==count);
        await Expect("Documents","Archive POST through MVC",admin,"/Documents/Archive",[302],new(){["id"]=id.ToString(),["rowVersion"]="AQ==",["archived"]="true"});
        using(var response=await Expect("Documents","Archive list retains document",admin,"/Documents?archived=true",[200]))
            Record("Documents","Archived result includes retained title",(await response.Content.ReadAsStringAsync()).Contains("document-fixture"));
        using(var response=await Expect("Documents tree","Branch archive filter",admin,"/Documents?archived=true&branchId=2&keyword=document-fixture&pageSize=50",[200]))
        {
            var markup=await response.Content.ReadAsStringAsync();
            Record("Documents tree","Server renders a branch/departments tree",markup.Contains("data-document-branch=\"2\"")&&markup.Contains("data-document-department-link=\"1\""));
            Record("Documents tree","Search form retains selected branch",Regex.IsMatch(markup,"name=\"branchId\"[^>]*value=\"2\""));
            Record("Documents tree","Selected node and retained results render together",markup.Contains("aria-current=\"page\"")&&markup.Contains("document-fixture"));
            Record("Documents tree","Tree navigation retains status and search",WebUtility.HtmlDecode(markup).Contains("archived=True")&&WebUtility.HtmlDecode(markup).Contains("keyword=document-fixture"));
        }
        await Expect("Documents tree","Other branch filter remains hidden",branch,"/Documents?branchId=2",[404]);
        await Expect("Documents tree","Department requires branch",admin,"/Documents?departmentId=1",[400]);
        await Expect("Documents tree","Malformed branch is rejected",admin,"/Documents?branchId=invalid",[400]);
        await Expect("Documents tree","Non-office department URL is rejected",admin,"/Documents?branchId=2&departmentId=1",[404]);
        await Expect("Documents tree","Non-office department POST is rejected",admin,"/Documents/Folder",[200],new(){["Name"]="Forbidden department folder",["BranchId"]="2",["DepartmentId"]="1"});
        using(var response=await Expect("Documents tree","Office contextual folder form",admin,"/Documents/Folder?branchId=1&departmentId=1",[200]))
        {
            var markup=await response.Content.ReadAsStringAsync();
            Record("Documents tree","Office contextual folder form preselects organization",Regex.Matches(markup,"<option(?=[^>]*value=\"1\")(?=[^>]*selected)[^>]*>").Count==2);
        }
    }

    private static async Task ProbationHttpWrites(IServiceProvider services,HttpClient admin,HttpClient employeeClient)
    {
        var today=CandidateProbationService.Today;
        int employeesBefore,usersBefore,contractsBefore;
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            employeesBefore=await db.Employees.CountAsync();usersBefore=await db.Users.CountAsync();contractsBefore=await db.EmployeeContracts.CountAsync();
            db.CandidateApplicants.Add(new(){Id=890,CandidateCode="UVHTTP890",FullName="RAM HttpTrial",AppliedPosition="RAM",Status=CandidateStatus.Hired,
                RowVersion=[1],Branches=[new(){BranchId=1}]});await db.SaveChangesAsync();
        }
        await Expect("Probation","Conversion preview uses real MVC",admin,"/CandidateApplicants/ConvertToProbation/890",[200]);
        var form=new Dictionary<string,string>{["Id"]="890",["RowVersion"]="AQ==",["LastName"]="RAM",["FirstName"]="HttpTrial",["Gender"]="true",
            ["BranchId"]="1",["DepartmentId"]="1",["PositionId"]="1",["StartsOn"]=today.AddDays(-10).ToString("yyyy-MM-dd"),["ExpectedEnd"]=today.AddDays(10).ToString("yyyy-MM-dd")};
        await Expect("Probation","Conversion POST requires CSRF",admin,"/CandidateApplicants/ConvertToProbation/890",[400],form,false);
        await Expect("Probation","Ordinary employee cannot convert a candidate",employeeClient,"/CandidateApplicants/ConvertToProbation/890",[302,403],form);
        await Expect("Probation","Conversion POST creates trial employee",admin,"/CandidateApplicants/ConvertToProbation/890",[302],form);
        int id;
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var source=await db.CandidateApplicants.SingleAsync(c=>c.Id==890);
            Record("Probation","Candidate linked to one new trial employee",source.ConvertedEmployeeId!=null&&await db.Employees.CountAsync()==employeesBefore+1);
            id=source.ConvertedEmployeeId??-1;
            if(id<0)return;
            var person=await db.Employees.FindAsync(id);person!.EmploymentStageVersion=[2];
            db.WorkSchedules.Add(new(){Id=890,EmployeeId=id,BranchId=1,WorkDate=today,IsDayOff=true,Status=WorkScheduleStatus.Published});await db.SaveChangesAsync();
            Record("Probation","Conversion does not create accounts/contracts",await db.Users.CountAsync()==usersBefore&&await db.EmployeeContracts.CountAsync()==contractsBefore);
        }
        await Expect("Probation","Conversion POST replay is safe",admin,"/CandidateApplicants/ConvertToProbation/890",[302],form);
        using(var list=await Expect("Probation","Trial roster renders",admin,"/Employee/Probation?keyword=HttpTrial",[200]))
            Record("Probation","Trial is shown in probation roster",(await list.Content.ReadAsStringAsync()).Contains("HttpTrial"));
        using(var list=await Expect("Probation","Main employee roster renders",admin,"/Employee?keyword=HttpTrial",[200]))
            Record("Probation","Trial does not appear as an official employee",!(await list.Content.ReadAsStringAsync()).Contains("RAM HttpTrial"));
        await Expect("Probation","Official confirmation preview renders",admin,"/Employee/ConfirmOfficial/"+id,[200]);
        var confirm=new Dictionary<string,string>{["Id"]=id.ToString(),["RowVersion"]="Ag==",["OfficialFrom"]=today.ToString("yyyy-MM-dd"),["Reason"]="Đạt thử việc"};
        await Expect("Probation","Official confirmation requires CSRF",admin,"/Employee/ConfirmOfficial/"+id,[400],confirm,false);
        await Expect("Probation","Ordinary employee cannot confirm official status",employeeClient,"/Employee/ConfirmOfficial/"+id,[302,403],confirm);
        await Expect("Probation","Confirmation POST succeeds",admin,"/Employee/ConfirmOfficial/"+id,[302],confirm);
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var person=await db.Employees.FindAsync(id);
            Record("Probation","Confirmation preserves existing schedule and employee count",person!.EmploymentStage==EmploymentStage.Official &&
                await db.WorkSchedules.AnyAsync(s=>s.Id==890&&s.EmployeeId==id)&&await db.Employees.CountAsync()==employeesBefore+1);
        }
        using(var list=await Expect("Probation","Updated main roster renders",admin,"/Employee?keyword=HttpTrial",[200]))
            Record("Probation","Official employee is now in main roster",(await list.Content.ReadAsStringAsync()).Contains("RAM HttpTrial"));
        using(var list=await Expect("Probation","Updated probation roster renders",admin,"/Employee/Probation?keyword=HttpTrial",[200]))
            Record("Probation","Official employee leaves trial roster",!(await list.Content.ReadAsStringAsync()).Contains("RAM HttpTrial"));
        await Expect("Probation","Converted candidate cannot be deleted",admin,"/CandidateApplicants/Delete/890",[302],new(){["id"]="890"});
        await Expect("Probation","Source-linked employee cannot be deleted",admin,"/Employee/Delete/"+id,[302],new(){["id"]=id.ToString()});
        using(var scope=services.CreateScope())Record("Probation","Source candidate and employee remain",await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().CandidateApplicants.AnyAsync(c=>c.Id==890&&c.ConvertedEmployeeId==id));
    }

    private static async Task SqlReadChecks(IServiceProvider services,string address,string secret)
    {
        using var discovery=services.CreateScope();var db=discovery.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var actors=await db.Users.AsNoTracking().Where(u=>u.isActive && (u.LockoutEnd==null || u.LockoutEnd<DateTimeOffset.UtcNow))
            .OrderBy(u=>u.EmployeeID.HasValue).Select(u=>new {u.Id,u.EmployeeID}).Take(8).ToArrayAsync();
        var management=new[]{"/Home/Management","/Admin","/ExecutiveDashboard","/Employee","/AccountManagement","/Branch","/Department","/Position","/ContractType","/EmployeeContract","/CandidateApplicants","/EmployeeAddress","/WorkShift","/WorkSchedulePattern","/WorkSchedule","/ManagedAttendance","/Attendance/Events","/Attendance/Mappings","/AttendanceClosing","/LeaveManagement","/LeaveManagement/Balances","/OvertimeSettings","/CompanyHolidays","/WorkRequests/OvertimeReport","/ApprovalInbox","/WorkManagement","/Payroll","/PayrollOverview","/PayrollReports","/PayrollPayments","/SalarySettings","/PayrollComponents","/PayrollTemplates","/News","/AuthorizationV2/Defaults","/AuthorizationV2/Roles"};
        var personal=new[]{"/","/MyProfile","/MyProfile/RequestChange","/MyProfile/MyRequests","/MySchedule","/PersonalAttendance","/EmployeeContract/Mine","/WorkRequests","/WorkRequests?kind=1","/AttendanceExplanation","/MyWork","/MyWork?pageSize=50","/MyWork?pageSize=100&page=99999","/MyWork?pageSize=-1","/MyWork?view=calendar","/WorkReports?mode=personal","/MyPayslips","/Notifications"};
        var index=0;
        foreach(var actor in actors){
            using var client=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false}){BaseAddress=new Uri(address),Timeout=TimeSpan.FromSeconds(60)};
            using var login=new HttpRequestMessage(HttpMethod.Post,"/__system/read-actor"){Content=System.Net.Http.Json.JsonContent.Create(actor.Id)};
            login.Headers.Add("X-Read-Secret",secret);
            using var response=await client.SendAsync(login);
            if(response.StatusCode!=HttpStatusCode.NoContent)throw new Exception("Cannot establish read-only fixture identity.");
            foreach(var path in management.Concat(actor.EmployeeID.HasValue?personal:[])){
                using var result=await Expect("SQL read actor "+index,path,client,path,[200,204,302,400,403,404]);
                if(result.StatusCode==HttpStatusCode.Redirect && result.Headers.Location?.ToString().Contains("AccessDenied")==true){
                    var last=Results[^1];Results[^1]=last with {Status="NOT_GRANTED",Detail="Existing account lacks required permission/employee scope; grants unchanged."};
                }
            }
            if(actor.EmployeeID is int employee){
                foreach(var path in new[]{"/Employee/Details/"+employee,"/EmployeeEducation/Index?employeeId="+employee,"/SalarySettings/Detail?employeeId="+employee})
                    await Expect("SQL own record "+index,path,client,path,[200,302,403,404]);
            }
            index++;
        }
        await File.WriteAllTextAsync(Path.Combine(Output,"system-sql-read-checks.json"),JsonSerializer.Serialize(Results,new JsonSerializerOptions {WriteIndented=true}));
        Console.WriteLine($"SYSTEM SQL READ: actors={index}, pass={Results.Count(r=>r.Status=="PASS")}, not-granted={Results.Count(r=>r.Status=="NOT_GRANTED")}, fail={Results.Count(r=>r.Status=="FAIL")}. SQL writes blocked by interceptor; no devices contacted.");
        if(Results.Any(r=>r.Status=="FAIL"))throw new Exception("System SQL read checks failed.");
    }

    private sealed class ReadOnlyGuard:DbCommandInterceptor
    {
        private static void Read(DbCommand command){
            if(Regex.IsMatch(command.CommandText,@"\b(INSERT|UPDATE|DELETE|MERGE|CREATE|ALTER|DROP|TRUNCATE|EXEC|DBCC)\b",RegexOptions.IgnoreCase))
                throw new InvalidOperationException("Write SQL blocked in system read-only HTTP tests.");
        }
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand c,CommandEventData d,InterceptionResult<DbDataReader> r){Read(c);return r;}
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c,CommandEventData d,InterceptionResult<DbDataReader> r,CancellationToken ct=default){Read(c);return ValueTask.FromResult(r);}
        public override InterceptionResult<object> ScalarExecuting(DbCommand c,CommandEventData d,InterceptionResult<object> r){Read(c);return r;}
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand c,CommandEventData d,InterceptionResult<object> r,CancellationToken ct=default){Read(c);return ValueTask.FromResult(r);}
        public override InterceptionResult<int> NonQueryExecuting(DbCommand c,CommandEventData d,InterceptionResult<int> r)=>throw new InvalidOperationException("Non-query SQL blocked in read-only tests.");
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand c,CommandEventData d,InterceptionResult<int> r,CancellationToken ct=default)=>throw new InvalidOperationException("Non-query SQL blocked in read-only tests.");
    }

    private static string PathFor(ControllerActionDescriptor action)
    {
        var route=action.AttributeRouteInfo?.Template;
        var path=string.IsNullOrEmpty(route)?$"/{action.ControllerName}/{action.ActionName}":"/"+route.TrimStart('/');
        path=Regex.Replace(path,@"\{[^}]+\}","999999");
        var values=action.Parameters.Where(p=>p.Name is "id" or "employeeId" or "branchId" or "requestId" or "taskId" or "workspaceId")
            .Select(p=>Uri.EscapeDataString(p.Name)+"=999999");
        return path+(path.Contains('?')?"&":"?")+string.Join('&',values);
    }
    private static void Record(string area,string name,bool pass,string? detail=null)
    { Results.Add(new(area,name,pass?"PASS":"FAIL",Detail:detail));Console.WriteLine((pass?"PASS ":"FAIL ")+area+": "+name+(detail==null?"":" — "+detail)); }
    private static async Task<string?> Token(HttpClient client,string path)
    {
        using var response=await client.GetAsync(path);
        var html=await response.Content.ReadAsStringAsync();
        var match=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        return match.Success?WebUtility.HtmlDecode(match.Groups[1].Value):null;
    }
    private static async Task Login(HttpClient client,string name)
    {
        await Expect("Account","Real Identity cookie login " + name,client,"/Account/Login",[302],new() { ["userName"]=name,["password"]=Password });
    }
    private static async Task<HttpResponseMessage> Expect(string area,string name,HttpClient client,string path,int[] statuses,
        Dictionary<string,string>? form=null,bool csrf=true)
    {
        using var request=new HttpRequestMessage(form==null?HttpMethod.Get:HttpMethod.Post,path);
        if(form!=null){
            var fields=new Dictionary<string,string>(form);
            if(csrf){var token=await Token(client,"/Account/ChangePassword")??await Token(client,"/Account/Login");if(token!=null)fields["__RequestVerificationToken"]=token;}
            request.Content=new FormUrlEncodedContent(fields);
        }
        var response=await client.SendAsync(request);
        var code=(int)response.StatusCode;var status=statuses.Contains(code)?"PASS":"FAIL";string? detail=status=="FAIL"?response.Headers.Location?.ToString():null;
        if(response.Headers.TryGetValues("X-System-Exception",out var ids) && Errors.TryGetValue(ids.Single(),out var exception)) {
            detail=exception.ToString();
            if(detail.Contains("Relational-specific methods") || detail.Contains("InMemoryEventId") ||
                detail.Contains("may only be used within Entity Framework LINQ queries") || detail.Contains("not supported by the 'InMemory'")) status="LIMITED";
        }
        Results.Add(new(area,name,status,code,detail));
        Console.WriteLine($"{status} {area}: {name} HTTP {code}"+(detail==null?"":" — "+detail.Split('\n')[0]));
        return response;
    }

    private static async Task Seed(IServiceProvider services)
    {
        using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach(var name in new[]{"SuperAdmin","Admin","Employee","BranchManager"}) await roles.CreateAsync(new IdentityRole(name));
        db.Branches.AddRange(new Branch {BranchId=1,BranchCode="RAM01",BranchName="RAM branch one",SortOrder=1,WorkScope=BranchWorkScope.Department},new Branch {BranchId=2,BranchCode="RAM02",BranchName="RAM branch two",SortOrder=2});
        db.Departments.Add(new Department {DepartmentId=1,DepartmentCode="PB01",DepartmentName="RAM department"});
        db.Positions.Add(new Position {PositionId=1,PositionCode="CV01",PositionName="RAM position"});
        db.ContractTypes.Add(new ContractType {ContractTypeID=1,ContractTypeCode="LHD01",ContractTypeName="RAM contract type"});
        foreach(var (id,name,branch) in new[]{(1,"hr",1),(2,"branch",1),(3,"employee",1),(4,"outsider",2)}) {
            db.Employees.Add(new Employee {EmployeeID=id,EmployeeCode="NV"+id.ToString("D6"),FirstName=name,LastName="Synthetic",BranchID=branch,DepartmentID=1,PositionID=1,
                Profile=new EmployeeProfile {Nationality="Việt Nam"}});
        }
        await db.SaveChangesAsync();
        foreach(var (name,employee,role) in new[]{("super",(int?)null,"SuperAdmin"),("hr",(int?)1,"Admin"),("branch",(int?)2,"BranchManager"),("employee",(int?)3,"Employee"),("outsider",(int?)4,"Employee"),("inactive",(int?)null,"Employee")}) {
            var user=new ApplicationUser {Id=name,UserName=name,EmployeeID=employee,isActive=name!="inactive"};
            var created=await users.CreateAsync(user,Password);if(!created.Succeeded)throw new Exception(string.Join(';',created.Errors.Select(e=>e.Description)));
            await users.AddToRoleAsync(user,role);
            db.AuthV2UserScopes.Add(new UserScopeV2 {UserId=name,Kind=name=="branch"?DataScopeV2.OwnBranch:employee.HasValue && role=="Employee"?DataScopeV2.Self:DataScopeV2.All,ActorUserId="super",UpdatedAt=DateTimeOffset.UtcNow});
        }
        foreach(var p in PermissionCatalogV2.All){
            db.AuthV2Permissions.Add(new PermissionV2 {Id=p.Id,Code=p.Code,CodeNormalized=p.Code.ToUpperInvariant(),Category=p.Category,ActionType=p.ActionType});
            foreach(var dep in p.Dependencies)db.AuthV2PermissionDependencies.Add(new(){PermissionId=p.Id,RequiredPermissionId=PermissionCatalogV2.Find(dep)!.Id});
            if(p.Category==PermissionCategoryV2.Personal)db.DefaultPermissions.Add(new(){PermissionId=p.Id,ActorUserId="super",UpdatedAt=DateTimeOffset.UtcNow});
            if(p.Code=="Accounts.ChangeOwnPassword")db.AuthV2RoleGrants.Add(new(){RoleId=(await roles.FindByNameAsync("Employee"))!.Id,PermissionId=p.Id,ActorUserId="super",UpdatedAt=DateTimeOffset.UtcNow});
            foreach(var role in await roles.Roles.Where(r=>r.Name=="Admin" || r.Name=="BranchManager").Select(r=>r.Id).ToArrayAsync())
                db.AuthV2RoleGrants.Add(new(){RoleId=role,PermissionId=p.Id,ActorUserId="super",UpdatedAt=DateTimeOffset.UtcNow});
        }
        db.AuthV2SuperAdmin.Add(new(){UserId="super"});db.AuthV2PolicyState.Add(new(){ActorUserId="super",Version=1,UpdatedAt=DateTimeOffset.UtcNow});
        db.EmployeeContracts.AddRange(new EmployeeContract {ContractID=1,ContractCode="HD000001",EmployeeID=3,ContractTypeID=1,StartDate=DateTime.Today.AddDays(-30),Status=ContractStatus.Active,BasicSalary=10_000_000},
            new EmployeeContract {ContractID=2,ContractCode="HD000002",EmployeeID=4,ContractTypeID=1,StartDate=DateTime.Today.AddDays(-30),Status=ContractStatus.Active});
        db.LeaveTypes.Add(new(){Id=1,Code="RAM",Name="RAM unpaid",IsActive=true,Unit=RequestUnit.Day});
        await db.SaveChangesAsync();
    }

    private static async Task ScheduleModalChecks(IServiceProvider services, HttpClient admin, HttpClient hr, HttpClient employee)
    {
        await Expect("Schedule", "Unlinked SuperAdmin loads schedule copy people", admin, "/WorkSchedule/CopyPeople", [200]);
        using (var previewRequest = new HttpRequestMessage(HttpMethod.Post, "/WorkSchedule/Plan"))
        {
            previewRequest.Headers.Add("RequestVerificationToken", await Token(admin, "/WorkSchedule"));
            previewRequest.Content = new StringContent(JsonSerializer.Serialize(new { operation = "copy", branchId = 0, copyTarget = "all", policy = "skip",
                start = "2026-12-14", end = "2026-12-14", sourceStart = "2026-12-13", sourceEnd = "2026-12-13" }), System.Text.Encoding.UTF8, "application/json");
            using var previewResponse = await admin.SendAsync(previewRequest);
            Record("Schedule", "SuperAdmin previews copying all employees without a branch filter", previewResponse.StatusCode == HttpStatusCode.OK,
                "HTTP " + (int)previewResponse.StatusCode + " " + previewResponse.Headers.Location);
        }
        var config = new ShiftConfiguration("Ca RAM", null, "#112233", 1, 0, 0, 30, 30, 30, 30,
            [new("08:00", "17:00", 0, 0, true, true, [new("12:00", "13:00", 0, 0, false)])]);
        admin.DefaultRequestHeaders.Add("X-Record-Modal", "1");
        using var createPage = await Expect("Shift", "Modal create form opens", admin, "/WorkShift/Edit", [200]);
        var html = await createPage.Content.ReadAsStringAsync();
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Record("Shift", "Modal create form contains antiforgery token", token.Success);
        var fields = new Dictionary<string, string> { ["Id"] = "", ["Code"] = "", ["BranchIds"] = "1",
            ["Configuration"] = JsonSerializer.Serialize(config, ShiftRules.Json), ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value) };
        using var saved = await Expect("Shift", "Modal creates a new shift through MVC", admin, "/WorkShift/Edit", [200], fields, false);
        var savedText = await saved.Content.ReadAsStringAsync();
        Record("Shift", "Modal save returns success JSON", savedText.Contains("\"success\":true"), savedText[..Math.Min(500, savedText.Length)]);
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var shift = await db.WorkShifts.AsNoTracking().SingleAsync(s => s.Configuration.Contains("Ca RAM"));
        using var copyPage = await Expect("Shift", "Modal copy form opens", admin, "/WorkShift/Edit/" + shift.Id + "?copy=true", [200]);
        var copyHtml = await copyPage.Content.ReadAsStringAsync();
        var copyConfiguration = Regex.Match(copyHtml, "<input(?=[^>]*name=\"Configuration\")(?=[^>]*value=\"([^\"]*)\")[^>]*>");
        var copyToken = Regex.Match(copyHtml, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        var copyId = Regex.Match(copyHtml, "<input(?=[^>]*name=\"Id\")(?=[^>]*value=\"([^\"]*)\")[^>]*>");
        Record("Shift", "Rendered copy form clears the source ID from ModelState", copyId.Success && copyId.Groups[1].Value == "");
        fields["Id"] = WebUtility.HtmlDecode(copyId.Groups[1].Value);
        fields["Code"] = "";
        fields["Configuration"] = WebUtility.HtmlDecode(copyConfiguration.Groups[1].Value);
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(copyToken.Groups[1].Value);
        using var copySaved = await Expect("Shift", "Modal saves a copied shift with the source route ID still present", admin, "/WorkShift/Edit/" + shift.Id, [200], fields, false);
        var copySavedText = await copySaved.Content.ReadAsStringAsync();
        Record("Shift", "Modal copied shift returns success JSON", copySavedText.Contains("\"success\":true"), copySavedText[..Math.Min(500, copySavedText.Length)]);
        Record("Shift", "Modal copy persists a separate shift and retains original", await db.WorkShifts.CountAsync(s => s.Configuration.Contains("Ca RAM")) == 2);
        admin.DefaultRequestHeaders.Remove("X-Record-Modal");
        using var newsPage = await Expect("News", "Text announcement form opens", admin, "/News/Edit", [200]);
        var newsHtml = await newsPage.Content.ReadAsStringAsync();
        var fileInput = Regex.Match(newsHtml, "<input(?=[^>]*type=\"file\")(?=[^>]*name=\"Files\")[^>]*>");
        Record("News", "Attachment input has no implicit required validation", fileInput.Success && !fileInput.Value.Contains("data-val-required") && !Regex.IsMatch(fileInput.Value, "\\srequired(?:[\\s=>])"));
        var newsToken = Regex.Match(newsHtml, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        using var newsForm = new MultipartFormDataContent();
        foreach (var field in new Dictionary<string,string> { ["Title"] = "RAM text notice", ["Body"] = "Nội dung không cần tệp.", ["AllEmployees"] = "true", ["Id"] = "0", ["__RequestVerificationToken"] = WebUtility.HtmlDecode(newsToken.Groups[1].Value) })
            newsForm.Add(new StringContent(field.Value), field.Key);
        using var newsSaved = await admin.PostAsync("/News/Edit", newsForm);
        Record("News", "Multipart announcement saves without uploading a file", newsSaved.StatusCode == HttpStatusCode.Redirect);
        var notice = await db.NewsArticles.SingleAsync(n => n.Title == "RAM text notice");
        // SQL generates a nonempty rowversion. Reproduce it explicitly in the RAM fixture.
        notice.RowVersion = [1, 2, 3, 4, 5, 6, 7, 8];
        await db.SaveChangesAsync();
        var noticeVersion = Convert.ToBase64String(notice.RowVersion);
        Record("News", "Text-only draft contains no attachment", !await db.NewsAttachments.AnyAsync(a => a.ArticleId == notice.Id));
        await Expect("News", "Text-only announcement can be published", admin, "/News/Publish", [302], new() { ["id"] = notice.Id.ToString(), ["rowVersion"] = noticeVersion });
        await Expect("News", "Published text-only announcement is readable by recipients", employee, "/News/Details/" + notice.Id, [200]);
        using (var deniedDelete = await Expect("News", "Business admin cannot delete through the singleton gate", hr, "/News/Delete", [302,403], new() { ["id"] = notice.Id.ToString(), ["rowVersion"] = "" }))
            Record("News", "Business-admin denial cannot be a successful redirect", deniedDelete.StatusCode == HttpStatusCode.Forbidden || deniedDelete.Headers.Location?.OriginalString.Contains("AccessDenied") == true);
        await Expect("News", "News deletion requires antiforgery", admin, "/News/Delete", [400], new() { ["id"] = notice.Id.ToString(), ["rowVersion"] = "" }, false);
        await Expect("News", "News deletion rejects stale row versions", admin, "/News/Delete", [409], new() { ["id"] = notice.Id.ToString(), ["rowVersion"] = "stale" });
        await Expect("News", "Verified SuperAdmin deletes the announcement", admin, "/News/Delete", [302], new() { ["id"] = notice.Id.ToString(), ["rowVersion"] = noticeVersion });
        Record("News", "Deletion preserves the stored record and writes one audit", (await db.NewsArticles.AsNoTracking().SingleAsync(n => n.Id == notice.Id)).Status == NewsArticleStatus.Archived && await db.AuditLogs.CountAsync(a => a.EntityName == nameof(NewsArticle) && a.EntityID == notice.Id.ToString() && a.Action == "Delete") == 1);
        await Expect("News", "Deleted article cannot be opened by recipients", employee, "/News/Details/" + notice.Id, [404]);
        await Expect("News", "Deletion replay is idempotent", admin, "/News/Delete", [302], new() { ["id"] = notice.Id.ToString(), ["rowVersion"] = "" });
        Record("News", "Deletion replay does not duplicate audit", await db.AuditLogs.CountAsync(a => a.EntityName == nameof(NewsArticle) && a.EntityID == notice.Id.ToString() && a.Action == "Delete") == 1);
    }

    private static async Task PersonnelWrites(IServiceProvider services,HttpClient admin,HttpClient hr,HttpClient employee,HttpClient outsider)
    {
        async Task<int> Count<T>() where T:class {using var scope=services.CreateScope();return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Set<T>().IgnoreQueryFilters().CountAsync();}
        var requestsBefore=await Count<WorkRequest>();
        using(var oldBreakForm=await Expect("Overtime","Outdated break collection is rejected with form feedback",employee,"/WorkRequests/Create",[200],new(){
            ["Kind"]="1",["BranchId"]="1",["From"]="2026-12-09",["To"]="2026-12-09",["StartTime"]="18:00",["EndTime"]="20:00",["Reason"]="RAM check",["WorkContent"]="RAM overtime",["Breaks[0].Date"]="2026-12-09",["Breaks[0].StartTime"]="18:30",["Breaks[0].EndTime"]="18:45"}))
            Record("Overtime","Outdated break collection is never silently discarded",WebUtility.HtmlDecode(await oldBreakForm.Content.ReadAsStringAsync()).Contains("Biểu mẫu nghỉ giữa giờ đã thay đổi") && await Count<WorkRequest>()==requestsBefore);
        using(var preview=await Expect("Overtime","Read-only preview accepts one explicit pause",employee,"/WorkRequests/OvertimePreview?from=2026-12-09&to=2026-12-09&startTime=18:00&endTime=20:00&breakDate=2026-12-09&breakTime=18:30&breakMinutes=15",[200]))
            Record("Overtime","Preview subtracts the same pause stored by the form",(await preview.Content.ReadAsStringAsync()).Contains("\"minutes\":105"));
        var before=await Count<Department>();
        await Expect("Department","Create valid department",admin,"/Department/Create",[302],new(){["DepartmentName"]="Created department",["isActive"]="true"});
        Record("Department","Creation persists once in RAM",await Count<Department>()==before+1);
        var valid=await Count<Department>();
        await Expect("Department","Missing department name returns form",admin,"/Department/Create",[200],new(){["DepartmentName"]=""});
        Record("Department","Invalid creation does not persist",await Count<Department>()==valid);
        await Expect("Position","Create valid position",admin,"/Position/Create",[302],new(){["PositionName"]="Created position",["isActive"]="true"});
        await Expect("ContractType","Create valid contract type",admin,"/ContractType/Create",[302],new(){["ContractTypeName"]="Created contract type",["isActive"]="true"});
        var countEmployees=await Count<Employee>();
        var fields=new Dictionary<string,string>{["Employee.LastName"]="Created",["Employee.FirstName"]="Person",["Employee.BranchID"]="1",["Employee.DepartmentID"]="1",["Employee.PositionID"]="1",["Profile.Nationality"]="Việt Nam"};
        await Expect("Employee","Create employee and profile",admin,"/Employee/Create",[302],fields);
        Record("Employee","Employee creation persists once",await Count<Employee>()==countEmployees+1);
        Record("Audit","Employee creation writes business audit",await Count<AuditLog>()>0);
        fields["Employee.PhoneNumber"]="123";
        await Expect("Employee","Invalid phone returns form",admin,"/Employee/Create",[200],fields);
        Record("Employee","Invalid phone never creates employee",await Count<Employee>()==countEmployees+1);
        fields.Remove("Employee.PhoneNumber");
        foreach(var field in new[]{"Employee.BranchID","Employee.DepartmentID","Employee.PositionID"}){
            var saved=fields[field];fields[field]="999999";
            var n=await Count<Employee>();
            await Expect("Employee","Unknown organization reference rejected: "+field,admin,"/Employee/Create",[200,302,403],fields);
            Record("Employee","Unknown reference cannot persist: "+field,await Count<Employee>()==n);
            fields[field]=saved;
        }
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Branches.Add(new Branch{BranchId=90,BranchCode="RAM90",BranchName="Inactive",isActive=false});
            db.Departments.Add(new Department{DepartmentId=90,DepartmentCode="PB90",DepartmentName="Inactive",isActive=false});
            db.Positions.Add(new Position{PositionId=90,PositionCode="CV90",PositionName="Inactive",isActive=false});
            await db.SaveChangesAsync();
        }
        foreach(var field in new[]{"Employee.BranchID","Employee.DepartmentID","Employee.PositionID"}){
            var saved=fields[field];fields[field]="90";var n=await Count<Employee>();
            await Expect("Employee","Inactive organization cannot be newly selected: "+field,admin,"/Employee/Create",[200],fields);
            Record("Employee","Inactive selection not persisted: "+field,await Count<Employee>()==n);fields[field]=saved;
        }
        int createdEmployee;
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var saved=await db.Employees.SingleAsync(e=>e.FirstName=="Person");createdEmployee=saved.EmployeeID;
            saved.BranchID=90;saved.DepartmentID=90;saved.PositionID=90;await db.SaveChangesAsync();
            fields["Employee.EmployeeID"]=saved.EmployeeID.ToString();fields["Employee.EmployeeCode"]=saved.EmployeeCode;
        }
        using(var editor=await Expect("Employee","Existing inactive organization remains visible in editor",admin,"/Employee/Edit/"+createdEmployee,[200])){
            var html=await editor.Content.ReadAsStringAsync();
            Record("Employee","All three saved inactive choices remain in dropdowns",Regex.Matches(html,"value=\"90\"").Count==3);
        }
        fields["Employee.BranchID"]="90";fields["Employee.DepartmentID"]="90";fields["Employee.PositionID"]="90";
        await Expect("Employee","Existing inactive choices may be retained when editing",admin,"/Employee/Edit/"+createdEmployee,[302],fields);
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var saved=await db.Employees.FindAsync(createdEmployee);
            Record("Employee","Inactive saved references remain unchanged",saved!.BranchID==90&&saved.DepartmentID==90&&saved.PositionID==90);
            saved.BranchID=1;saved.DepartmentID=1;saved.PositionID=1;await db.SaveChangesAsync();
        }
        await Expect("Department","Delete a department in use is handled",admin,"/Department/Delete/1",[302],new(){["id"]="1"});
        using(var scope=services.CreateScope())Record("Department","Used department is preserved",await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Departments.AnyAsync(d=>d.DepartmentId==1));
        var contractCount=await Count<EmployeeContract>();
        var contract=new Dictionary<string,string>{["Contract.EmployeeID"]="3",["Contract.ContractTypeID"]="1",["Contract.StartDate"]=DateTime.Today.ToString("yyyy-MM-dd"),["Contract.BasicSalary"]="12345678.50"};
        await Expect("Contract","Create valid employment contract",admin,"/EmployeeContract/Create",[302],contract);
        Record("Contract","Contract persisted",await Count<EmployeeContract>()==contractCount+1);
        contract["Contract.BasicSalary"]="-1";
        await Expect("Contract","Negative salary returns form",admin,"/EmployeeContract/Create",[200],contract);
        Record("Contract","Negative salary does not persist",await Count<EmployeeContract>()==contractCount+1);
        var holidayCount=await Count<CompanyHoliday>();
        var holiday=new Dictionary<string,string>{["Name"]="RAM holiday",["StartsOn"]="2026-12-24",["EndsOn"]="2026-12-25",["IsActive"]="true"};
        await Expect("Holidays","Create holiday",admin,"/CompanyHolidays/Edit",[302],holiday);
        Record("Holidays","Holiday persisted",await Count<CompanyHoliday>()==holidayCount+1);
        holiday["EndsOn"]="2026-12-23";
        await Expect("Holidays","Reversed holiday dates rejected",admin,"/CompanyHolidays/Edit",[200],holiday);
        Record("Holidays","Invalid date range does not persist",await Count<CompanyHoliday>()==holidayCount+1);
        await Expect("Candidate","Invalid candidate returns complete form",admin,"/CandidateApplicants/Create",[200],new(){["FullName"]="",["AppliedPosition"]="",["BranchIds[0]"]="1"});
        var candidateCount=await Count<CandidateApplicant>();
        var candidate=new Dictionary<string,string>{["FullName"]="RAM candidate",["AppliedPosition"]="RAM role",["BranchIds[0]"]="1",["AppliedOn"]="2026-12-08",["Status"]="0"};
        await Expect("Candidate","Create candidate with selected branch",admin,"/CandidateApplicants/Create",[302],candidate);
        Record("Candidate","Candidate persisted once",await Count<CandidateApplicant>()==candidateCount+1);
        var educationCount=await Count<EmployeeEducation>();
        await Expect("Education","Create employee education",admin,"/EmployeeEducation/Create",[302],new(){["EmployeeID"]="3",["SchoolName"]="RAM school",["StartDate"]="2020-01-01",["EndDate"]="2021-01-01"});
        Record("Education","Education persisted",await Count<EmployeeEducation>()==educationCount+1);
        await Expect("Education","Invalid education chronology returns form",admin,"/EmployeeEducation/Create",[200],new(){["EmployeeID"]="3",["SchoolName"]="RAM school",["StartDate"]="2021-01-01",["EndDate"]="2020-01-01"});
        Record("Education","Invalid education not persisted",await Count<EmployeeEducation>()==educationCount+1);
        var components=await Count<PayrollComponent>();
        await Expect("Payroll","Create salary component through real MVC form",admin,"/PayrollComponents/Edit",[302],new(){["Code"]="RAM_ALLOWANCE",["Name"]="RAM allowance",["Group"]="1",["Source"]="0",["Unit"]="đồng",["DefaultValue"]="1000",["IsActive"]="true",["RowVersion"]=""});
        Record("Payroll","Salary component actually persisted",await Count<PayrollComponent>()==components+1);
        await Expect("Payroll","System salary component code is protected",admin,"/PayrollComponents/Edit",[200],new(){["Code"]="LUONG_THANG",["Name"]="forged system",["Group"]="1",["Source"]="0",["Unit"]="đồng"});
        await Expect("Profile","Other employee cannot read request ID",outsider,"/MyProfile/RequestDetails/999999",[403,404]);
        var taskCount=await Count<WorkTask>();
        var task=new Dictionary<string,string>{["Title"]="RAM task",["AssignedToEmployeeId"]="3",["RequestId"]=Guid.NewGuid().ToString(),["Space"]="personal",["QuickCreate"]="true"};
        using var createdTask=await Expect("Work","Create personal task",employee,"/MyWork/Create",[302],task);
        if(createdTask.StatusCode!=HttpStatusCode.InternalServerError){
            Record("Work","Personal task actually persisted",await Count<WorkTask>()==taskCount+1);
            await Expect("Work","Replay task creation returns existing task",employee,"/MyWork/Create",[302],task);
            Record("Work","Request replay creates no duplicate task",await Count<WorkTask>()==taskCount+1);
        }
        await AccountWrites(services,admin,hr);
        await Expect("Account","SuperAdmin cannot delete own account",admin,"/AccountManagement/Delete/super",[200,302,400,403],new(){["id"]="super"});
        using(var scope=services.CreateScope())Record("Account","Protected SuperAdmin still exists",await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.AnyAsync(u=>u.Id=="super" && u.isActive));
        await Expect("Account","Logout requires CSRF",employee,"/Account/Logout",[400],new(),false);
        await Expect("Account","Logout real Identity cookie",employee,"/Account/Logout",[302],new());
        await Expect("Account","Logged-out personal profile challenges",employee,"/MyProfile",[302,401]);
    }
    private static async Task AccountWrites(IServiceProvider services,HttpClient admin,HttpClient hr)
    {
        async Task<int> Count(){using var scope=services.CreateScope();return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.CountAsync();}
        var before=await Count();
        var fields=new Dictionary<string,string>{["UserName"]="created-account",["Password"]=Password,["ConfirmPassword"]=Password,["Role"]="Employee",["EmployeeID"]="5"};
        await Expect("Account","Create ordinary linked account",admin,"/AccountManagement/Create",[302],fields);
        Record("Account","New account persisted once",await Count()==before+1);
        using(var scope=services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user=await db.Users.SingleOrDefaultAsync(u=>u.UserName=="created-account");
            Record("Account","Created account has exactly one role and self scope",user!=null && await db.UserRoles.CountAsync(r=>r.UserId==user.Id)==1 && await db.AuthV2UserScopes.AnyAsync(s=>s.UserId==user.Id&&s.Kind==DataScopeV2.Self));
            Record("Account","Password is hashed using Identity",user?.PasswordHash!=null && user.PasswordHash!=Password);
        }
        await Expect("Account","Duplicate account returns validation form",admin,"/AccountManagement/Create",[200],fields);
        Record("Account","Duplicate account not persisted",await Count()==before+1);
        fields["UserName"]="weak-password";fields["Password"]="123";fields["ConfirmPassword"]="123";
        await Expect("Account","Weak password returns form",admin,"/AccountManagement/Create",[200],fields);
        Record("Account","Weak password not persisted",await Count()==before+1);
        fields["UserName"]="forged-super";fields["Password"]=Password;fields["ConfirmPassword"]=Password;fields["Role"]="SuperAdmin";
        await Expect("Account","Cannot create an extra SuperAdmin",admin,"/AccountManagement/Create",[200,403],fields);
        Record("Account","Extra SuperAdmin not persisted",await Count()==before+1);
        await Expect("Account","Admin cannot edit protected SuperAdmin",hr,"/AccountManagement/Edit/super",[302,403]);
        await Expect("Account","Admin cannot delete protected SuperAdmin",hr,"/AccountManagement/Delete/super",[302,403],new(){["id"]="super"});
    }
    private sealed class NoMail:IPasswordRecoveryEmailSender {
        public bool IsConfigured=>false;
        public Task SendOtpAsync(string recipient,string otp,CancellationToken ct)=>throw new InvalidOperationException("External mail is disabled in RAM HTTP tests.");
    }
    private sealed class NoDevice:IBiometricWorkerClient {
        public Task<bool> Notify(Guid operationId,string actor,CancellationToken ct)=>throw new InvalidOperationException("Real device IPC is disabled in RAM HTTP tests.");
    }
}
