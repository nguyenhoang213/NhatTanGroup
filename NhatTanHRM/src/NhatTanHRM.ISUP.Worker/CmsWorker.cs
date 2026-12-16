using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Services;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class CmsWorker(IOptions<IsupOptions> options, DeviceSessionManager sessions,
    IsupStateQueue stateQueue, IsupAlarmWorker alarmWorker, IServiceScopeFactory scopeFactory, IDataProtectionProvider dataProtection,
    ILogger<CmsWorker> logger) : BackgroundService
{
    // HCISUPPublic.h: NET_EHOME_IPADDRESS = char[128], WORD, char[2].
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct IpAddress
    {
        public fixed byte Address[128];
        public ushort Port;
        public fixed byte Reserved[2];
    }

    // HCISUPCMS.h: NET_EHOME_CMS_LISTEN_PARAM. Default SDK alignment, x64 pointers.
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ListenParam
    {
        public IpAddress Address;
        public IntPtr Callback;
        public IntPtr UserData;
        public uint KeepAliveSeconds;
        public uint TimeoutCount;
        public fixed byte Reserved[24];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct RegistrationInfo
    {
        public uint Size, NetUnitType;
        public fixed byte DeviceId[256];
        public fixed byte Firmware[24];
        public IpAddress DeviceAddress;
        public uint DeviceType, Manufacture;
        public fixed byte Password[32];
        public fixed byte ShortSerial[12];
        public byte Reliable, WebSocket, Redirect;
        public fixed byte ProtocolVersion[6];
        public fixed byte SessionKey[16];
        public byte Market, Reserved1, Support;
        public fixed byte Reserved[24];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct RegistrationInfoV12
    {
        public RegistrationInfo Registration;
        public IpAddress ServerAddress;
        public fixed byte DeviceName[64];
        public fixed byte FullSerial[64];
        public fixed byte Reserved[128];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct SessionKey
    {
        public fixed byte DeviceId[256];
        public fixed byte Key[16];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct BlacklistServer
    {
        public IpAddress Address;
        public fixed byte ServerName[32], UserName[32], Password[32], Reserved[64];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ServerInfoV50
    {
        public uint Size, KeepAlive, Timeout;
        public IpAddress AlarmTcp, AlarmUdp;
        public uint AlarmServerType;
        public IpAddress Ntp;
        public uint NtpInterval;
        public IpAddress Picture;
        public uint PictureType;
        public BlacklistServer Blacklist;
        public IpAddress Redirect;
        public fixed byte CloudAccessKey[64], CloudSecretKey[64];
        public byte CloudHttps;
        public fixed byte Reserved1[3];
        public uint AlarmKeepAlive, AlarmTimeout, CloudPoolId;
        public fixed byte Reserved[368];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct PassThroughParam
    {
        public IntPtr RequestUrl;
        public uint RequestUrlLength;
        public IntPtr Conditions;
        public uint ConditionsLength;
        public IntPtr Input;
        public uint InputLength;
        public IntPtr Output;
        public uint OutputLength;
        public uint ReturnedLength;
        public uint TimeoutMs;
        public uint Handle;
        public fixed byte Reserved[24];
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int RegisterCallback(int userId, uint dataType, IntPtr outBuffer, uint outLength,
        IntPtr inBuffer, uint inLength, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int InitDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int FiniDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int StartDelegate(ref ListenParam parameters);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int StopDelegate(int handle);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint ErrorDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Ansi)]
    private delegate int LogToFileDelegate(int level, string directory, int autoDelete);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int InitConfigDelegate(int kind, IntPtr path);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int SessionDelegate(ref SessionKey key);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate int PassThroughDelegate(int userId, ref PassThroughParam param);
    private SessionDelegate? setSession;
    private PassThroughDelegate? passThrough;
    private ErrorDelegate? lastError;
    private readonly ConcurrentDictionary<int, (string DeviceId, string? Serial, string? ShortSerial)> pending = new();
    private readonly ConcurrentDictionary<string, byte> sessionKeysReady = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ValidateWindowsAbi();
        var config = options.Value;
        if (string.IsNullOrWhiteSpace(config.SdkPath))
            throw new InvalidOperationException("Cần cấu hình Isup:SdkPath.");
        if (config.DeviceId.Length > 255 || config.IsupKey.Length > 255)
            throw new InvalidOperationException("DeviceId hoặc IsupKey vượt giới hạn của SDK.");
        var library = NativeSdkLoader.LoadCms(config.SdkPath, config.LinuxSdkTrial || config.LinuxDeviceTrial || config.LinuxProductionEnabled);
        try
        {
            var init = Export<InitDelegate>(library, "NET_ECMS_Init");
            var fini = Export<FiniDelegate>(library, "NET_ECMS_Fini");
            var start = Export<StartDelegate>(library, "NET_ECMS_StartListen");
            var stop = Export<StopDelegate>(library, "NET_ECMS_StopListen");
            var getError = Export<ErrorDelegate>(library, "NET_ECMS_GetLastError");
            var setInitConfig = Export<InitConfigDelegate>(library, "NET_ECMS_SetSDKInitCfg");
            foreach (var item in new[] { (0, OperatingSystem.IsWindows() ? "libeay32.dll" : "libcrypto.so"),
                (1, OperatingSystem.IsWindows() ? "ssleay32.dll" : "libssl.so") })
            {
                var nativePath = Path.Combine(Path.GetFullPath(config.SdkPath), item.Item2);
                if (!File.Exists(nativePath)) throw new FileNotFoundException("Thiếu OpenSSL dependency của SDK", nativePath);
                var pointer = Marshal.StringToHGlobalAnsi(nativePath);
                try
                {
                    if (setInitConfig(item.Item1, pointer) == 0)
                        throw new InvalidOperationException($"NET_ECMS_SetSDKInitCfg({item.Item1}) thất bại, SDK error {getError()}.");
                }
                finally { Marshal.FreeHGlobal(pointer); }
            }
            lastError = getError;
            setSession = Export<SessionDelegate>(library, "NET_ECMS_SetDeviceSessionKey");
            passThrough = Export<PassThroughDelegate>(library, "NET_ECMS_ISAPIPassThrough");
            if(NativeLibrary.TryGetExport(library,"NET_ECMS_HTTPConfig",out var httpEntry))
                httpPassThrough=Marshal.GetDelegateForFunctionPointer<HttpPassThroughDelegate>(httpEntry);
            if (init() == 0) throw new InvalidOperationException($"NET_ECMS_Init thất bại, SDK error {getError()}.");
            if ((config.BiometricTestEnabled || config.BiometricsEnabled) && Export<LogToFileDelegate>(library, "NET_ECMS_SetLogToFile")(0, "", 0) == 0)
                throw new InvalidOperationException("Cannot disable native CMS logs for biometric test.");
            logger.LogInformation("ISUP CMS initialized");
            var handle = -1;
            RegisterCallback callback = (userId, type, outBuffer, outLength, inBuffer, inLength, _) =>
            {
                if (OperatingSystem.IsLinux() && config.LinuxSdkTrial) return 0;
                try { return OnRegister(userId, type, outBuffer, outLength, inBuffer, inLength, config); }
                catch (Exception error)
                {
                    logger.LogError(error, "CMS callback thất bại, loại {Type}, session {Session}", type, userId);
                    return 0;
                }
            };
            try
            {
                unsafe
                {
                    var param = new ListenParam { Callback = Marshal.GetFunctionPointerForDelegate(callback),
                        KeepAliveSeconds = config.KeepAlive, TimeoutCount = config.Timeout };
                    var bytes = Encoding.ASCII.GetBytes(config.ListenAddress);
                    if (bytes.Length >= 128) throw new InvalidOperationException("ListenAddress quá dài.");
                    byte* address = param.Address.Address;
                    bytes.CopyTo(new Span<byte>(address, 128));
                    param.Address.Port = config.CmsPort;
                    handle = start(ref param);
                }
                if (handle < 0) throw new InvalidOperationException($"NET_ECMS_StartListen thất bại, SDK error {getError()}.");
                logger.LogInformation("ISUP CMS lắng nghe {Address}:{Port}", config.ListenAddress, config.CmsPort);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            finally
            {
                if (handle >= 0 && stop(handle) == 0)
                    logger.LogError("NET_ECMS_StopListen thất bại, SDK error {Code}", getError());
                GC.KeepAlive(callback);
                fini();
            }
        }
        finally { NativeLibrary.Free(library); }
    }

    private unsafe int OnRegister(int userId, uint type, IntPtr outBuffer, uint outLength,
        IntPtr inBuffer, uint inLength, IsupOptions config)
    {
        if (type != 8)
            logger.LogInformation("ISUP CMS callback loại {Type}, session {Session}, outLen {OutLength}, inLen {InLength}",
                type, userId, outLength, inLength);
        if (type == 1 && (outBuffer == IntPtr.Zero || outLength < sizeof(RegistrationInfo)))
        {
            var ended=sessions.OfflineByUserId(userId);
            pending.TryRemove(userId,out _);
            if(ended!=null)
            {
                sessionKeysReady.TryRemove(ended.DeviceId,out _);
                stateQueue.Events.Writer.TryWrite(new(ended.DeviceId,userId,false,DateTimeOffset.UtcNow));
                logger.LogInformation("Thiết bị ISUP {DeviceId} offline, session {Session}",ended.DeviceId,userId);
            }
            return 1;
        }
        if (outBuffer == IntPtr.Zero || outLength < sizeof(RegistrationInfo))
        {
            logger.LogWarning("ISUP CMS callback loại {Type} thiếu dữ liệu đăng ký", type);
            return 0;
        }
        var registration = (RegistrationInfoV12*)outBuffer;
        var deviceId = Encoding.ASCII.GetString(new ReadOnlySpan<byte>(registration->Registration.DeviceId, 256)).TrimEnd('\0');
        if (config.LinuxDeviceTrial && !config.LinuxDeviceAllowedDevices.Contains(deviceId, StringComparer.Ordinal)) return 0;
        if (config.BiometricsOnly && !config.BiometricAllowedDevices.Contains(deviceId, StringComparer.Ordinal)) return 0;
        if (type == 3) // ENUM_DEV_AUTH: SDK expects ISUP key in pInBuffer.
        {
            var configuredKey = GetDeviceKey(deviceId, config);
            if (string.IsNullOrWhiteSpace(configuredKey))
            {
                logger.LogWarning("ISUP CMS không có key cấu hình cho Device ID {DeviceId}", deviceId);
                return 0;
            }
            var keyBytes = Encoding.ASCII.GetBytes(configuredKey);
            if (inBuffer == IntPtr.Zero || keyBytes.Length > inLength) return 0;
            Marshal.Copy(keyBytes, 0, inBuffer, keyBytes.Length);
            logger.LogInformation("ISUP CMS nhận yêu cầu xác thực cho {DeviceId}", deviceId);
            return 1;
        }
        if (type is 4 or 6) // ENUM_DEV_SESSIONKEY / ENUM_DEV_SESSIONKEY_REQ
        {
            SessionKey key = default;
            new ReadOnlySpan<byte>(registration->Registration.DeviceId, 256).CopyTo(new Span<byte>(key.DeviceId, 256));
            new ReadOnlySpan<byte>(registration->Registration.SessionKey, 16).CopyTo(new Span<byte>(key.Key, 16));
            if (setSession?.Invoke(ref key) != 1)
            {
                logger.LogWarning("ISUP CMS đặt Session Key thất bại cho {DeviceId}, SDK error {Code}", deviceId, lastError?.Invoke());
                return 0;
            }
            alarmWorker.SetSessionKey(deviceId,
                new ReadOnlySpan<byte>(registration->Registration.DeviceId, 256).ToArray(),
                new ReadOnlySpan<byte>(registration->Registration.SessionKey, 16).ToArray());
            sessionKeysReady[deviceId] = 1;
            if (pending.TryRemove(userId, out var candidate) && candidate.DeviceId == deviceId)
            {
                sessionKeysReady.TryRemove(deviceId, out _);
                MarkOnline(deviceId, userId, candidate.Serial, candidate.ShortSerial);
            }
            return 1;
        }
        if (type is 0 or 7) // ENUM_DEV_ON / ENUM_DEV_DAS_REREGISTER
        {
            if (outLength < sizeof(RegistrationInfoV12) || inBuffer == IntPtr.Zero || inLength < sizeof(ServerInfoV50) ||
                string.IsNullOrWhiteSpace(config.AdvertisedAddressFor(deviceId))) return 0;
            ServerInfoV50 info = default;
            info.Size = (uint)sizeof(ServerInfoV50);
            info.KeepAlive = config.KeepAlive;
            info.Timeout = config.Timeout;
            info.AlarmServerType = config.AlarmServerType;
            SetAddress(ref info.AlarmTcp, config.AdvertisedAddressFor(deviceId), config.AlarmTcpPort);
            SetAddress(ref info.AlarmUdp, config.AdvertisedAddressFor(deviceId), config.AlarmUdpPort);
            info.AlarmKeepAlive = config.KeepAlive;
            info.AlarmTimeout = config.Timeout;
            *(ServerInfoV50*)inBuffer = info;
            var serial = Encoding.ASCII.GetString(new ReadOnlySpan<byte>(registration->FullSerial, 64)).TrimEnd('\0');
            var shortSerial = Encoding.ASCII.GetString(new ReadOnlySpan<byte>(registration->Registration.ShortSerial, 12)).TrimEnd('\0');
            pending[userId] = (deviceId, serial, shortSerial);
            logger.LogInformation("ISUP CMS đã gửi Server Information cho {DeviceId}, session {Session}", deviceId, userId);
            if (sessionKeysReady.TryRemove(deviceId, out _) && pending.TryRemove(userId, out _))
                MarkOnline(deviceId, userId, serial, shortSerial);
            return 1;
        }
        if (type == 1) // ENUM_DEV_OFF
        {
            if (sessions.Offline(deviceId, userId) is not null)
                stateQueue.Events.Writer.TryWrite(new(deviceId, userId, false, DateTimeOffset.UtcNow));
            pending.TryRemove(userId, out _);
            sessionKeysReady.TryRemove(deviceId, out _);
            logger.LogInformation("Thiết bị ISUP {DeviceId} offline, session {Session}", deviceId, userId);
            return 1;
        }
        if (type == 5) // ENUM_DEV_DAS_REQ
        {
            var json = System.Text.Json.JsonSerializer.Serialize(new { Type = "DAS", DasInfo = new
            { Address = config.AdvertisedAddressFor(deviceId), Domain = "", ServerID = "", Port = config.CmsPort, UdpPort = config.CmsPort } });
            var bytes = Encoding.UTF8.GetBytes(json);
            if (inBuffer == IntPtr.Zero || bytes.Length + 1 > inLength) return 0;
            Marshal.Copy(bytes, 0, inBuffer, bytes.Length);
            Marshal.WriteByte(inBuffer, bytes.Length, 0);
            logger.LogInformation("ISUP CMS đã gửi DAS {Address}:{Port} cho {DeviceId}",
                config.AdvertisedAddressFor(deviceId), config.CmsPort, deviceId);
            return 1;
        }
        if (type is 8 or 2) // keepalive / address changed
        {
            if (!sessions.Touch(deviceId, userId)) return 0;
            stateQueue.Events.Writer.TryWrite(new(deviceId, userId, true, DateTimeOffset.UtcNow, SeenOnly: true));
            return 1;
        }
        if (type is 9 or 10 or 11) // key error / session error / sleep
        {
            if (sessions.Offline(deviceId, userId) is not null)
                stateQueue.Events.Writer.TryWrite(new(deviceId, userId, false, DateTimeOffset.UtcNow));
            pending.TryRemove(userId, out _);
            sessionKeysReady.TryRemove(deviceId, out _);
            logger.LogWarning("ISUP CMS trạng thái {Type} cho {DeviceId}", type, deviceId);
            return 1;
        }
        logger.LogWarning("Callback CMS loại {Type} chưa hỗ trợ cho {DeviceId}", type, deviceId);
        return 0;
    }

    private string? GetDeviceKey(string deviceId, IsupOptions config)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var device = db.AttendanceDevices.AsNoTracking()
            .Where(item => item.IsupDeviceId == deviceId)
            .Select(item => new { item.IsActive, item.IsupKeyCiphertext }).SingleOrDefault();
        if (device is null || !device.IsActive) return null;
        if (device?.IsupKeyCiphertext is { } ciphertext)
        {
            try { return dataProtection.CreateProtector(IsupSecretProtection.Purpose).Unprotect(ciphertext); }
            catch (System.Security.Cryptography.CryptographicException) when (config.LinuxDeviceTrial &&
                config.LinuxDeviceAllowedDevices.Contains(deviceId, StringComparer.Ordinal) &&
                config.LinuxDeviceKeySources.TryGetValue(deviceId, out var original) && original == ciphertext &&
                config.Devices.ContainsKey(deviceId))
            {
                // Private, selected-device transfer; never overwrite the Windows DPAPI ciphertext.
                return config.Devices[deviceId];
            }
        }
        return config.Devices.TryGetValue(deviceId, out var specificKey) ? specificKey :
            string.Equals(deviceId, config.DeviceId, StringComparison.Ordinal) ? config.IsupKey : null;
    }

    private void MarkOnline(string deviceId, int userId, string? serial, string? shortSerial)
    {
        sessions.Online(deviceId, userId, serial, shortSerial);
        stateQueue.Events.Writer.TryWrite(new(deviceId, userId, true, DateTimeOffset.UtcNow, serial));
        logger.LogInformation("ISUP CMS đã cấu hình session key và thiết bị {DeviceId} online, session {Session}", deviceId, userId);
        _ = Task.Run(() => ReadDeviceInfo(deviceId, userId));
    }

    private static unsafe void SetAddress(ref IpAddress target, string address, ushort port)
    {
        var bytes = Encoding.ASCII.GetBytes(address);
        if (bytes.Length >= 128) throw new InvalidOperationException("AdvertisedAddress quá dài.");
        fixed (IpAddress* ptr = &target) bytes.CopyTo(new Span<byte>(ptr->Address, 128));
        target.Port = port;
    }

    private void ReadDeviceInfo(string deviceId, int userId)
    {
        if (!sessions.TryGetOnline(deviceId, out var current) || current.UserId != userId) return;
        try
        {
            var xml = Request(deviceId, "GET", "/ISAPI/System/deviceInfo", null);
            using var xmlReader = System.Xml.XmlReader.Create(new StringReader(xml), new System.Xml.XmlReaderSettings
            { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 256 * 1024 });
            var document = System.Xml.Linq.XDocument.Load(xmlReader);
            string? Field(string name) => document.Root?.Elements()
                .FirstOrDefault(element => element.Name.LocalName == name)?.Value.Trim();
            if (document.Root?.Name.LocalName == "DeviceInfo" &&
                sessions.TryGetOnline(deviceId, out var latest) && latest.UserId == userId)
                stateQueue.Events.Writer.TryWrite(new(deviceId, userId, true, DateTimeOffset.UtcNow,
                    Field("serialNumber"), Field("model"), Field("firmwareVersion"), SeenOnly: true));
            logger.LogInformation("ISAPI PassThrough đã nhận deviceInfo cho {DeviceId}", deviceId);
            var count = Request(deviceId, "GET", "/ISAPI/AccessControl/UserInfo/Count?format=json", null);
            logger.LogInformation("ISAPI PassThrough đã nhận UserInfo Count {CountBytes} byte cho {DeviceId}",
                Encoding.UTF8.GetByteCount(count), deviceId);
            if(options.Value.LinuxDeviceTrial)
            {
                var clockXml=Request(deviceId,"GET","/ISAPI/System/time",null);
                using var clockReader=System.Xml.XmlReader.Create(new StringReader(clockXml),new System.Xml.XmlReaderSettings
                    {DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=256*1024});
                var clock=System.Xml.Linq.XDocument.Load(clockReader).Descendants().FirstOrDefault(x=>x.Name.LocalName=="localTime")?.Value;
                if(DateTimeOffset.TryParse(clock,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var deviceTime))
                    logger.LogInformation("Linux clock diagnostic {DeviceId}: device {DeviceTime}, server {ServerTime}, driftSeconds {DriftSeconds}",
                        deviceId,deviceTime,DateTimeOffset.UtcNow,Math.Round((deviceTime-DateTimeOffset.UtcNow).TotalSeconds));
            }
        }
        catch (Exception error) { logger.LogWarning("ISAPI PassThrough thất bại cho {DeviceId}: {Reason}", deviceId, error.Message); }
    }

    public string Request(string deviceId, string method, string path, string? body)
    {
        return sessions.WithOnline(deviceId, current => RequestCore(current.UserId, method, path, body));
    }

    private string RequestCore(int userId, string method, string path, string? body)
        => RequestCore(userId, method, path, body, options.Value.IsapiTimeoutMs,
            (buffer, count) => Encoding.UTF8.GetString(buffer, 0, count).TrimEnd('\0'));

    // Only the allowlisted test commands use this path. Raw responses never leave this method.
    public BiometricReply RequestBiometric(string method, string path, string? body, uint timeoutMs,
        long generation, CancellationToken cancellationToken)
    {
        if (!options.Value.BiometricTestEnabled) throw new InvalidOperationException("Biometric test disabled.");
        BiometricProtocol.ValidateRequest(method, path, body);
        return sessions.WithOnline(BiometricProtocol.DeviceId, session =>
        {
            if (session.Generation != generation) throw new InvalidOperationException("Device session changed.");
            return RequestCore(session.UserId, method, path, body, timeoutMs, (buffer, count) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = BiometricProtocol.Parse(buffer, count, path);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            });
        }, cancellationToken);
    }

    private T RequestCore<T>(int userId, string method, string path, string? body, uint timeoutMs,
        Func<byte[], int, T> readResponse,int responseCapacity=256*1024)
    {
        if (method is not ("GET" or "POST" or "PUT" or "DELETE") || !path.StartsWith("/ISAPI/", StringComparison.Ordinal) ||
            path.Contains('\r') || path.Contains('\n')) throw new ArgumentException("Yêu cầu ISAPI không hợp lệ.");
        var url = Encoding.ASCII.GetBytes($"{method} {path}");
        var input = body is null ? [] : Encoding.UTF8.GetBytes(body);
        if(responseCapacity is <262144 or >2097152)throw new ArgumentOutOfRangeException(nameof(responseCapacity));
        var output = new byte[responseCapacity];
        var urlPtr = Marshal.AllocHGlobal(url.Length + 1);
        var inputPtr = input.Length == 0 ? IntPtr.Zero : Marshal.AllocHGlobal(input.Length);
        var outputPtr = Marshal.AllocHGlobal(output.Length);
        try
        {
            Marshal.Copy(output, 0, outputPtr, output.Length);
            Marshal.Copy(url, 0, urlPtr, url.Length);
            Marshal.WriteByte(urlPtr, url.Length, 0);
            if (inputPtr != IntPtr.Zero) Marshal.Copy(input, 0, inputPtr, input.Length);
            var param = new PassThroughParam { RequestUrl = urlPtr, RequestUrlLength = (uint)url.Length,
                Input = inputPtr, InputLength = (uint)input.Length, Output = outputPtr,
                OutputLength = (uint)output.Length, TimeoutMs = Math.Clamp(timeoutMs, 1000u, 30000u) };
            if (passThrough?.Invoke(userId, ref param) != 1)
                throw new InvalidOperationException($"SDK error {lastError?.Invoke()}.");
            if (param.ReturnedLength > output.Length) throw new InvalidOperationException("SDK trả độ dài vượt buffer.");
            Marshal.Copy(outputPtr, output, 0, param.ReturnedLength == 0 ? output.Length : (int)param.ReturnedLength);
            var count = param.ReturnedLength == 0 ? Array.IndexOf(output, (byte)0) : (int)param.ReturnedLength;
            if (count < 0) count = output.Length;
            if (count == 0) throw new InvalidOperationException($"ISAPI PassThrough không trả nội dung ({method} {path}), SDK error {lastError?.Invoke()}.");
            return readResponse(output, count);
        }
        finally
        {
            // Includes cancellation, malformed responses and native SDK errors.
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(output);
            Marshal.Copy(output, 0, outputPtr, output.Length);
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(input);
            if (inputPtr != IntPtr.Zero) Marshal.Copy(input, 0, inputPtr, input.Length);
            Marshal.FreeHGlobal(urlPtr);
            if (inputPtr != IntPtr.Zero) Marshal.FreeHGlobal(inputPtr);
            Marshal.FreeHGlobal(outputPtr);
        }
    }

    private static T Export<T>(IntPtr library, string name) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

    private static unsafe void ValidateWindowsAbi()
    {
        if (IntPtr.Size != 8 || sizeof(IpAddress) != 132 || sizeof(RegistrationInfo) != 524 ||
            sizeof(RegistrationInfoV12) != 912 || sizeof(ServerInfoV50) != 1488 ||
            sizeof(SessionKey) != 272 || sizeof(ListenParam) != 184 || sizeof(PassThroughParam) != 96)
            throw new PlatformNotSupportedException($"Kích thước ABI Win64 không khớp: IP={sizeof(IpAddress)}, Reg={sizeof(RegistrationInfo)}, V12={sizeof(RegistrationInfoV12)}, Server={sizeof(ServerInfoV50)}, Key={sizeof(SessionKey)}, Listen={sizeof(ListenParam)}, Pass={sizeof(PassThroughParam)}.");
    }
}
