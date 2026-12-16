using System.Security.Cryptography;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

// Only normalized JPEGs already authorized by the command processor enter this store.
// Tokens carry no employee identifiers. They are bearer credentials and must never be logged.
public sealed class FaceImageLeaseStore(string directory, Uri baseUrl, TimeProvider? clock = null)
{
    private readonly object gate = new();
    private readonly Dictionary<string,DateTimeOffset> leases = new(StringComparer.Ordinal);
    private readonly TimeProvider time = clock ?? TimeProvider.System;
    public static Uri ValidateBaseUrl(string value)
    {
        if (!Uri.TryCreate(value,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.AbsolutePath != "/" ||
            uri.IsLoopback || uri.Host is "0.0.0.0" or "::")
            throw new InvalidOperationException("Cần địa chỉ HTTP phục vụ ảnh mà máy chấm công truy cập được, không kèm đường dẫn hoặc thông tin đăng nhập.");
        return uri;
    }
    public string Publish(byte[] jpeg)
    {
        if (!FacePayload.IsJpeg(jpeg) || jpeg.Length > FacePayload.MaximumImageBytes)
            throw new RequestRuleException("Ảnh truyền tới thiết bị phải là JPEG hợp lệ, tối đa 1 MiB.");
        lock(gate)
        {
            SweepCore();
            if(leases.Count >= 128)throw new RequestRuleException("Đang có nhiều ảnh chờ máy tải. Vui lòng thử lại sau.");
            Directory.CreateDirectory(directory);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var path = Path.Combine(directory,token+".jpg");
            try
            {
                using(var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(jpeg);
                leases.Add(token,time.GetUtcNow().AddMinutes(2));
                return new Uri(baseUrl,"biometric-face/"+token+".jpg").AbsoluteUri;
            }
            catch { File.Delete(path); throw; }
        }
    }
    public byte[]? Read(string token)
    {
        if(token.Length!=64 || token.Any(c=>!char.IsAsciiHexDigit(c)))return null;
        lock(gate)
        {
            if(!leases.TryGetValue(token,out var until) || until<=time.GetUtcNow())return null;
            return File.ReadAllBytes(Path.Combine(directory,token+".jpg"));
        }
    }
    public void Sweep() { lock(gate)SweepCore(); }
    private void SweepCore()
    {
        if(!Directory.Exists(directory))return;
        foreach(var path in Directory.EnumerateFiles(directory,"*.jpg"))
        {
            var token=Path.GetFileNameWithoutExtension(path);
            if(token.Length!=64 || token.Any(c=>!char.IsAsciiHexDigit(c)))continue;
            if(leases.TryGetValue(token,out var until) && until>time.GetUtcNow())continue;
            File.Delete(path); leases.Remove(token);
        }
    }
    public void Clear()
    {
        lock(gate){leases.Clear();SweepCore();}
    }
}
