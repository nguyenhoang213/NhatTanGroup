using NhatTanHRM.ISUP.Worker;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NhatTanHRM.Data;
using NhatTanHRM.Services;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
IsupSecretProtection.AddSharedKeyRing(builder.Services, builder.Configuration);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var websiteDirectory = new[]
{
    Path.Combine(builder.Environment.ContentRootPath, "src", "NhatTanHRM.Web"),
    Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "NhatTanHRM.Web"))
}.FirstOrDefault(path => File.Exists(Path.Combine(path, "NhatTanHRM.csproj")));
// Local repository runs can share the website database without copying credentials.
// Explicit Worker configuration (including environment variables) takes priority.
if (string.IsNullOrWhiteSpace(connectionString))
{
    if (websiteDirectory is not null)
    {
        var websiteSettings = new ConfigurationBuilder().SetBasePath(websiteDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true)
            .AddUserSecrets(typeof(ApplicationDbContext).Assembly, optional: true)
            .Build();
        connectionString = websiteSettings.GetConnectionString("DefaultConnection");
    }
}
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Thiếu ConnectionStrings:DefaultConnection cho ISUP Worker.");
builder.Services.AddOptions<IsupOptions>().Bind(builder.Configuration.GetSection("Isup"))
    .PostConfigure(options =>
    {
        if (string.IsNullOrWhiteSpace(options.SdkPath) && OperatingSystem.IsWindows() && websiteDirectory is not null)
        {
            var bundledSdk = Path.Combine(websiteDirectory, "Hikvision.ISUP.SDK", "lib64");
            if (File.Exists(Path.Combine(bundledSdk, "HCISUPCMS.dll")) &&
                File.Exists(Path.Combine(bundledSdk, "HCISUPAlarm.dll")))
                options.SdkPath = bundledSdk;
        }
    })
    .Validate(options => !string.IsNullOrWhiteSpace(options.SdkPath),
        "Cần cấu hình Isup:SdkPath trỏ tới thư mục SDK ISUP Win64 (lib64).")
    .Validate(options => !string.IsNullOrWhiteSpace(options.AdvertisedAddress),
        "Cần cấu hình Isup:AdvertisedAddress là IP mà máy chấm công truy cập được.")
    .Validate(options => options.CmsPort > 0 && options.AlarmTcpPort > 0 && options.AlarmUdpPort > 0 &&
        options.AlarmServerType <= 2 &&
        options.HistoryPollMinutes > 0 && options.HistoryPageSize > 0 && options.HistoryWindowDays > 0 &&
        options.MaxConcurrentHistoryDevices > 0 && options.PersistenceBatchSize > 0 &&
        options.MaxRetryAttempts > 0 && options.RetryInitialDelaySeconds > 0 && options.RetryMaxDelaySeconds >= options.RetryInitialDelaySeconds &&
        options.AlarmQueueCapacity >= 32, "Cấu hình Isup không hợp lệ.")
    .ValidateOnStart();
builder.Services.AddOptions<IsupOptions>().Validate(o => !o.LinuxSdkTrial ||
    OperatingSystem.IsLinux() && builder.Environment.IsDevelopment() &&
    System.Net.IPAddress.TryParse(o.ListenAddress, out var listenIp) && System.Net.IPAddress.IsLoopback(listenIp) &&
    System.Net.IPAddress.TryParse(o.AdvertisedAddress, out var advertisedIp) && System.Net.IPAddress.IsLoopback(advertisedIp) &&
    o.CmsPort != 7660 && o.AlarmTcpPort != 7661 && o.AlarmUdpPort != 7661 &&
    !o.BiometricsEnabled && !o.BiometricTestEnabled,
    "LinuxSdkTrial chỉ dùng Development trên localhost, cổng riêng và tắt sinh trắc học; chưa nhận thiết bị thật.");
builder.Services.AddOptions<IsupOptions>().Validate(o=>!o.BiometricsOnly ||
    o.BiometricsEnabled && o.CmsPort!=7660 && o.AlarmTcpPort!=7661 && o.AlarmUdpPort!=7661 && o.BiometricAllowedDevices.Length>0,
    "Worker sinh trắc học cô lập cần bật tính năng, cổng riêng và danh sách thiết bị được phép.");
builder.Services.AddOptions<IsupOptions>().Validate(o => o.IsValidLinuxDeviceTrial(OperatingSystem.IsLinux(), builder.Environment.IsDevelopment()),
    "LinuxDeviceTrial cần Development Linux, IP LAN nội bộ, danh sách Device ID cụ thể và cổng riêng. Sinh trắc học cần bật riêng LinuxBiometricTrial.");
builder.Services.AddOptions<IsupOptions>().Validate(o => o.IsValidLinuxBiometricTrial(OperatingSystem.IsLinux(),builder.Environment.IsDevelopment()),
    "LinuxBiometricTrial chỉ dùng cùng LinuxDeviceTrial và BiometricsEnabled trong Development Linux.");
builder.Services.AddOptions<IsupOptions>().Validate(o => o.IsValidLinuxProduction(OperatingSystem.IsLinux(), builder.Environment.IsProduction()),
    "Linux Production cần bật riêng, tắt mọi chế độ thử, đường dẫn SDK/spool tuyệt đối, IP quảng bá IPv4 và cổng CMS 7660/Alarm 7661.");
builder.Services.AddOptions<IsupOptions>().Validate(o=>!(o.BiometricsEnabled&&o.BiometricTestEnabled),
    "Không bật đồng thời kênh chẩn đoán MCCTEST cũ và kênh sinh trắc học nghiệp vụ.");
builder.Services.AddSingleton<DeviceSessionManager>();
builder.Services.AddSingleton<IsupStateQueue>();
builder.Services.AddSingleton<AttendanceAlarmQueue>();
builder.Services.AddSingleton<AttendanceAlarmSpool>();
builder.Services.AddSingleton<AttendancePersistenceService>();
builder.Services.AddSingleton<IsupAlarmWorker>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<IsupAlarmWorker>());
if (!builder.Configuration.GetValue<bool>("Isup:BiometricsOnly"))
{
builder.Services.AddSingleton<AttendanceAlarmPersistenceWorker>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<AttendanceAlarmPersistenceWorker>());
builder.Services.AddHostedService<IsupHistoryWorker>();
builder.Services.AddHostedService<IsupPersistenceWorker>();
builder.Services.AddHostedService<IsupConnectivityWorker>();
}
builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(
    connectionString));
builder.Services.AddSingleton<CmsWorker>();
builder.Services.AddSingleton<FaceImageTransfer>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<FaceImageTransfer>());
builder.Services.AddHostedService(provider => provider.GetRequiredService<CmsWorker>());
builder.Services.AddSingleton<BiometricTestService>();
builder.Services.AddHostedService<BiometricTestPipeWorker>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricAccess>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricAutoSync>();
builder.Services.AddScoped<NhatTanHRM.Services.Biometrics.BiometricCommandProcessor>();
builder.Services.AddSingleton<NhatTanHRM.Services.Biometrics.BiometricTemplateProtector>();
builder.Services.AddSingleton<BiometricDeviceTransport>();
builder.Services.AddSingleton<NhatTanHRM.Services.Biometrics.IBiometricDeviceTransport>(sp=>sp.GetRequiredService<BiometricDeviceTransport>());
builder.Services.AddHostedService<BiometricCommandWorker>();
builder.Services.AddHostedService<BiometricTrialAlarmObserver>();
if(builder.Configuration.GetValue<bool>("Isup:BiometricsEnabled"))
    builder.Services.Configure<HostOptions>(o=>o.ShutdownTimeout=TimeSpan.FromSeconds(60));
var host = builder.Build();
if (builder.Configuration.GetValue<bool>("Isup:LinuxSdkTrial"))
    host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("LinuxSdkTrial")
        .LogWarning("Worker Linux thử nghiệm: chỉ localhost; từ chối callback thiết bị. Chưa xác minh ABI đăng ký/Alarm và kết nối HRM_DB.");
if (builder.Configuration.GetValue<bool>("Isup:LinuxDeviceTrial"))
    host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("LinuxDeviceTrial")
        .LogWarning("Worker Linux Development LAN: chỉ nhận các Device ID được chỉ định; sinh trắc học: {BiometricsEnabled}.",builder.Configuration.GetValue<bool>("Isup:BiometricsEnabled"));
await host.RunAsync();
