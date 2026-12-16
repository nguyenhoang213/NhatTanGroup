using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NhatTanHRM.Services;

public enum AddressMappingType { Unchanged, Renamed, FullMerger, PartialMerger, Split, Incomplete }
public sealed record AdministrativeUnit(string Code, string Name, string FullName, string AdministrativeType,
    string? ProvinceCode = null, string? DistrictCode = null)
{
    [JsonIgnore] public string SearchKey { get; } = AdministrativeAddressService.Normalize(Name + " " + FullName + " " + Code);
}
public sealed record AddressMapping(string OldProvinceCode, string OldDistrictCode, string OldWardCode,
    string NewProvinceCode, string NewWardCode, AddressMappingType MappingType, string LegalReference, DateOnly EffectiveDate, string? Note);
public sealed record AddressDataSource(string Name, string Url, string License);
public sealed record AddressMetadata(string Version, DateOnly UpdatedAt, DateOnly EffectiveDate,
    IReadOnlyList<AddressDataSource> Sources, IReadOnlyDictionary<string, int> Counts, string CompletenessNote, DateOnly? CurrentAsOf = null);
public sealed record AddressCandidate(AdministrativeUnit Province, AdministrativeUnit Ward, AddressMapping Mapping, AdministrativeVillage? Village = null, VillageMapping? VillageMapping = null);
public sealed record AddressConversion(string Status, bool CanAutoFill, string Message, IReadOnlyList<AddressCandidate> Candidates);

/// <summary>Immutable process-wide public catalogs. No DbContext or network dependencies.</summary>
public sealed partial class AdministrativeAddressService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private FrozenDictionary<string, AdministrativeUnit> provinces = FrozenDictionary<string, AdministrativeUnit>.Empty;
    private FrozenDictionary<string, AdministrativeUnit> wards = FrozenDictionary<string, AdministrativeUnit>.Empty;
    private FrozenDictionary<string, AdministrativeUnit> oldProvinces = FrozenDictionary<string, AdministrativeUnit>.Empty;
    private FrozenDictionary<string, AdministrativeUnit> districts = FrozenDictionary<string, AdministrativeUnit>.Empty;
    private FrozenDictionary<string, AdministrativeUnit> oldWards = FrozenDictionary<string, AdministrativeUnit>.Empty;
    private FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>> wardsByProvince = FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>>.Empty;
    private FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>> districtsByProvince = FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>>.Empty;
    private FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>> wardsByDistrict = FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>>.Empty;
    private FrozenDictionary<string, IReadOnlyList<AddressMapping>> mappings = FrozenDictionary<string, IReadOnlyList<AddressMapping>>.Empty;
    public AddressMetadata? Metadata { get; }
    public string Version => (Metadata?.Version ?? "unavailable") + (VillageVersion is null ? "" : "+villages:" + VillageVersion);
    public bool NewCatalogAvailable { get; }
    public bool ConversionAvailable { get; }
    public double InitializationMilliseconds { get; }
    public long InitializationAllocatedBytes { get; }
    public IReadOnlyList<AdministrativeUnit> Provinces { get; } = [];
    public IReadOnlyList<AdministrativeUnit> OldProvinces { get; } = [];

    public AdministrativeAddressService(IWebHostEnvironment environment, ILogger<AdministrativeAddressService> logger)
        : this(Path.Combine(environment.ContentRootPath, "Data", "AdministrativeAddress"), logger) { }

    // Explicit directory overload for offline validation and failure-mode tests.
    public AdministrativeAddressService(string directory, ILogger<AdministrativeAddressService> logger)
    {
        var timer = Stopwatch.StartNew();
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        T Read<T>(string file)
        {
            using var stream = File.OpenRead(Path.Combine(directory, file + ".json"));
            return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new InvalidDataException("JSON rỗng: " + file);
        }
        FrozenDictionary<string, AdministrativeUnit> Catalog(string file, int width)
        {
            var rows = Read<AdministrativeUnit[]>(file);
            if (Metadata?.Counts.GetValueOrDefault(file) != rows.Length || rows.Length == 0 ||
                rows.Any(x => x.Code.Length != width || !x.Code.All(char.IsAsciiDigit) || string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.FullName)))
                throw new InvalidDataException("Danh mục không hợp lệ: " + file);
            return rows.ToFrozenDictionary(x => x.Code, StringComparer.Ordinal);
        }
        try
        {
            Metadata = Read<AddressMetadata>("metadata");
            Metadata = Metadata with { Counts = Metadata.Counts.ToFrozenDictionary(StringComparer.Ordinal), Sources = Array.AsReadOnly(Metadata.Sources.ToArray()) };
            if (string.IsNullOrWhiteSpace(Metadata.Version) || Metadata.Sources.Count == 0 || Metadata.EffectiveDate == default)
                throw new InvalidDataException("Thiếu phiên bản hoặc nguồn dữ liệu địa giới.");
            var p = Catalog("new-provinces", 2); var w = Catalog("new-wards", 5);
            if (w.Values.Any(x => x.ProvinceCode is null || !p.ContainsKey(x.ProvinceCode)))
                throw new InvalidDataException("Xã mới không thuộc tỉnh hợp lệ.");
            provinces = p; wards = w; Provinces = Sorted(p.Values);
            wardsByProvince = Group(w.Values, x => x.ProvinceCode!);
            NewCatalogAvailable = true;
        }
        catch (Exception e) when (IsDataError(e))
        { logger.LogError(e, "Danh mục hành chính mới không hợp lệ. Không nhận địa chỉ mới; vẫn hiển thị bản chụp đã lưu."); }
        if (NewCatalogAvailable) try
        {
            var op = Catalog("old-provinces", 2); var d = Catalog("old-districts", 3); var ow = Catalog("old-wards", 5);
            if (d.Values.Any(x => x.ProvinceCode is null || !op.ContainsKey(x.ProvinceCode)) || ow.Values.Any(x =>
                x.DistrictCode is null || !d.TryGetValue(x.DistrictCode, out var parent) || parent.ProvinceCode != x.ProvinceCode))
                throw new InvalidDataException("Quan hệ tỉnh/huyện/xã cũ không hợp lệ.");
            var map = Read<AddressMapping[]>("address-mapping");
            if (Metadata!.Counts.GetValueOrDefault("address-mapping") != map.Length ||
                map.Select(x => (x.OldWardCode, x.NewWardCode)).Distinct().Count() != map.Length || map.Any(x =>
                !ow.TryGetValue(x.OldWardCode, out var from) || from.ProvinceCode != x.OldProvinceCode || from.DistrictCode != x.OldDistrictCode ||
                !wards.TryGetValue(x.NewWardCode, out var to) || to.ProvinceCode != x.NewProvinceCode || !Enum.IsDefined(x.MappingType) ||
                string.IsNullOrWhiteSpace(x.LegalReference) || x.EffectiveDate == default))
                throw new InvalidDataException("Ánh xạ không hợp lệ hoặc trùng.");
            oldProvinces = op; districts = d; oldWards = ow; OldProvinces = Sorted(op.Values);
            districtsByProvince = Group(d.Values, x => x.ProvinceCode!); wardsByDistrict = Group(ow.Values, x => x.DistrictCode!);
            mappings = map.GroupBy(x => x.OldWardCode).ToFrozenDictionary(x => x.Key,
                x => (IReadOnlyList<AddressMapping>)Array.AsReadOnly(x.ToArray()), StringComparer.Ordinal);
            ConversionAvailable = true;
            var missing = ow.Keys.Count(x => !mappings.ContainsKey(x));
            if (missing > 0) logger.LogWarning("Thiếu ánh xạ {Count} mã xã cũ; yêu cầu chọn địa chỉ mới thủ công.", missing);
        }
        catch (Exception e) when (IsDataError(e))
        { logger.LogError(e, "Vô hiệu hóa chuyển đổi địa chỉ cũ vì lỗi dữ liệu. Danh mục mới vẫn dùng độc lập."); }
        LoadVillages(directory, logger);
        InitializationMilliseconds = timer.Elapsed.TotalMilliseconds;
        InitializationAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        logger.LogInformation("Địa giới {Version}: mới {New}, chuyển đổi {Conversion}, khởi tạo {Ms:F2} ms, cấp phát {Bytes} bytes.",
            Version, NewCatalogAvailable, ConversionAvailable, InitializationMilliseconds, InitializationAllocatedBytes);
    }
    private static bool IsDataError(Exception e) => e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidDataException or NullReferenceException;
    private static IReadOnlyList<AdministrativeUnit> Sorted(IEnumerable<AdministrativeUnit> units) => Array.AsReadOnly(units.OrderBy(x => x.FullName, StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), false)).ToArray());
    private static FrozenDictionary<string, IReadOnlyList<AdministrativeUnit>> Group(IEnumerable<AdministrativeUnit> rows, Func<AdministrativeUnit, string> key) =>
        rows.GroupBy(key).ToFrozenDictionary(x => x.Key, x => Sorted(x), StringComparer.Ordinal);
    public AdministrativeUnit? Province(string? code, bool old = false) => code is null ? null : (old ? oldProvinces : provinces).GetValueOrDefault(code);
    public AdministrativeUnit? Ward(string? code, bool old = false) => code is null ? null : (old ? oldWards : wards).GetValueOrDefault(code);
    public AdministrativeUnit? District(string? code) => code is null ? null : districts.GetValueOrDefault(code);
    public IReadOnlyList<AdministrativeUnit> Wards(string? province) => province is null ? [] : wardsByProvince.GetValueOrDefault(province) ?? [];
    public IReadOnlyList<AdministrativeUnit> Districts(string? province) => province is null ? [] : districtsByProvince.GetValueOrDefault(province) ?? [];
    public IReadOnlyList<AdministrativeUnit> OldWards(string? district) => district is null ? [] : wardsByDistrict.GetValueOrDefault(district) ?? [];
    public bool ValidNew(string? province, string? ward) => NewCatalogAvailable && Province(province) is not null && Ward(ward)?.ProvinceCode == province;
    public bool ValidOld(string? province, string? district, string? ward) => ConversionAvailable && Province(province, true) is not null &&
        District(district)?.ProvinceCode == province && Ward(ward, true) is { } w && w.DistrictCode == district && w.ProvinceCode == province;
    public AddressConversion Convert(string? province, string? district, string? ward, string? village = null)
    {
        if (!ConversionAvailable) return new("Unavailable", false, "Chức năng chuyển đổi tạm không khả dụng. Vui lòng chọn địa chỉ mới.", []);
        if (!ValidOld(province, district, ward)) return new("Invalid", false, "Quan hệ tỉnh, huyện, xã cũ không hợp lệ.", []);
        if (!string.IsNullOrEmpty(village)) return ConvertVillage(province!, district!, ward!, village);
        var candidates = (mappings.GetValueOrDefault(ward!) ?? []).Select(x => new AddressCandidate(provinces[x.NewProvinceCode], wards[x.NewWardCode], x)).ToArray();
        if (candidates.Length == 0) return new("Missing", false, "Chưa xác định được địa chỉ mới; vui lòng chọn thủ công.", []);
        var auto = candidates.Length == 1 && candidates[0].Mapping.MappingType is AddressMappingType.Unchanged or AddressMappingType.Renamed or AddressMappingType.FullMerger;
        return new(auto ? "Unique" : "Review", auto, auto ? "Đã tìm thấy địa chỉ mới. Vui lòng xác nhận trước khi lưu." : "Ánh xạ chia tách, một phần hoặc chưa đầy đủ. Cần xác minh và chọn địa chỉ mới.", Array.AsReadOnly(candidates));
    }
    public static string Format(params string?[] parts) => string.Join(", ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));
    public static string Normalize(string? value)
    {
        var text = new StringBuilder();
        foreach (var c in (value ?? "").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) text.Append(c is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(c));
        return text.ToString().Normalize(NormalizationForm.FormC);
    }
    public static IEnumerable<AdministrativeUnit> Search(IEnumerable<AdministrativeUnit> units, string? term)
    {
        var key = Normalize(term?.Trim());
        return key.Length == 0 ? units : units.Where(x => x.SearchKey.Contains(key, StringComparison.Ordinal));
    }
}
