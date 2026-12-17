using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;

var app = CardApplication.Build(new WebApplicationOptions { Args = args });
if (args.Contains("--initialize"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await Bootstrap.Initialize(scope.ServiceProvider, app.Configuration);
    return;
}
await app.RunAsync();
public static class CardApplication
{
    public static WebApplication Build(WebApplicationOptions options, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(options);
        builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
        var connection = builder.Configuration.GetConnectionString("NhatTanCard");
        builder.Services.AddDbContext<CardDb>(options => options.UseSqlServer(string.IsNullOrWhiteSpace(connection)
            ? "Server=localhost;Database=NhatTanCard_DB;Integrated Security=true;TrustServerCertificate=true"
            : connection));
        builder.Services.AddIdentity<CardUser, IdentityRole>(o =>
        {
            o.Password.RequiredLength = 12;
            o.Lockout.MaxFailedAccessAttempts = 5;
        }).AddEntityFrameworkStores<CardDb>().AddDefaultTokenProviders();
        builder.Services.ConfigureApplicationCookie(o =>
        {
            o.LoginPath = "/Account/Login";
            o.AccessDeniedPath = "/Account/Denied";
        });
        builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        var protection = builder.Services.AddDataProtection().SetApplicationName("NhatTanCard");
        var keys = builder.Configuration["Security:KeyDirectory"];
        if (!string.IsNullOrWhiteSpace(keys)) protection.PersistKeysToFileSystem(new DirectoryInfo(keys));
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<Access>();
        builder.Services.AddScoped<Ledger>();
        builder.Services.AddScoped<SaleStock>();
        builder.Services.AddScoped<ILedgerLock, SqlLedgerLock>();
        builder.Services.AddScoped<Analytics>();
        builder.Services.AddScoped<ElectronicCards>();
        builder.Services.AddScoped<ElectronicCommissions>();
        builder.Services.AddScoped<BusinessReports>();
        builder.Services.AddScoped<ProductCatalog>();
        builder.Services.AddSingleton<Exports>();
        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownProxies.Add(IPAddress.Loopback);
            o.KnownProxies.Add(IPAddress.IPv6Loopback);
        });
        configure?.Invoke(builder);
        var app = builder.Build();

        app.UseForwardedHeaders();
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Account/Error");
            app.UseHsts();
        }
        app.UseStatusCodePagesWithReExecute("/Account/Status/{0}");
        app.Use(async (context, next) =>
        {
            try { await next(); }
            catch (UnauthorizedAccessException) { context.Response.StatusCode = StatusCodes.Status403Forbidden; }
        });
        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllerRoute("default", "{controller=Reports}/{action=Index}/{id?}");
        return app;
    }
}


