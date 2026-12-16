using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NhatTanMail.Data;
using NhatTanMail.Services;

var builder = WebApplication.CreateBuilder(args);
var mail = builder.Configuration.GetSection("Mail").Get<MailOptions>() ?? new MailOptions();
if (!mail.Demo && !mail.Mode.Equals("Production", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Mail:Mode phải là Demo hoặc Production.");
builder.Services.AddSingleton(mail);
builder.Services.AddDbContext<MailDb>(options =>
{
    if (mail.Demo)
        options.UseInMemoryDatabase("NhatTanMail_Demo");
    else
        options.UseSqlServer(builder.Configuration.GetConnectionString("NhatTanMail") ??
            throw new InvalidOperationException("Thiếu ConnectionStrings:NhatTanMail."));
});
var keys = builder.Services.AddDataProtection().SetApplicationName(mail.Demo ? "NhatTanMail.Demo" : "NhatTanMail");
if (mail.Demo)
    keys.UseEphemeralDataProtectionProvider();
else
{
    keys.PersistKeysToFileSystem(new DirectoryInfo(builder.Configuration["Security:KeyDirectory"]
        ?? throw new InvalidOperationException("Thiếu Security:KeyDirectory.")));
    if (builder.Configuration.GetValue<bool>("Security:ProtectKeysForWindowsUser"))
    {
        if (!OperatingSystem.IsWindows())
            throw new InvalidOperationException("Security:ProtectKeysForWindowsUser chỉ hỗ trợ Windows.");
        keys.ProtectKeysWithDpapi();
    }
}
builder.Services.AddIdentity<MailUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = mail.Demo ? 8 : 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<MailDb>().AddDefaultTokenProviders();
builder.Services.AddScoped<IUserStore<MailUser>, ProtectedUserStore>();
builder.Services.AddScoped<LoginSessions>();
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
    options.OnRefreshingPrincipal = context =>
    {
        if (context.NewPrincipal?.Identity is System.Security.Claims.ClaimsIdentity identity &&
            context.CurrentPrincipal?.FindFirst(LoginSessions.ClaimType) is { } session)
            identity.AddClaim(session);
        return Task.CompletedTask;
    };
});
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.Cookie.SecurePolicy = mail.Demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Events.OnSigningIn = context => context.HttpContext.RequestServices.GetRequiredService<LoginSessions>().RegisterAsync(context);
    options.Events.OnValidatePrincipal = async context =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);
        if (context.Principal is not null && !await context.HttpContext.RequestServices.GetRequiredService<LoginSessions>()
            .IsActiveAsync(context.Principal, context.HttpContext.RequestAborted))
        {
            context.RejectPrincipal();
            context.ShouldRenew = false;
            await Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions.SignOutAsync(
                context.HttpContext, IdentityConstants.ApplicationScheme);
        }
    };
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/Admin/api"))
            context.Response.StatusCode = 401;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = 403;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Permissions.All)
        options.AddPolicy(permission, policy => policy.RequireAssertion(context =>
            context.User.IsInRole("SuperAdmin") || context.User.HasClaim("permission", permission)));
});
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = 240 }));
    options.AddPolicy("inbox-watch", context => RateLimitPartition.GetConcurrencyLimiter(
        context.User.Identity?.Name ?? "anonymous",
        _ => new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 }));
    options.AddFixedWindowLimiter("login", limiter => { limiter.PermitLimit = 15; limiter.Window = TimeSpan.FromMinutes(1); });
    options.AddFixedWindowLimiter("send", limiter => { limiter.PermitLimit = 40; limiter.Window = TimeSpan.FromMinutes(1); });
});
builder.Services.AddScoped<MailPreferencesProvisioner>();
builder.Services.AddScoped<SharedMailboxProvisioner>();
builder.Services.AddSingleton<MailContent>();
builder.Services.AddSingleton<AttachmentService>();
builder.Services.AddSingleton<MailServerHealth>();
builder.Services.AddScoped<DemoMailbox>();
builder.Services.AddScoped<ImapMailbox>();
builder.Services.AddScoped<MailSynchronization>();
builder.Services.AddScoped<IMailbox>(services => mail.Demo ? services.GetRequiredService<DemoMailbox>() : services.GetRequiredService<ImapMailbox>());
builder.Services.AddScoped<IMailDelivery>(services => mail.Demo ? services.GetRequiredService<DemoMailbox>() : services.GetRequiredService<SmtpDelivery>());
builder.Services.AddScoped<SmtpDelivery>();
builder.Services.AddHttpClient<MailcowApi>(client => client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<DomainDiagnostics>(client => client.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddHostedService<DeliveryWorker>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Account/Error");
if (!mail.Demo)
{
    app.UseForwardedHeaders();
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.CacheControl = "no-store";
        return Task.CompletedTask;
    });
    await next();
});
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    try { await next(); }
    catch (MailboxNotConnectedException ex) when (!context.Response.HasStarted && context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (Exception ex) when (!mail.Demo && !context.RequestAborted.IsCancellationRequested &&
        !context.Response.HasStarted && context.Request.Path.StartsWithSegments("/api") &&
        ex is (MailKit.ProtocolException or MailKit.CommandException or MailKit.Security.AuthenticationException or
            MailKit.Security.SslHandshakeException or IOException or System.Net.Sockets.SocketException))
    {
        app.Logger.LogWarning(ex, "Kết nối máy chủ thư gián đoạn.");
        context.Response.StatusCode = StatusCodes.Status502BadGateway;
        await context.Response.WriteAsJsonAsync(new { error = "Không kết nối được hộp thư. Kiểm tra trạng thái Mailcow." });
    }
});
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
await Seed.InitializeAsync(app.Services, mail, app.Configuration);
await app.RunAsync();
