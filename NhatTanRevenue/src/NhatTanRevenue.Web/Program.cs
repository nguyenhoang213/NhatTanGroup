using NhatTanRevenue.Web.Services;
using Microsoft.AspNetCore.DataProtection;
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
// This standalone mock app has no authentication or persisted protected payloads.
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddControllersWithViews().AddJsonOptions(o => o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);
// Avoid loading another application's user-profile key ring in this ephemeral mock app.
foreach(var registration in builder.Services.Where(s=>s.ServiceType==typeof(IHostedService)&&s.ImplementationType?.Name=="DataProtectionHostedService").ToArray())
    builder.Services.Remove(registration);
builder.Services.AddSingleton<IRevenueDataSource, MockRevenueDataSource>();
builder.Services.AddSingleton<RevenueService>();
var app = builder.Build();
app.UseExceptionHandler("/error");
app.UseStaticFiles();
app.MapControllers();
app.Run();
public partial class Program;
