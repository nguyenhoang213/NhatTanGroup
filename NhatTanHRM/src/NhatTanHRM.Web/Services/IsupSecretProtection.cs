using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;

namespace NhatTanHRM.Services;

public static class IsupSecretProtection
{
    public const string Purpose = "AttendanceIsupKeys.v1";

    public static void AddSharedKeyRing(IServiceCollection services, IConfiguration? configuration = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            var keyDirectory = configuration?["Isup:KeyProtection:Directory"];
            var certificatePath = configuration?["Isup:KeyProtection:CertificatePath"];
            if (string.IsNullOrWhiteSpace(keyDirectory) || !Path.IsPathFullyQualified(keyDirectory) ||
                string.IsNullOrWhiteSpace(certificatePath) || !Path.IsPathFullyQualified(certificatePath))
                throw new InvalidOperationException("Linux cần cấu hình đường dẫn tuyệt đối Isup:KeyProtection:Directory và CertificatePath. Không dùng kho khóa DPAPI Windows.");
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(certificatePath,
                configuration?["Isup:KeyProtection:CertificatePassword"], X509KeyStorageFlags.EphemeralKeySet);
            if (!certificate.HasPrivateKey)
                throw new InvalidOperationException("Chứng thư bảo vệ kho khóa ISUP cần có khóa riêng.");
            Directory.CreateDirectory(keyDirectory);
            File.SetUnixFileMode(keyDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            services.AddDataProtection().SetApplicationName("QuanLyNhanSu.ISUP")
                .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
                .ProtectKeysWithCertificate(certificate);
            return;
        }

        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuanLyNhanSu", "IsupKeys");
        Directory.CreateDirectory(directory);
        services.AddDataProtection()
            .SetApplicationName("QuanLyNhanSu.ISUP")
            .PersistKeysToFileSystem(new DirectoryInfo(directory))
            .ProtectKeysWithDpapi();
    }
}
