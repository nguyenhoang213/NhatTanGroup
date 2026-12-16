using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

public sealed class IsupAlarmWorker(IOptions<IsupOptions> options, AttendanceAlarmQueue queue,
    ILogger<IsupAlarmWorker> logger) : BackgroundService
{
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct IpAddress { public fixed byte Address[128]; public ushort Port; public fixed byte Reserved[2]; }
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ListenParam
    {
        public IpAddress Address;
        public IntPtr Callback, User;
        public byte Protocol, UseCmsPort, UseThreadPool, Reserved1;
        public uint KeepAlive, Timeout;
        public fixed byte Reserved[20];
    }
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct AlarmMessage
    {
        public uint Type;
        public IntPtr AlarmInfo;
        public uint AlarmInfoLength;
        public IntPtr Xml;
        public uint XmlLength;
        public fixed byte Serial[12];
        public IntPtr HttpUrl;
        public uint HttpUrlLength;
        public fixed byte Reserved[12];
    }
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct IsapiInfo
    {
        public IntPtr Data;
        public uint DataLength;
        public byte DataType, Pictures;
        public fixed byte Reserved[2];
        public IntPtr PicturePack;
        public fixed byte Reserved2[32];
    }
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct SessionKey { public fixed byte DeviceId[256]; public fixed byte Key[16]; }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int AlarmCallback(int handle, IntPtr message, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int InitDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int FiniDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int StartDelegate(ref ListenParam parameters);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int StopDelegate(int handle);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint ErrorDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int InitConfigDelegate(int kind, IntPtr path);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int LocalConfigDelegate(int kind, IntPtr value);
    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Ansi)]
    private delegate int LogToFileDelegate(int level, string directory, int autoDelete);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int SessionDelegate(ref SessionKey key);

    private readonly object sessionGate = new();
    private readonly Dictionary<string, (byte[] DeviceId, byte[] Key)> pendingKeys = new(StringComparer.Ordinal);
    private SessionDelegate? setSession;
    private ErrorDelegate? lastError;
    private bool ready;

    public unsafe void SetSessionKey(string deviceId, byte[] deviceIdBytes, byte[] keyBytes)
    {
        if (deviceIdBytes.Length != 256 || keyBytes.Length != 16) return;
        lock (sessionGate)
        {
            if (!ready || setSession is null)
            {
                pendingKeys[deviceId] = ((byte[])deviceIdBytes.Clone(), (byte[])keyBytes.Clone());
                return;
            }
            SessionKey key = default;
            deviceIdBytes.CopyTo(new Span<byte>(key.DeviceId, 256));
            keyBytes.CopyTo(new Span<byte>(key.Key, 16));
            if (setSession(ref key) != 1)
                logger.LogWarning("Alarm SDK không nhận Session Key cho {DeviceId}, lỗi {Code}", deviceId, lastError?.Invoke());
            else
                logger.LogInformation("Alarm SDK đã nhận Session Key cho {DeviceId}", deviceId);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ValidateAbi();
        var config = options.Value;
        var library = NativeSdkLoader.LoadAlarm(config.SdkPath, config.LinuxSdkTrial || config.LinuxDeviceTrial || config.LinuxProductionEnabled);
        try
        {
            T Export<T>(string name) where T : Delegate =>
                Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));
            var init = Export<InitDelegate>("NET_EALARM_Init");
            var fini = Export<FiniDelegate>("NET_EALARM_Fini");
            var start = Export<StartDelegate>("NET_EALARM_StartListen");
            var stop = Export<StopDelegate>("NET_EALARM_StopListen");
            var error = Export<ErrorDelegate>("NET_EALARM_GetLastError");
            var initConfig = Export<InitConfigDelegate>("NET_EALARM_SetSDKInitCfg");
            var localConfig = Export<LocalConfigDelegate>("NET_EALARM_SetSDKLocalCfg");
            var logToFile = Export<LogToFileDelegate>("NET_EALARM_SetLogToFile");
            var session = Export<SessionDelegate>("NET_EALARM_SetDeviceSessionKey");
            foreach (var (kind, file) in new[] { (0, OperatingSystem.IsWindows() ? "libeay32.dll" : "libcrypto.so"),
                (1, OperatingSystem.IsWindows() ? "ssleay32.dll" : "libssl.so") })
            {
                var path = Path.Combine(Path.GetFullPath(config.SdkPath), file);
                if (!File.Exists(path)) throw new FileNotFoundException("Thiếu thư viện SDK Alarm", path);
                var pointer = Marshal.StringToHGlobalAnsi(path);
                try { if (initConfig(kind, pointer) == 0) throw new InvalidOperationException($"Alarm SetSDKInitCfg lỗi {error()}"); }
                finally { Marshal.FreeHGlobal(pointer); }
            }
            if (init() == 0) throw new InvalidOperationException($"Alarm SDK khởi tạo lỗi {error()}");
            // ISUP 5 requires the COM component path for Alarm TCP processing.
            var componentPath = Path.Combine(Path.GetFullPath(config.SdkPath), "HCAapSDKCom");
            if (!Directory.Exists(componentPath))
                throw new DirectoryNotFoundException($"Thiếu thư mục HCAapSDKCom của Alarm SDK: {componentPath}");
            var componentPointer = Marshal.StringToHGlobalAnsi(componentPath);
            try
            {
                if (localConfig(5, componentPointer) == 0)
                    throw new InvalidOperationException($"Alarm SetSDKLocalCfg(COM_PATH) lỗi {error()}");
            }
            finally { Marshal.FreeHGlobal(componentPointer); }
            logger.LogInformation("Alarm SDK đã cấu hình COM_PATH {Path}", componentPath);
            var sdkLogDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuanLyNhanSu", "IsupAlarmSdkLogs");
            Directory.CreateDirectory(sdkLogDirectory);
            if (config.BiometricTestEnabled || config.BiometricsEnabled)
            {
                if (logToFile(0, sdkLogDirectory, 0) == 0)
                    throw new InvalidOperationException("Cannot disable native Alarm logs for biometric test.");
            }
            else if (logToFile(3, sdkLogDirectory, 0) == 0)
                logger.LogWarning("Alarm SDK không bật được log nội bộ, lỗi {Code}", error());
            else
                logger.LogInformation("Alarm SDK ghi log chẩn đoán tại {Path}", sdkLogDirectory);
            lock (sessionGate)
            {
                setSession = session; lastError = error; ready = true;
                foreach (var (deviceId, key) in pendingKeys)
                {
                    SetSessionKey(deviceId, key.DeviceId, key.Key);
                    Array.Clear(key.Key);
                }
                pendingKeys.Clear();
            }
            AlarmCallback callback = (_, message, _) =>
            {
                if (OperatingSystem.IsLinux() && config.LinuxSdkTrial) return 0;
                try { return OnAlarm(message); }
                catch (Exception ex) { logger.LogError(ex, "Callback ISUP Alarm lỗi"); return 0; }
            };
            var tcp = -1;
            var udp = -1;
            try
            {
                if (config.AlarmServerType != 0)
                {
                    tcp = Start(config.AlarmServerType == 2 ? (byte)2 : (byte)0, config.AlarmTcpPort);
                    if (tcp < 0) throw new InvalidOperationException($"Alarm TCP/MQTT không lắng nghe được, SDK lỗi {error()}");
                }
                if (config.AlarmServerType != 2)
                {
                    udp = Start(1, config.AlarmUdpPort);
                    if (udp < 0) throw new InvalidOperationException($"Alarm UDP không lắng nghe được, SDK lỗi {error()}");
                }
                logger.LogInformation("ISUP Alarm lắng nghe chế độ {Mode} trên {Address}: TCP/MQTT {TcpPort}, UDP {UdpPort}",
                    config.AlarmServerType, config.ListenAddress, config.AlarmTcpPort, config.AlarmUdpPort);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            finally
            {
                lock (sessionGate) { ready = false; setSession = null; lastError = null; }
                if (udp >= 0) stop(udp);
                if (tcp >= 0) stop(tcp);
                GC.KeepAlive(callback);
                fini();
            }

            unsafe int Start(byte protocol, ushort port)
            {
                ListenParam param = default;
                param.Callback = Marshal.GetFunctionPointerForDelegate(callback);
                param.Protocol = protocol;
                param.KeepAlive = config.KeepAlive;
                param.Timeout = config.Timeout;
                var address = Encoding.ASCII.GetBytes(config.ListenAddress);
                if (address.Length >= 128) throw new InvalidOperationException("Isup:ListenAddress quá dài");
                address.CopyTo(new Span<byte>(param.Address.Address, 128));
                param.Address.Port = port;
                return start(ref param);
            }
        }
        finally { NativeLibrary.Free(library); }
    }

    private unsafe int OnAlarm(IntPtr pointer)
    {
        if (pointer == IntPtr.Zero) return 0;
        var message = (AlarmMessage*)pointer;
        logger.LogDebug("ALARM RAW: Type={Type}, InfoLength={InfoLength}, XmlLength={XmlLength}",
            message->Type, message->AlarmInfoLength, message->XmlLength);
        IntPtr data;
        uint length;
        if (message->Type == 13 && message->AlarmInfo != IntPtr.Zero && message->AlarmInfoLength >= sizeof(IsapiInfo))
        {
            var info = (IsapiInfo*)message->AlarmInfo;
            data = info->Data;
            length = info->DataLength;
        }
        else if (message->Type == 11)
        {
            // ACS AlarmInfo is an SDK structure; the XML buffer contains the attendance event.
            data = message->Xml;
            length = message->XmlLength;
            if (data == IntPtr.Zero || length == 0)
            {
                data = message->AlarmInfo;
                length = message->AlarmInfoLength;
            }
        }
        else
        {
            logger.LogDebug("Bỏ qua Alarm loại {Type} chưa hỗ trợ", message->Type);
            return 1;
        }
        logger.LogDebug("ISUP Alarm callback: loại {Type}, dữ liệu {Length} byte, XML {XmlLength} byte",
            message->Type, length, message->XmlLength);
        if (data == IntPtr.Zero || length == 0 || length > AttendanceAlarmParser.MaxPayloadBytes)
        {
            logger.LogWarning("Bỏ qua ISUP Alarm loại {Type}, kích thước {Length}", message->Type, length);
            return 1;
        }
        var payload = Encoding.UTF8.GetString(new ReadOnlySpan<byte>((void*)data, (int)length)).TrimEnd('\0');
        // Diagnostic fingerprint payloads must never reach the durable attendance spool or database.
        // Ordinary ACS attendance events (including fingerprint verification events) remain unchanged.
        if ((options.Value.BiometricTestEnabled || options.Value.BiometricsEnabled) && BiometricProtocol.ContainsTemplate(payload)) return 1;
        var serial = Encoding.ASCII.GetString(new ReadOnlySpan<byte>(message->Serial, 12)).TrimEnd('\0');
        if (!queue.Events.Writer.TryWrite(new(message->Type, serial, payload, DateTimeOffset.UtcNow)))
            logger.LogError("Hàng đợi ISUP Alarm đầy, loại {Type}, serial {Serial}", message->Type, serial);
        return 1;
    }

    private static unsafe void ValidateAbi()
    {
        if (IntPtr.Size != 8 || sizeof(IpAddress) != 132 || sizeof(ListenParam) != 184 ||
            sizeof(AlarmMessage) != 72 || sizeof(IsapiInfo) != 56 || sizeof(SessionKey) != 272)
            throw new PlatformNotSupportedException("ABI ISUP Alarm chỉ hỗ trợ Windows x64 với layout SDK hiện tại");
    }
}
