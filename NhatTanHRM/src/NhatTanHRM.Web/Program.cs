
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<PasswordRecoveryMailOptions>(builder.Configuration.GetSection("Email:Smtp"));
builder.Services.AddScoped<IPasswordRecoveryEmailSender, PasswordRecoveryEmailSender>();
builder.Services.AddScoped<PasswordRecoveryService>();
builder.Services.AddScoped<EmployeeSeparationService>();
builder.Services.AddScoped<CompanyDocumentStorage>();
builder.Services.AddScoped<CompanyDocumentService>();
builder.Services.AddSingleton<NhatTanHRM.Services.AdministrativeAddressService>();
builder.Services.AddScoped<NhatTanHRM.Services.AdministrativeAddressPersistence>();
var development = builder.Environment.IsDevelopment();
// Operator can start the Production website for inspection without background writers.
var backgroundJobsEnabled = builder.Configuration.GetValue("BackgroundJobs:Enabled", true);
if (development)
{
    var urls=builder.Configuration["urls"]??"http://localhost:5058";
    if(builder.Configuration.GetSection("Kestrel:Endpoints").Exists() || urls.Split(';').Any(url=>!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || !uri.IsLoopback))
        throw new InvalidOperationException("Development chỉ lắng nghe localhost.");
    builder.WebHost.UseUrls(urls);
}
IsupSecretProtection.AddSharedKeyRing(builder.Services, builder.Configuration);

// Kết nối SQL Server
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");
var databaseStatus=await DatabaseStartupStatus.CheckAsync(connectionString!);
builder.Services.AddSingleton(databaseStatus);
var measureRequests = builder.Configuration.GetValue<bool>("PerformanceDiagnostics:Enabled");

builder.Services.AddScoped<RequestPerformanceMetrics>();
builder.Services.AddScoped<RequestSqlInterceptor>();
builder.Services.AddScoped<RequestTimingFilter>();
builder.Services.AddDbContext<ApplicationDbContext>((provider, options) =>
{
    options.UseSqlServer(connectionString);
    if (measureRequests) options.AddInterceptors(provider.GetRequiredService<RequestSqlInterceptor>());
});

// Only public module assets are compressed; private HTML/JSON/uploads keep their existing policy.
builder.Services.AddResponseCompression(options => {
    options.EnableForHttps = true;
    options.MimeTypes = ["text/css", "application/javascript", "text/javascript", "image/svg+xml"];
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricAccess>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricAutoSync>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.EmployeeBiometricService>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricBulkCoordinator>();
var linuxBiometricTrial=OperatingSystem.IsLinux()&&builder.Environment.IsDevelopment()&&
    builder.Configuration.GetValue<bool>("Isup:LinuxDeviceTrial")&&builder.Configuration.GetValue<bool>("Isup:LinuxBiometricTrial")&&
    builder.Configuration.GetValue<bool>("Isup:BiometricsEnabled");
if (backgroundJobsEnabled && databaseStatus.Updated && (builder.Environment.IsProduction()||linuxBiometricTrial))
    builder.Services.AddHostedService(sp=>new NhatTanHRM.Services.Biometrics.BiometricBulkDispatcher(
        sp.GetRequiredService<IServiceScopeFactory>(),sp.GetRequiredService<ILogger<NhatTanHRM.Services.Biometrics.BiometricBulkDispatcher>>(),
        linuxBiometricTrial?builder.Configuration.GetSection("Isup:LinuxDeviceAllowedDevices").Get<string[]>()??[]:null));
builder.Services.AddSingleton<NhatTanHRM.Services.Biometrics.BiometricTemplateProtector>();
builder.Services.AddSingleton<NhatTanHRM.Services.Biometrics.IBiometricWorkerClient, NhatTanHRM.Services.Biometrics.BiometricPipeClient>();
builder.Services.AddScoped<WorkTaskAutoStartService>();
if (backgroundJobsEnabled && databaseStatus.Updated && builder.Environment.IsProduction()) builder.Services.AddHostedService<WorkTaskAutoStartWorker>();
// Existing Authorization V2 engine and MVC endpoint checks.
NhatTanHRM.Services.AuthorizationV2.AuthorizationV2ServiceCollectionExtensions.AddAuthorizationV2(builder.Services);
builder.Services.AddScoped<WorkRequestFinalApprovalService>();
builder.Services.AddScoped<AttendanceExplanationFinalApprovalService>();
builder.Services.AddScoped<EmployeeChangeRequestFinalApprovalService>();
builder.Services.AddScoped<EmployeeAccountEmailService>();
builder.Services.AddScoped<CandidateProbationService>();
builder.Services.AddScoped<ApprovalWorkflowService>();
builder.Services.AddScoped<PersonalAttendanceReport>();
builder.Services.AddScoped<AttendancePunchEditor>();
builder.Services.AddScoped<AttendanceClosingService>();
builder.Services.AddSingleton<NhatTanHRM.Services.Payroll.PayrollFormulaEngine>();
builder.Services.AddScoped<NhatTanHRM.Services.Payroll.PayrollCalculationService>();
builder.Services.AddScoped<NhatTanHRM.Services.Payroll.PayrollSetupService>();
builder.Services.AddScoped<NhatTanHRM.Services.Payroll.PayrollBatchService>();
builder.Services.AddSingleton<NhatTanHRM.Services.Payroll.PayrollPayslipPdf>();
builder.Services.AddScoped<NhatTanHRM.Services.Payroll.PayrollReportingService>();
if (backgroundJobsEnabled && databaseStatus.Updated && builder.Environment.IsProduction()) builder.Services.AddHostedService<AttendanceClosingWorker>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.HttpContext.Request.Path == "/tuyen-dung" || context.HttpContext.Request.Path.StartsWithSegments("/Account"))
        {
            context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("Bạn đã gửi quá nhiều lần. Vui lòng đợi ít phút rồi thử lại.", ct);
        }
    };
    options.AddPolicy("recruitment-submit", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.AddPolicy("password-recovery-send", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.AddPolicy("password-recovery-check", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.AddPolicy("attendance-intake", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Request.RouteValues["deviceCode"]?.ToString() ??
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));
});
if (backgroundJobsEnabled && databaseStatus.Updated && !development) builder.Services.AddHostedService<ContractStatusWorker>();
builder.Services.AddScoped<NotificationInbox>();
builder.Services.AddScoped<WorkRequestNotificationAccess>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ExecutiveDashboardService>();
if (backgroundJobsEnabled && databaseStatus.Updated && !development) builder.Services.AddHostedService<NotificationPublisher>();
builder.Services.AddSingleton<BrowserPushStore>();
builder.Services.AddSingleton<BrowserPushSender>();
builder.Services.AddHttpClient(BrowserPushSender.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
if (backgroundJobsEnabled && databaseStatus.Updated && !development) builder.Services.AddHostedService<BrowserPushWorker>();
// Explicitly enabled Production only. Development/F5 and release rehearsal never register this writer.
if (backgroundJobsEnabled && databaseStatus.Updated && builder.Environment.IsProduction() && builder.Configuration.GetValue<bool>("WorkRecurring:Enabled"))
{
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<WorkRecurringRunner>();
    builder.Services.AddHostedService<WorkRecurringWorker>();
}

// The reminder writer is independently opt-in and never registered for Development or rehearsal.
if (backgroundJobsEnabled && databaseStatus.Updated && builder.Environment.IsProduction() && builder.Configuration.GetValue<bool>("WorkReminders:Enabled"))
{
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<WorkReminderRunner>();
    builder.Services.AddHostedService<WorkReminderWorker>();
}
// Cấu hình ASP.NET Core Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 8;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    if (!development) options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    if (development) options.Cookie.Name = OperatingSystem.IsLinux()
        ? ".QuanLyNhanSu.LinuxDevelopment.Identity" : ".QuanLyNhanSu.Development.Identity";
});
if (development) builder.Services.AddAntiforgery(options => options.Cookie.Name = OperatingSystem.IsLinux()
    ? ".QuanLyNhanSu.LinuxDevelopment.Antiforgery" : ".QuanLyNhanSu.Development.Antiforgery");

builder.Services.Configure<Microsoft.AspNetCore.Mvc.Razor.RazorViewEngineOptions>(options => options.ViewLocationExpanders.Add(new SystemWorkViewLocations()));

// MVC
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<NhatTanHRM.Services.AuthorizationV2.AuthorizationEnforcementFilterV2>();
    options.Filters.AddService<NhatTanHRM.Services.AuthorizationV2.AuthorizationIdentityFilterV2>();
    if (measureRequests) options.Filters.AddService<RequestTimingFilter>();
});

builder.Services.AddScoped<WorkRequestAttachmentService>();

var app = builder.Build();
// Load immutable catalogs once at startup, keeping this cost out of the first employee page request.
_ = app.Services.GetRequiredService<NhatTanHRM.Services.AdministrativeAddressService>();
if (development)
{
    app.Logger.LogInformation("Development dùng DefaultConnection/{Database}; không chạy Worker, seeder hoặc migration tự động.", "HRM_DB");
    app.Use(async (context, next) =>
    {
        var remote = context.Connection.RemoteIpAddress;
        var host = context.Request.Host.Host;
        if (remote is null || !System.Net.IPAddress.IsLoopback(remote) ||
            !(host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                System.Net.IPAddress.TryParse(host, out var address) && System.Net.IPAddress.IsLoopback(address)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next(context);
    });
}
else app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
app.UseWhen(context => context.Request.Path.StartsWithSegments("/css") || context.Request.Path.StartsWithSegments("/js") || context.Request.Path.StartsWithSegments("/lib"), assets => {
    assets.UseResponseCompression();
    assets.Use(async (context, next) => {
        context.Response.OnStarting(() => {
            if (context.Response.StatusCode == 200)
                context.Response.Headers.CacheControl = context.Request.Query.ContainsKey("v")
                    ? "public,max-age=31536000,immutable" : "public,max-age=3600";
            return Task.CompletedTask;
        });
        await next(context);
    });
});
app.UseRouting();
app.UseMiddleware<DatabaseStartupMiddleware>();
if (measureRequests) app.Use((context, next) => RequestPerformanceDiagnostics.Measure(context, next,
    context.RequestServices.GetRequiredService<RequestPerformanceMetrics>(),
    context.RequestServices.GetRequiredService<ILogger<RequestPerformanceMetrics>>()));
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<NhatTanHRM.Services.AuthorizationV2.AuthorizationUploadBoundaryV2>();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Startup checks connection and EF migration history only. No seed, migration, grants or release validation.
if(!databaseStatus.Updated)app.Logger.LogWarning("{DatabaseStatus}",databaseStatus.Message);
app.Run();
