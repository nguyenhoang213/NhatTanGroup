namespace NhatTanHRM.ISUP.Worker;

public sealed class IsupOptions
{
    public string SdkPath { get; set; } = "";
    // Explicit loopback-only Development trial until Linux device callback ABI is verified.
    public bool LinuxSdkTrial { get; set; }
    // Explicit Development LAN trial, after Linux header/callback verification.
    public bool LinuxDeviceTrial { get; set; }
    public bool LinuxBiometricTrial { get; set; }
    // Explicit Production opt-in; independent of the Development trials.
    public bool LinuxProductionEnabled { get; set; }
    public bool IsValidLinuxProduction(bool linux, bool production) => !LinuxProductionEnabled ||
        linux && production && !LinuxSdkTrial && !LinuxDeviceTrial && !LinuxBiometricTrial &&
        !BiometricTestEnabled && !BiometricsOnly && LinuxDeviceKeySources.Count == 0 &&
        Path.IsPathFullyQualified(SdkPath) && Path.IsPathFullyQualified(AlarmSpoolDirectory) &&
        CmsPort == 7660 && AlarmTcpPort == 7661 && AlarmUdpPort == 7661 &&
        System.Net.IPAddress.TryParse(ListenAddress, out var listen) &&
        listen.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
        System.Net.IPAddress.TryParse(AdvertisedAddress, out var advertised) &&
        advertised.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
        !System.Net.IPAddress.IsLoopback(advertised) && !advertised.Equals(System.Net.IPAddress.Any) &&
        !advertised.Equals(System.Net.IPAddress.Broadcast);
    public string[] LinuxDeviceAllowedDevices { get; set; } = [];
    public Dictionary<string, string> LinuxDeviceKeySources { get; set; } = new(StringComparer.Ordinal);
    public bool IsValidLinuxDeviceTrial(bool linux, bool development) => !LinuxDeviceTrial ||
        linux && development && !LinuxSdkTrial && (!BiometricsEnabled || LinuxBiometricTrial) && !BiometricTestEnabled && !BiometricsOnly &&
        CmsPort != 7660 && AlarmTcpPort != 7661 && AlarmUdpPort != 7661 &&
        LinuxDeviceAllowedDevices.Length is > 0 and <= 16 && LinuxDeviceAllowedDevices.Distinct(StringComparer.Ordinal).Count() == LinuxDeviceAllowedDevices.Length &&
        LinuxDeviceAllowedDevices.All(id => !string.IsNullOrWhiteSpace(id) && id.Length <= 255 && id.All(ch => ch is >= '!' and <= '~')) &&
        PrivateIPv4(ListenAddress) && PrivateIPv4(AdvertisedAddress);
    public bool IsValidLinuxBiometricTrial(bool linux,bool development) => !LinuxBiometricTrial ||
        LinuxDeviceTrial && BiometricsEnabled && IsValidLinuxDeviceTrial(linux,development);
    private static bool PrivateIPv4(string address)
    {
        if (!System.Net.IPAddress.TryParse(address, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        var bytes = ip.GetAddressBytes();
        return bytes[0] == 10 || bytes[0] == 172 && bytes[1] is >= 16 and <= 31 || bytes[0] == 192 && bytes[1] == 168;
    }
    public string ListenAddress { get; set; } = "0.0.0.0";
    public string AdvertisedAddress { get; set; } = "";
    public Dictionary<string,string> DeviceAdvertisedAddresses {get;set;}=new(StringComparer.Ordinal);
    public string AdvertisedAddressFor(string deviceId)
    {
        if(!DeviceAdvertisedAddresses.TryGetValue(deviceId,out var address))return AdvertisedAddress;
        if(!System.Net.IPAddress.TryParse(address,out var parsed)||System.Net.IPAddress.IsLoopback(parsed)||parsed.Equals(System.Net.IPAddress.Any)||parsed.Equals(System.Net.IPAddress.IPv6Any))
            throw new InvalidOperationException("Địa chỉ ISUP riêng của thiết bị không hợp lệ.");
        return parsed.ToString();
    }
    public ushort CmsPort { get; set; } = 7660;
    public ushort AlarmTcpPort { get; set; } = 7661;
    public ushort AlarmUdpPort { get; set; } = 7661;
    // 0 = UDP, 1 = TCP/UDP, 2 = MQTT (HCISUPAlarm protocol 2).
    public uint AlarmServerType { get; set; } = 2;
    public string DeviceId { get; set; } = "";
    public string IsupKey { get; set; } = "";
    public Dictionary<string, string> Devices { get; set; } = new(StringComparer.Ordinal);
    public uint KeepAlive { get; set; } = 30;
    public uint Timeout { get; set; } = 3;
    public uint IsapiTimeoutMs { get; set; } = 5000;
    // Explicitly enabled only for the MCCTEST diagnostic branch. No TCP listener.
    public bool BiometricTestEnabled { get; set; }
    public bool BiometricsEnabled { get; set; }
    // Address reachable by terminals; never use the website's localhost URL.
    public string FaceImageBaseUrl { get; set; } = "";
    public string FaceImageListenUrl { get; set; } = "http://0.0.0.0:7662";
    public bool BiometricsOnly { get; set; }
    public string[] BiometricAllowedDevices { get; set; } = [];
    public string BiometricTrialEmployeeCode { get; set; } = "";
    public DateTimeOffset HistoryStartAt { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(7));
    public int HistoryPollMinutes { get; set; } = 10;
    public int HistoryPageSize { get; set; } = 30;
    public int HistoryWindowDays { get; set; } = 1;
    public int HistoryOverlapMinutes { get; set; } = 15;
    public int MaxConcurrentHistoryDevices { get; set; } = 1;
    public int PersistenceBatchSize { get; set; } = 100;
    public int MaxRetryAttempts { get; set; } = 3;
    public int RetryInitialDelaySeconds { get; set; } = 2;
    public int RetryMaxDelaySeconds { get; set; } = 60;
    public int AlarmQueueCapacity { get; set; } = 1024;
    public string AlarmSpoolDirectory { get; set; } = "isup-spool";
    public int AlarmSpoolMaxFiles { get; set; } = 1000;
}
