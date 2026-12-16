using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

public sealed class FaceImageTransfer(IOptions<IsupOptions> options, string? imageDirectory=null, ILogger<FaceImageTransfer>? logger=null) : BackgroundService
{
    private FaceImageLeaseStore? store;
    private WebApplication? server;
    public bool Enabled => store != null;
    public string Publish(byte[] jpeg) => store?.Publish(jpeg) ?? throw new InvalidOperationException("Chưa cấu hình địa chỉ HTTP phục vụ ảnh cho máy chấm công.");
    public override async Task StartAsync(CancellationToken ct)
    {
        var config=options.Value;
        if(!config.BiometricsEnabled || string.IsNullOrWhiteSpace(config.FaceImageBaseUrl))return;
        var baseUrl=FaceImageLeaseStore.ValidateBaseUrl(config.FaceImageBaseUrl);
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[]});
        // Never emit access logs containing temporary bearer URLs or image data.
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(config.FaceImageListenUrl);
        server=builder.Build();
        var images=new FaceImageLeaseStore(imageDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuanLyNhanSu","BiometricFaceTransfer"),baseUrl);
        images.Sweep();
        server.MapGet("/biometric-face/{file}",async (HttpContext context,string file)=>
        {
            var data=file.EndsWith(".jpg",StringComparison.Ordinal)?images.Read(file[..^4]):null;
            context.Response.Headers.CacheControl="no-store";
            context.Response.Headers["X-Content-Type-Options"]="nosniff";
            if(data==null){context.Response.StatusCode=404;return;}
            try
            {
                context.Response.ContentType="image/jpeg";context.Response.ContentLength=data.Length;
                await context.Response.Body.WriteAsync(data,context.RequestAborted);
                logger?.LogInformation("Thiết bị đã tải ảnh khuôn mặt tạm qua HTTP.");
            }
            finally{CryptographicOperations.ZeroMemory(data);}
        });
        await server.StartAsync(ct);
        store=images;
        await base.StartAsync(ct);
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(15));
        try{while(await timer.WaitForNextTickAsync(ct))store?.Sweep();}
        catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    }
    public override async Task StopAsync(CancellationToken ct)
    {
        await base.StopAsync(ct);
        if(server!=null){await server.StopAsync(ct);await server.DisposeAsync();}
        store?.Clear();store=null;
    }
}
