using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Shared;

internal sealed class BusinessHost : IAsyncDisposable
{
    public WebApplication App { get; }
    public HttpClient Client { get; }
    public ConcurrentQueue<string> Logs { get; } = new();
    private BusinessHost(WebApplication app, HttpClient client, ConcurrentQueue<string> logs) { App = app; Client = client; Logs = logs; }
    public static async Task<BusinessHost> StartAsync(BusinessFixture fixture, bool realIdentity = false, Action<IServiceCollection>? configure = null)
    {
        Directory.CreateDirectory(fixture.Root);
        Directory.CreateDirectory(Path.Combine(fixture.Root, "wwwroot"));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing", Args = [],
            ContentRootPath = fixture.Root, WebRootPath = Path.Combine(fixture.Root, "wwwroot"),
            ApplicationName = typeof(NhatTanHRM.Controllers.WorkRequestsController).Assembly.GetName().Name });
        Directory.CreateDirectory(Path.Combine(fixture.Root, "wwwroot"));
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Environment.WebRootFileProvider = new Microsoft.Extensions.FileProviders.CompositeFileProvider(
            new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.Combine(fixture.Root, "wwwroot")),
            new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath("src/NhatTanHRM.Web/wwwroot")));
        builder.Configuration["ConnectionStrings:DefaultConnection"] = fixture.Connection;
        foreach (var type in ApprovalRequestTypes.All) builder.Configuration["ApprovalWorkflow:Enabled:" + type.Code] = "true";
        var logs = new ConcurrentQueue<string>();
        builder.Logging.ClearProviders(); builder.Logging.AddProvider(new CaptureLogs(logs));
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(fixture.Connection).AddInterceptors(new RetiredAuthorizationSqlGuard()));
        if (realIdentity)
        {
            builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
            builder.Services.ConfigureApplicationCookie(o => { o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/AccessDenied"; });
            builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        }
        else
        {
            builder.Services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
            builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions, DatabaseAuthentication>("Fixture", _ => { });
        }
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");
        builder.Services.AddScoped<PermissionService>();
        builder.Services.AddSingleton(new AdministrativeAddressService(Path.GetFullPath("src/NhatTanHRM.Web/Data/AdministrativeAddress"), Microsoft.Extensions.Logging.Abstractions.NullLogger<AdministrativeAddressService>.Instance));
        builder.Services.AddScoped<AdministrativeAddressPersistence>();
        NhatTanHRM.Services.AuthorizationV2.AuthorizationV2ServiceCollectionExtensions.AddAuthorizationV2(builder.Services);

        builder.Services.AddScoped<NhatTanHRM.Services.AuthorizationV2.AuthorizationEnforcementFilterV2>();
        builder.Services.AddScoped<ApprovalWorkflowService>();
        builder.Services.AddScoped<WorkRequestFinalApprovalService>();
        builder.Services.AddScoped<AttendanceExplanationFinalApprovalService>();
        builder.Services.AddScoped<EmployeeChangeRequestFinalApprovalService>();
        builder.Services.AddScoped<WorkRequestAttachmentService>();
        builder.Services.AddScoped<WorkRequestNotificationAccess>();
        builder.Services.AddScoped<PersonalAttendanceReport>();
        builder.Services.AddScoped<AttendanceClosingService>();
        builder.Services.AddScoped<NotificationInbox>();
        builder.Services.AddSingleton<BrowserPushStore>();
        builder.Services.AddSingleton<BrowserPushSender>();
        builder.Services.AddHttpClient(); // No worker or external delivery is started by the fixture.

        builder.Services.AddScoped<DashboardService>();
        builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        builder.Services.AddControllersWithViews(options =>
        {

            options.Filters.AddService<NhatTanHRM.Services.AuthorizationV2.AuthorizationEnforcementFilterV2>();
            options.Filters.AddService<NhatTanHRM.Services.AuthorizationV2.AuthorizationIdentityFilterV2>();

        }).AddApplicationPart(typeof(NhatTanHRM.Controllers.WorkRequestsController).Assembly);
        configure?.Invoke(builder.Services);
        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            try { await next(context); }
            catch (Exception error) { Console.WriteLine("HTTP_ERROR " + error.GetType().Name); await File.WriteAllTextAsync(Path.Combine(fixture.Root, "http-exception.txt"), error.ToString()); throw; }
        });
        app.UseRouting();

        app.UseAuthentication(); app.UseAuthorization();
        app.UseMiddleware<NhatTanHRM.Services.AuthorizationV2.AuthorizationUploadBoundaryV2>();
        app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.CompositeFileProvider(
            new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.Combine(fixture.Root, "wwwroot")),
            new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath("src/NhatTanHRM.Web/wwwroot"))) });
        app.MapGet("/__fixture/token", (HttpContext context, IAntiforgery antiforgery) => Results.Json(antiforgery.GetAndStoreTokens(context).RequestToken));
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync();
        var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new(app, new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true }) { BaseAddress = new Uri(url) }, logs);
    }
    public async Task<HttpResponseMessage> Send(string user, string path, HttpContent? body = null, bool csrf = true)
    {
        var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path) { Content = body };
        if (user.Length > 0) request.Headers.Add("X-Fixture-User", user);
        if (body is not null && csrf)
        {
            using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, "/__fixture/token");
            tokenRequest.Headers.Add("X-Fixture-User", user);
            using var tokenResponse = await Client.SendAsync(tokenRequest);
            request.Headers.Add("RequestVerificationToken", JsonSerializer.Deserialize<string>(await tokenResponse.Content.ReadAsStringAsync()));
        }
        return await Client.SendAsync(request);
    }
    public static FormUrlEncodedContent Form(params (string Name, object? Value)[] values) => new(values.Select(v =>
        new KeyValuePair<string, string>(v.Name, Convert.ToString(v.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "")));
    public async ValueTask DisposeAsync() { Client.Dispose(); await App.StopAsync(); await App.DisposeAsync(); }
    private sealed class CaptureLogs(ConcurrentQueue<string> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Capture(logs, categoryName);
        public void Dispose() { }
        private sealed class Capture(ConcurrentQueue<string> logs, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => category.StartsWith("NhatTanHRM.Services.AuthorizationV2.Endpoints.", StringComparison.Ordinal);
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format)
            { if (IsEnabled(level)) logs.Enqueue(format(state, error)); }
        }
    }
    private sealed class DatabaseAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, ApplicationDbContext db)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var id = Request.Headers["X-Fixture-User"].ToString();
            if (id.Length == 0 || !await db.Users.AsNoTracking().AnyAsync(u => u.Id == id)) return AuthenticateResult.NoResult();
            var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == id select r.Name).ToArrayAsync();
            var claims = new[] { new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Name, id) }
                .Concat(roles.Select(r => new Claim(ClaimTypes.Role, r!)));
            return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
        }
    }
}

