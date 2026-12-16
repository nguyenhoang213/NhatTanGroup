using System.IO.Pipes;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricPipeClient(IDataProtectionProvider provider) : IBiometricWorkerClient
{
    public const string PipeName = "QuanLyNhanSu.ISUP.Biometrics.v1";
    public const string Purpose = "IsupBiometrics.Internal.v1";
    public async Task<bool> Notify(Guid operationId, string actor, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(4));
        using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(deadline.Token);
            var protector = provider.CreateProtector(Purpose);
            var request = new BiometricPipeRequest(operationId, actor, DateTimeOffset.UtcNow, Guid.NewGuid());
            using var writer = new StreamWriter(pipe, leaveOpen:true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, leaveOpen:true);
            await writer.WriteLineAsync(protector.Protect(JsonSerializer.Serialize(request)).AsMemory(), deadline.Token);
            var line = await reader.ReadLineAsync(deadline.Token);
            if (line is null || line.Length > 8192) return false;
            var reply = JsonSerializer.Deserialize<BiometricPipeReply>(protector.Unprotect(line));
            return reply is {Accepted:true} && reply.Nonce == request.Nonce;
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or System.Security.Cryptography.CryptographicException or JsonException or UnauthorizedAccessException)
        { return false; }
    }
}
