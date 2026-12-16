using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.Services;
using NhatTanAccounting.Integrations;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;

var hostArgs=args.Where(x=>!new[]{"--demo","--initialize","--seed","--self-test","--self-test-memory"}.Contains(x)).ToArray();
var builder=WebApplication.CreateBuilder(hostArgs);
builder.Logging.ClearProviders();builder.Logging.AddConsole();
var keys=builder.Configuration["DataProtection:Path"]??Path.Combine(builder.Environment.ContentRootPath,"App_Data","keys");
builder.Services.AddDataProtection().SetApplicationName("NhatTanAccounting").PersistKeysToFileSystem(new DirectoryInfo(keys))
    .UseCustomCryptographicAlgorithms(new ManagedAuthenticatedEncryptorConfiguration{EncryptionAlgorithmType=typeof(System.Security.Cryptography.Aes),EncryptionAlgorithmKeySize=256,ValidationAlgorithmType=typeof(System.Security.Cryptography.HMACSHA256)});
var connection=builder.Configuration.GetConnectionString("Accounting")??throw new InvalidOperationException("Thiếu ConnectionStrings:Accounting");
var cs=new SqlConnectionStringBuilder(connection);
if(!string.Equals(cs.InitialCatalog,"Accounting_DB",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Ứng dụng chỉ được dùng Accounting_DB.");
var memoryTest=args.Contains("--self-test-memory");
var demo=args.Contains("--demo");
if(demo&&!builder.Environment.IsDevelopment())throw new InvalidOperationException("--demo chỉ được dùng trong Development.");
builder.Configuration["DemoMode"]=demo.ToString();
var offlineDatabase="Accounting-"+Guid.NewGuid().ToString("N");
builder.Services.AddDbContext<AccountingDbContext>(o=>{if(memoryTest||demo)o.UseInMemoryDatabase(offlineDatabase);else o.UseSqlServer(connection);});
builder.Services.AddIdentity<AppUser,IdentityRole>(o=>{
    o.Password.RequiredLength=12;o.Password.RequireDigit=true;o.Password.RequireUppercase=true;o.Password.RequireNonAlphanumeric=true;
    o.Lockout.MaxFailedAccessAttempts=5;o.Lockout.DefaultLockoutTimeSpan=TimeSpan.FromMinutes(15);
    o.User.RequireUniqueEmail=true;
}).AddEntityFrameworkStores<AccountingDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o=>{o.LoginPath="/Account/Login";o.AccessDeniedPath="/Account/Denied";o.Cookie.Name="NhatTanAccounting.Auth";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Lax;o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest;o.ExpireTimeSpan=TimeSpan.FromHours(8);});
builder.Services.Configure<SecurityStampValidatorOptions>(o=>o.ValidationInterval=TimeSpan.Zero);
builder.Services.AddScoped<IUserClaimsPrincipalFactory<AppUser>,UserPrincipalFactory>();
builder.Services.AddHttpContextAccessor();builder.Services.AddScoped<AccessService>();builder.Services.AddScoped<DocumentService>();builder.Services.AddScoped<ReportService>();builder.Services.AddScoped<IntegrationService>();builder.Services.AddScoped<AssetService>();
builder.Services.AddControllersWithViews(o=>{
    o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes=true;
    o.ModelBinderProviders.Insert(0,new DecimalBinderProvider());
    o.ModelBindingMessageProvider.SetValueMustBeANumberAccessor(name=>$"{name} phải là số.");
});
builder.Services.AddAntiforgery(o=>o.HeaderName="X-CSRF-TOKEN");
builder.Services.Configure<ForwardedHeadersOptions>(o=>o.ForwardedHeaders=Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor|Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o=>{o.MultipartBodyLengthLimit=11*1024*1024;o.ValueCountLimit=15000;});
var app=builder.Build();
if(demo){using var scope=app.Services.CreateScope();await scope.ServiceProvider.GetRequiredService<AccountingDbContext>().Database.EnsureCreatedAsync();await Bootstrap.Seed(scope.ServiceProvider);await DemoData.Create(scope.ServiceProvider);}
if(args.Contains("--initialize")||args.Contains("--seed")||args.Contains("--self-test")||memoryTest)
{
    using var scope=app.Services.CreateScope();
    if(memoryTest){var db=scope.ServiceProvider.GetRequiredService<AccountingDbContext>();await db.Database.EnsureCreatedAsync();Console.WriteLine("In-memory logic acceptance only — SQL Server transactions, constraints and concurrency need SQL Server verification.");await Acceptance.Run(scope.ServiceProvider);return;}
    if(args.Contains("--initialize")) {await scope.ServiceProvider.GetRequiredService<AccountingDbContext>().Database.MigrateAsync();Console.WriteLine("Accounting_DB: migration đã áp dụng.");}
    if(args.Contains("--seed")) await Bootstrap.Seed(scope.ServiceProvider);
    if(args.Contains("--self-test")) await Acceptance.Run(scope.ServiceProvider);
    return;
}
app.UseForwardedHeaders();
if(!app.Environment.IsDevelopment()){app.UseHsts();app.UseHttpsRedirection();}
app.Use(async(context,next)=>{
    context.Response.Headers.XContentTypeOptions="nosniff";
    context.Response.Headers.XFrameOptions="DENY";
    context.Response.Headers["Referrer-Policy"]="same-origin";
    context.Response.Headers["Content-Security-Policy"]="default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    try {await next();}
    catch(Exception ex) when(ex is UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException or DbUpdateException or DbUpdateConcurrencyException or FormatException)
    {
        if(context.Response.HasStarted)throw;
        context.Response.StatusCode=ex is UnauthorizedAccessException?403:ex is KeyNotFoundException?404:409;
        context.Response.ContentType="text/plain; charset=utf-8";
        await context.Response.WriteAsync(ex is DbUpdateException?"Dữ liệu có liên kết hoặc mã đã tồn tại. Hãy tải lại và kiểm tra.":ex.Message);
    }
});
app.UseRequestLocalization(new RequestLocalizationOptions().SetDefaultCulture("vi-VN").AddSupportedCultures("vi-VN").AddSupportedUICultures("vi-VN"));
app.UseStaticFiles();app.UseRouting();app.UseAuthentication();
app.Use(async(context,next)=>{
    if(context.User.Identity?.IsAuthenticated==true){var manager=context.RequestServices.GetRequiredService<UserManager<AppUser>>();var user=await manager.GetUserAsync(context.User);if(user==null||!user.Active){await context.RequestServices.GetRequiredService<SignInManager<AppUser>>().SignOutAsync();context.Response.Redirect("/Account/Login");return;}}
    if(context.User.Identity?.IsAuthenticated==true) context.Response.Headers.CacheControl="no-store";
    await next();
});
app.UseAuthorization();app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}");
app.MapGet("/health/ready",async(AccountingDbContext db)=>{
    try{return await db.Database.CanConnectAsync()&&(!db.Database.IsRelational()||!(await db.Database.GetPendingMigrationsAsync()).Any())?Results.Ok(new{status="ready"}):Results.StatusCode(503);}
    catch{return Results.StatusCode(503);}
});
app.Run();

public class UserPrincipalFactory(UserManager<AppUser> users,RoleManager<IdentityRole> roles,Microsoft.Extensions.Options.IOptions<IdentityOptions> options) : UserClaimsPrincipalFactory<AppUser,IdentityRole>(users,roles,options) { }
