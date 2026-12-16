using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

public sealed class BiometricTestPipeWorker(IOptions<IsupOptions> options, BiometricTestService service,
    ILogger<BiometricTestPipeWorker> logger) : BackgroundService
{
    public const string PipeName = "QuanLyNhanSu.ISUP.MCCTEST.BiometricTest";
    private sealed record Command(string CommandName, string DeviceId, int FingerNo = 1,
        int TimeoutSeconds = 20, string? OperationId = null);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Drain any native call before Host stops CmsWorker and frees its SDK library.
        await service.StopAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BiometricTestEnabled) return;
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("MCCTEST test pipe requires Windows.");
        logger.LogInformation("MCCTEST biometric diagnostic pipe enabled for current Windows user only.");
        while (!stoppingToken.IsCancellationRequested)
        {
            using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.WaitForConnectionAsync(stoppingToken);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                deadline.CancelAfter(TimeSpan.FromSeconds(3));
                // Bounded one-line requests; no generic URL/body or file output is accepted.
                var bytes = new byte[1024];
                var size = 0;
                while (size < bytes.Length)
                {
                    var n = await pipe.ReadAsync(bytes.AsMemory(size, 1), deadline.Token);
                    if (n == 0 || bytes[size++] == (byte)'\n') break;
                }
                BiometricTestStatus response;
                if (size == 0 || size == bytes.Length) response = new("InvalidCommand", false);
                else
                {
                    var command = JsonSerializer.Deserialize<Command>(bytes.AsSpan(0, size));
                    response = command is null || command.DeviceId != BiometricProtocol.DeviceId
                        ? new("DeviceNotAllowed", false)
                        : command.CommandName switch
                        {
                            "probe" or "capture" => service.Start(command.CommandName, command.FingerNo, command.TimeoutSeconds),
                            "status" => service.Status(),
                            "cancel" => service.Cancel(command.OperationId),
                            _ => new("InvalidCommand", false)
                        };
                }
                var json = JsonSerializer.SerializeToUtf8Bytes(response);
                await pipe.WriteAsync(json, deadline.Token);
                await pipe.WriteAsync(new byte[] { (byte)'\n' }, deadline.Token);
                await pipe.FlushAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) when (error is IOException or OperationCanceledException or JsonException)
            { /* A malformed/disconnected local client cannot terminate attendance processing. */ }
        }
    }
}
