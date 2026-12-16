namespace NhatTanHRM.ISUP.Worker;

public sealed record BiometricProbe(bool Online, bool Ready, long Generation, BiometricReply? Identity = null,
    BiometricReply? Access = null, BiometricReply? Capture = null);
public sealed record BiometricTestStatus(string State, bool Busy, string? OperationId = null,
    BiometricProbe? Probe = null, BiometricReply? Result = null,
    string Cancellation = "LocalDiscardOnly;DeviceStopUnverified");

public sealed class BiometricTestService(CmsWorker cms, DeviceSessionManager sessions)
{
    private readonly object guard = new();
    private CancellationTokenSource? active;
    private Task? operation;
    private bool stopping;
    private BiometricTestStatus status = new("Idle", false);

    public BiometricTestStatus Status() { lock (guard) return status; }

    public BiometricTestStatus Start(string command, int fingerNo, int timeoutSeconds)
    {
        if (command is not ("probe" or "capture") || fingerNo is < 1 or > 10 || timeoutSeconds is < 3 or > 30)
            return new("InvalidCommand", false);
        lock (guard)
        {
            if (stopping) return new("Stopping", false);
            if (active is not null) return status with { State = "Busy" };
            active = new CancellationTokenSource();
            var cancellation = active;
            var id = Guid.NewGuid().ToString("N");
            status = new(command == "probe" ? "Probing" : "CheckingCapabilities", true, id);
            operation = Task.Run(() => Run(command, fingerNo, timeoutSeconds, id, cancellation));
            return status;
        }
    }

    public BiometricTestStatus Cancel(string? operationId)
    {
        lock (guard)
        {
            if (active is null) return status;
            if (operationId != status.OperationId) return new("OperationMismatch", true);
            active.Cancel();
            return status = status with { State = "CancelRequestedAwaitingSdk", Result = null };
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task? pending;
        lock (guard) { stopping = true; active?.Cancel(); pending = operation; }
        if (pending is not null) await pending.WaitAsync(cancellationToken);
    }

    private BiometricProbe Probe(CancellationToken ct)
    {
        if (!sessions.TryGetOnline(BiometricProtocol.DeviceId, out var session)) return new(false, false, 0);
        var identity = cms.RequestBiometric("GET", BiometricProtocol.DeviceInfo, null, 5000, session.Generation, ct);
        if (identity.ModelMatches != true) return new(true, false, session.Generation, identity);
        var access = cms.RequestBiometric("GET", BiometricProtocol.AccessCapabilities, null, 5000, session.Generation, ct);
        var capture = cms.RequestBiometric("GET", BiometricProtocol.CaptureCapabilities, null, 5000, session.Generation, ct);
        var ready = access.Supported == true && capture.Kind == "Read" &&
            capture.FingerMin is >= 1 and <= 10 && capture.FingerMax is >= 1 and <= 10 &&
            capture.FingerMin <= capture.FingerMax;
        return new(true, ready, session.Generation, identity, access, capture);
    }

    private void Run(string command, int fingerNo, int timeoutSeconds, string id, CancellationTokenSource cancellation)
    {
        BiometricProbe? probe = null;
        BiometricReply? result = null;
        var finalState = "Failed";
        try
        {
            var ct = cancellation.Token;
            probe = Probe(ct);
            ct.ThrowIfCancellationRequested();
            if (command == "probe") finalState = probe.Ready ? "Ready" : probe.Online ? "NotSupportedOrUnverified" : "Offline";
            else if (!probe.Ready || fingerNo < probe.Capture!.FingerMin || fingerNo > probe.Capture.FingerMax)
                finalState = "NotSupportedOrUnverified";
            else
            {
                lock (guard)
                {
                    ct.ThrowIfCancellationRequested();
                    status = new("WaitingForFinger", true, id, probe);
                }
                result = cms.RequestBiometric("POST", BiometricProtocol.Capture, BiometricProtocol.CaptureBody(fingerNo),
                    (uint)timeoutSeconds * 1000, probe.Generation, ct);
                ct.ThrowIfCancellationRequested();
                finalState = result.Kind;
            }
        }
        catch (OperationCanceledException) { finalState = "CancelledLocally"; result = null; }
        catch (InvalidOperationException error)
        {
            // Only inspect our own numeric SDK error. Never echo exception/response text.
            finalState = error.Message == "SDK error 10." ? "SdkTimeout" : "SdkOrSessionError";
        }
        catch { finalState = "Failed"; }
        finally
        {
            lock (guard)
            {
                if (cancellation.IsCancellationRequested) { finalState = "CancelledLocally"; result = null; }
                status = new(finalState, false, id, probe, result);
                active = null;
                cancellation.Dispose();
            }
        }
    }
}
