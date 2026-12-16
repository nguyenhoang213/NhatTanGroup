using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace NhatTanHRM.Services;

public sealed class BrowserPushStore(IWebHostEnvironment environment, IDataProtectionProvider protectionProvider)
{
    private readonly string _directory = Path.Combine(environment.ContentRootPath, "PrivateUploads", "BrowserPush");
    private readonly IDataProtector _protector = protectionProvider.CreateProtector("BrowserPush.v1");
    private readonly object _gate = new();
    private readonly string _contentRoot = environment.ContentRootPath;

    public byte[] GetSigningKey()
    {
        lock (_gate)
        {
            var path = Path.Combine(_directory, "vapid.key");
            if (File.Exists(path))
                return Unprotect(path);

            using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var key = signer.ExportPkcs8PrivateKey();
            Write(path, key);
            return key;
        }
    }

    public bool IsSubscribed(string endpoint, string userId)
    {
        lock (_gate)
            return Read(GetPath(endpoint))?.UserId == userId;
    }

    public bool IsCurrent(BrowserPushSubscription subscription)
    {
        lock (_gate)
        {
            var current = Read(GetPath(subscription.Endpoint));
            return current?.UserId == subscription.UserId && current.Version == subscription.Version;
        }
    }

    public void Subscribe(string endpoint, string userId, long lastNotificationId, string? p256dh = null, string? auth = null)
    {
        lock (_gate)
        {
            var path = GetPath(endpoint);
            var current = Read(path);
            if (current?.UserId != userId)
                Write(path, JsonSerializer.SerializeToUtf8Bytes(new BrowserPushSubscription(
                    endpoint, userId, Guid.NewGuid(), lastNotificationId, p256dh, auth)));
            else if (BrowserPushEncryption.ValidKeys(p256dh,auth) && (current.P256dh!=p256dh || current.Auth!=auth))
                Write(path,JsonSerializer.SerializeToUtf8Bytes(current with { Version=Guid.NewGuid(),P256dh=p256dh,Auth=auth }));
        }
    }

    public void Unsubscribe(string endpoint, string userId)
    {
        lock (_gate)
        {
            var path = GetPath(endpoint);
            if (Read(path)?.UserId == userId)
                File.Delete(path);
        }
    }

    public List<BrowserPushSubscription> GetSubscriptions()
    {
        lock (_gate)
        {
            if (!Directory.Exists(_directory))
                return [];

            return Directory.EnumerateFiles(_directory, "*.subscription")
                .Select(Read).OfType<BrowserPushSubscription>().ToList();
        }
    }

    public bool TrySetCursor(BrowserPushSubscription subscription, long? lastNotificationId)
    {
        lock (_gate)
        {
            var path = GetPath(subscription.Endpoint);
            var current = Read(path);
            if (current?.Version != subscription.Version || current.LastNotificationId != subscription.LastNotificationId)
                return false;

            Write(path, JsonSerializer.SerializeToUtf8Bytes(subscription with { LastNotificationId = lastNotificationId }));
            return true;
        }
    }

    public void Remove(BrowserPushSubscription subscription)
    {
        lock (_gate)
        {
            var path = GetPath(subscription.Endpoint);
            if (Read(path)?.Version == subscription.Version)
                File.Delete(path);
        }
    }

    private string GetPath(string endpoint)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));
        return Path.Combine(_directory, hash + ".subscription");
    }

    private BrowserPushSubscription? Read(string path) => File.Exists(path)
        ? JsonSerializer.Deserialize<BrowserPushSubscription>(Unprotect(path))
        : null;

    private byte[] Unprotect(string path)
    {
        var encrypted = File.ReadAllBytes(path);
        try { return _protector.Unprotect(encrypted); }
        catch (CryptographicException currentError)
        {
            // Before the shared ISUP key ring was introduced, ASP.NET Core used its default local key ring.
            var oldRing = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ASP.NET", "DataProtection-Keys");
            if (!Directory.Exists(oldRing)) throw;
            var roots = new List<string> { _contentRoot };
            var trimmedRoot = Path.TrimEndingDirectorySeparator(_contentRoot);
            // Preserve discriminators from before the source tree moved into src/.
            var sourceParent = Path.GetDirectoryName(trimmedRoot);
            if (Path.GetFileName(trimmedRoot).Equals("NhatTanHRM.Web", StringComparison.OrdinalIgnoreCase) &&
                sourceParent is not null && Path.GetFileName(sourceParent).Equals("src", StringComparison.OrdinalIgnoreCase))
            {
                trimmedRoot = Path.Combine(Path.GetDirectoryName(sourceParent)!, "NhatTanHRM");
                roots.Add(trimmedRoot);
            }
            // Subscriptions written before the shared key ring used the original project folder as their discriminator.
            if (Path.GetFileName(trimmedRoot).Equals("NhatTanHRM", StringComparison.OrdinalIgnoreCase))
            {
                roots.Add(Path.Combine(Path.GetDirectoryName(trimmedRoot)!, "QuanLyNhanSu"));
                roots.Add(string.Join(Path.DirectorySeparatorChar, trimmedRoot.Split(Path.DirectorySeparatorChar)
                    .Select(part => part.Equals("NhatTanHRM", StringComparison.OrdinalIgnoreCase) ? "QuanLyNhanSu" : part)));
            }
            foreach (var discriminator in roots.SelectMany(root => new[] { root,
                         Path.TrimEndingDirectorySeparator(root),
                         Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar })
                         .Append("").Distinct(StringComparer.Ordinal))
            {
                try
                {
                    var provider = DataProtectionProvider.Create(new DirectoryInfo(oldRing), configuration =>
                    {
                        if (discriminator.Length != 0) configuration.SetApplicationName(discriminator);
                    });
                    var value = provider.CreateProtector("BrowserPush.v1").Unprotect(encrypted);
                    Write(path, value);
                    return value;
                }
                catch (CryptographicException) { }
            }
            throw new CryptographicException($"Không thể khôi phục dữ liệu Browser Push từ key ring cũ: {path}", currentError);
        }
    }

    private void Write(string path, byte[] value)
    {
        Directory.CreateDirectory(_directory);
        var temporaryPath = path + ".tmp";
        File.WriteAllBytes(temporaryPath, _protector.Protect(value));
        File.Move(temporaryPath, path, overwrite: true);
    }
}

public sealed record BrowserPushSubscription(string Endpoint, string UserId, Guid Version, long? LastNotificationId,
    string? P256dh = null, string? Auth = null);
