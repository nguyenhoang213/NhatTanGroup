using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;

var builder = WebApplication.CreateBuilder(args);
var memory = builder.Environment.IsEnvironment("Testing");
var websiteDataRoot=Path.GetFullPath(builder.Configuration["Website:DataRoot"]??"App_Data",builder.Environment.ContentRootPath);
var websiteWebRoot=Path.GetFullPath(builder.Environment.WebRootPath??Path.Combine(builder.Environment.ContentRootPath,"wwwroot"));
if(websiteDataRoot.Equals(websiteWebRoot,StringComparison.OrdinalIgnoreCase)||websiteDataRoot.StartsWith(websiteWebRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("DataRoot phải nằm ngoài wwwroot.");
Directory.CreateDirectory(Path.Combine(websiteDataRoot,"keys"));
builder.Services.AddDataProtection().SetApplicationName("NhatTanWebsite").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(websiteDataRoot,"keys")));
builder.Services.AddDbContext<WebsiteDbContext>(options =>
{
    if (memory) options.UseInMemoryDatabase("Website-Isolated-Tests");
    else options.UseSqlServer(WebsiteConnection.Validate(builder.Configuration.GetConnectionString("Website")));
});
builder.Services.AddIdentity<WebsiteUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.User.RequireUniqueEmail = true;
}).AddEntityFrameworkStores<WebsiteDbContext>().AddDefaultTokenProviders().AddErrorDescriber<VietnameseIdentityErrors>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "NhatTanWebsite.Identity";
    options.LoginPath = "/admin/account/login"; options.AccessDeniedPath = "/admin/account/denied";
    options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = memory ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(2);
});
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.ModelMetadataDetailsProviders.Add(new KeepEmptyStrings());
}).AddMvcOptions(options=>options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes=true);
builder.Services.AddScoped<ContentService>();
builder.Services.AddScoped<PageModelService>();
builder.Services.AddScoped<RazorViewRenderer>();
builder.Services.AddScoped<VisualPageRenderer>();
builder.Services.AddHttpClient("WebsiteMapLinks",client=>client.Timeout=TimeSpan.FromSeconds(8)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
builder.Services.AddScoped<MediaService>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddAuthorization(options =>
{
    foreach (var module in Catalog.Modules.Keys.Concat(Catalog.ExtraModules))
        foreach (var op in Catalog.Operations)
            options.AddPolicy($"{module}.{op}", policy => policy.RequireAuthenticatedUser().AddRequirements(new OperationAuthorizationRequirement { Name = $"{module}.{op}" }));
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    foreach (var name in new[] { "login", "forms" })
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = name == "login" ? 10 : 5, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
});
builder.Services.AddMemoryCache();
builder.Services.Configure<ForwardedHeadersOptions>(options=>options.ForwardedHeaders=ForwardedHeaders.XForwardedFor|ForwardedHeaders.XForwardedProto);
builder.Services.AddSingleton<PublicContentCache>();
var app = builder.Build();
if(args.Contains("--publish-hospitality-introduction"))
{
    if(!app.Environment.IsDevelopment())throw new InvalidOperationException("Introduction publication is restricted to Development and local WEBSITE_DB.");
    using var scope=app.Services.CreateScope();
    await HospitalityIntroductionPublisher.Run(scope.ServiceProvider,builder.Configuration);
    return;
}
if(args.Contains("--database-status"))
{
    using var scope=app.Services.CreateScope();
    var db=scope.ServiceProvider.GetRequiredService<WebsiteDbContext>();
    Environment.ExitCode = await DatabaseDiagnostics.WriteStatus(db, Console.Out) ? 0 : 1;
    return;
}
if (args.Contains("--create-admin"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Admin provisioning is restricted to Development and local WEBSITE_DB.");
    using var scope = app.Services.CreateScope();
    await AdminAccountProvisioner.Run(scope.ServiceProvider, builder.Configuration);
    return;
}
if (args.Contains("--initialize"))
{
    using var scope = app.Services.CreateScope();
    await Initializer.Run(scope.ServiceProvider, builder.Configuration, memory);
    return;
}
if (memory && builder.Configuration.GetValue<bool>("Testing:Initialize"))
{
    using var scope = app.Services.CreateScope();
    await Initializer.Run(scope.ServiceProvider, builder.Configuration, true);
}
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment() && !memory) { app.UseExceptionHandler("/error"); app.UseHsts(); app.UseHttpsRedirection(); }
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self' https://www.googletagmanager.com; connect-src 'self' https://*.google-analytics.com https://www.googletagmanager.com; style-src 'self' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; img-src 'self' data: https://*.google-analytics.com; media-src 'self' https:; frame-src 'self' https://www.google.com; frame-ancestors 'self'; base-uri 'self'; form-action 'self'";
    if(context.Request.Path.StartsWithSegments("/admin/designer"))
    {
        context.Response.Headers.CacheControl="no-store";
        context.Response.Headers["X-Robots-Tag"]="noindex, nofollow";
        // GrapesJS UI and its same-origin canvas need inline styles; public pages do not.
        context.Response.Headers.ContentSecurityPolicy=context.Response.Headers.ContentSecurityPolicy.ToString().Replace("style-src 'self'", "style-src 'self' 'unsafe-inline'");
    }
    if(context.Request.Path.StartsWithSegments("/admin/designer/render")||context.Request.Path.StartsWithSegments("/admin/preview"))
        context.Response.Headers.ContentSecurityPolicy=context.Response.Headers.ContentSecurityPolicy.ToString().Replace("form-action 'self'", "form-action 'none'");
    await next();
});
app.UseStaticFiles(); app.UseRouting(); app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllers();
app.Run();
public partial class Program;
