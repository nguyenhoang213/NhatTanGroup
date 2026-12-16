namespace NhatTanHRM.ISUP.Worker;

// Retain the existing Windows process gate; Unix uses an exclusive open file,
// whose OS lock is released even if the Worker exits unexpectedly.
public sealed class BiometricWorkerLease : IDisposable
{
    private readonly Semaphore? semaphore;
    private readonly FileStream? file;
    private BiometricWorkerLease(Semaphore gate) => semaphore=gate;
    private BiometricWorkerLease(FileStream handle) => file=handle;
    public static BiometricWorkerLease Acquire(IsupOptions config)
    {
        if(OperatingSystem.IsWindows())
        {
            var gate=new Semaphore(1,1,"Local\\QuanLyNhanSu.IsupBiometrics.Worker");
            if(!gate.WaitOne(0)){gate.Dispose();throw new InvalidOperationException("A biometric command Worker is already active.");}
            return new(gate);
        }
        if(!OperatingSystem.IsLinux()||!(config.LinuxProductionEnabled || config.LinuxBiometricTrial && config.LinuxDeviceTrial)||!Path.IsPathFullyQualified(config.AlarmSpoolDirectory))
            throw new InvalidOperationException("Linux biometric Worker requires an explicit Linux mode and an absolute private state directory.");
        Directory.CreateDirectory(config.AlarmSpoolDirectory);
        var path=Path.Combine(config.AlarmSpoolDirectory,"biometrics.worker.lock");
        try
        {
            var handle=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            try{File.SetUnixFileMode(path,UnixFileMode.UserRead|UnixFileMode.UserWrite);return new(handle);}
            catch{handle.Dispose();throw;}
        }
        catch(IOException){throw new InvalidOperationException("A biometric command Worker is already active or its private state directory is unavailable.");}
    }
    public void Dispose(){file?.Dispose();if(semaphore!=null){semaphore.Release();semaphore.Dispose();}}
}
