using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NhatTanHRM.Models;
using NhatTanHRM.Data;
using Microsoft.EntityFrameworkCore;

namespace NhatTanHRM.Services;

public sealed class WorkRequestAttachmentService
{
    public sealed record StorageAudit(IReadOnlyList<string> OrphanFiles, IReadOnlyList<string> MissingFiles);
    public const int MaxFiles = 5;

    public const long MaxFileSize =
        5 * 1024 * 1024;

    public const long MaxTotalSize =
        MaxFiles * MaxFileSize;

    private readonly string _root;
    private readonly string _legacyRoot;

    private readonly ILogger<
        WorkRequestAttachmentService> _logger;

    public WorkRequestAttachmentService(
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<WorkRequestAttachmentService> logger)
    {
        _logger = logger;

        var configuredPath = configuration[
            "WorkRequests:AttachmentStoragePath"];

        _root = Path.GetFullPath(
            string.IsNullOrWhiteSpace(configuredPath)
                ? Path.Combine(
                    environment.ContentRootPath,
                    "App_Data",
                    "WorkRequestAttachments")
                : Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(
                        environment.ContentRootPath,
                        configuredPath));
        var legacyPath = configuration["AttendanceExplanation:StoragePath"];
        _legacyRoot = Path.GetFullPath(string.IsNullOrWhiteSpace(legacyPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "AttendanceExplanations")
            : Path.IsPathRooted(legacyPath) ? legacyPath
            : Path.Combine(environment.ContentRootPath, legacyPath));

        // Không cho phép lưu trong wwwroot.

        var webRoot = Path.GetFullPath(
            environment.WebRootPath ??
            Path.Combine(
                environment.ContentRootPath,
                "wwwroot"));

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (new[] { _root, _legacyRoot }.Any(root => root.Equals(webRoot, comparison) ||
            root.StartsWith(Path.TrimEndingDirectorySeparator(webRoot)
                + Path.DirectorySeparatorChar, comparison)))
        {
            throw new InvalidOperationException(
                "Không được lưu minh chứng trong wwwroot.");
        }
    }

    // =========================================
    // KIỂM TRA VÀ LƯU DANH SÁCH FILE
    // =========================================

    public async Task<List<WorkRequestAttachment>>
        SaveAsync(
            IReadOnlyCollection<IFormFile>? files,
            string userId,
            CancellationToken ct = default)
    {
        var result =
            new List<WorkRequestAttachment>();

        if (files is null || files.Count == 0)
            return result;

        if (files.Count > MaxFiles)
            throw new ArgumentException(
                $"Chỉ được đính kèm tối đa {MaxFiles} file.");

        if (files.Any(file =>
                file.Length <= 0 ||
                file.Length > MaxFileSize))
            throw new ArgumentException(
                "Mỗi file phải có dung lượng từ 1 byte đến 5 MB.");

        if (files.Sum(file => file.Length) > MaxTotalSize)
            throw new ArgumentException(
                "Tổng dung lượng không được vượt quá 25 MB.");

        try
        {
            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();

                var attachment = await SaveFileAsync(
                    file, userId, ct);

                result.Add(attachment);
            }

            return result;
        }
        catch
        {
            // Xóa các file đã lưu nếu một file bị lỗi.

            DeleteFiles(result);

            throw;
        }
    }

    // =========================================
    // LƯU TỪNG FILE
    // =========================================

    private async Task<WorkRequestAttachment>
        SaveFileAsync(
            IFormFile file,
            string userId,
            CancellationToken ct)
    {
        var originalName = Path.GetFileName(
            file.FileName.Replace('\\', '/'));

        originalName = new string(
            originalName
                .Where(character =>
                    !char.IsControl(character))
                .ToArray());

        if (string.IsNullOrWhiteSpace(originalName) ||
            originalName.Length > 255)
            throw new ArgumentException(
                "Tên file không hợp lệ.");

        var extension = Path
            .GetExtension(originalName)
            .ToLowerInvariant();

        var contentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".jpg" => "image/jpeg",
            ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => throw new ArgumentException(
                $"File {originalName} không được hỗ trợ.")
        };

        using var input = file.OpenReadStream();

        // Kiểm tra chữ ký định dạng file.

        var header = new byte[12];

        var read = await input.ReadAtLeastAsync(
            header,
            header.Length,
            throwOnEndOfStream: false,
            cancellationToken: ct);

        if (!IsValidSignature(
                extension, header, read))
            throw new ArgumentException(
                $"Nội dung file {originalName} không hợp lệ.");

        var now = DateTimeOffset.UtcNow;

        var storagePath =
            $"{now:yyyy}/{now:MM}/" +
            $"{Guid.NewGuid():N}{extension}";

        var fullPath = ResolvePath(storagePath);

        Directory.CreateDirectory(
            Path.GetDirectoryName(fullPath)!);

        try
        {
            long total = read;

            await using (var output = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true))
            {
                await output.WriteAsync(
                    header.AsMemory(0, read), ct);

                var buffer = new byte[81920];

                int count;

                while ((count = await input.ReadAsync(
                    buffer.AsMemory(), ct)) > 0)
                {
                    total += count;

                    if (total > MaxFileSize)
                        throw new ArgumentException(
                            "File vượt quá dung lượng 5 MB.");

                    await output.WriteAsync(
                        buffer.AsMemory(0, count), ct);
                }

                await output.FlushAsync(ct);
            }

            if (total != file.Length)
                throw new ArgumentException(
                    "Dung lượng file không khớp.");

            return new WorkRequestAttachment
            {
                FileName = originalName,
                StoragePath = storagePath,
                ContentType = contentType,
                FileSize = total,
                UploadedByUserId = userId,
                CreatedAt = now
            };
        }
        catch
        {
            TryDelete(storagePath);

            throw;
        }
    }

    // =========================================
    // KIỂM TRA ĐỊNH DẠNG THỰC TẾ
    // =========================================

    private static bool IsValidSignature(
        string extension,
        byte[] header,
        int length)
    {
        var bytes = header.AsSpan(0, length);

        return extension switch
        {
            ".pdf" =>
                bytes.StartsWith("%PDF-"u8),

            ".jpg" or ".jpeg" =>
                length >= 3 &&
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF,

            ".png" =>
                length >= 8 &&
                bytes.StartsWith(
                    new byte[]
                    {
                        0x89, 0x50, 0x4E, 0x47,
                        0x0D, 0x0A, 0x1A, 0x0A
                    }),

            ".webp" =>
                length >= 12 &&
                bytes[..4].SequenceEqual("RIFF"u8) &&
                bytes.Slice(8, 4)
                    .SequenceEqual("WEBP"u8),

            _ => false
        };
    }

    // =========================================
    // KIỂM TRA ĐƯỜNG DẪN AN TOÀN
    // =========================================

    private string ResolvePath(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath) ||
            Path.IsPathRooted(storagePath))
            throw new ArgumentException(
                "Đường dẫn lưu trữ không hợp lệ.");

        var legacy = storagePath.StartsWith("legacy/", StringComparison.Ordinal);
        var root = legacy ? _legacyRoot : _root;
        var relative = legacy ? storagePath[7..] : storagePath;
        if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\'))
            throw new ArgumentException("Đường dẫn lưu trữ không hợp lệ.");
        var normalized = relative
            .Replace('/', Path.DirectorySeparatorChar);

        var fullPath = Path.GetFullPath(
            Path.Combine(root, normalized));

        var rootPrefix =
            Path.TrimEndingDirectorySeparator(root)
            + Path.DirectorySeparatorChar;

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!fullPath.StartsWith(
                rootPrefix, comparison))
            throw new InvalidOperationException(
                "Đường dẫn nằm ngoài thư mục lưu trữ.");

        return fullPath;
    }

    // =========================================
    // MỞ FILE ĐỂ XEM HOẶC TẢI XUỐNG
    // =========================================

    public Stream? OpenRead(string storagePath)
    {
        var fullPath = ResolvePath(storagePath);

        try
        {
            return new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                81920,
                useAsync: true);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    public async Task<StorageAudit> AuditAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var recorded = await db.WorkRequestAttachments.AsNoTracking()
            .Select(row => row.StoragePath).ToListAsync(ct);
        var missing = recorded.Where(path =>
        {
            try { return !File.Exists(ResolvePath(path)); }
            catch (ArgumentException) { return true; }
            catch (InvalidOperationException) { return true; }
        }).ToArray();
        var known = recorded.Where(path => !path.StartsWith("legacy/", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        var orphans = Directory.Exists(_root)
            ? Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(_root, path).Replace('\\', '/'))
                .Where(path => !known.Contains(path)).ToArray()
            : [];
        return new StorageAudit(orphans, missing);
    }

    // =========================================
    // DỌN FILE KHI LƯU DATABASE THẤT BẠI
    // =========================================

    public void DeleteFiles(
        IEnumerable<WorkRequestAttachment> files)
    {
        foreach (var file in files)
        {
            if (!file.StoragePath.StartsWith("legacy/", StringComparison.Ordinal))
                TryDelete(file.StoragePath);
        }
    }

    private void TryDelete(string storagePath)
    {
        try
        {
            var fullPath = ResolvePath(storagePath);

            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch (Exception error)
        {
            _logger.LogError(
                error,
                "Không thể xóa minh chứng {StoragePath}",
                storagePath);
        }
    }
}
