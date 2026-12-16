using System.Collections.Frozen;
using System.Text.Json;

namespace NhatTanHRM.Services;

// Village codes are source identifiers, not assumed to be official national codes.
public sealed record AdministrativeVillage(string Code, string WardCode, string Name, string AdministrativeType,
    string SourceUrl, bool Verified)
{
    public string FullName => Name;
}
public sealed record VillageMapping(string OldWardCode, string OldVillageCode, string NewWardCode, string NewVillageCode,
    AddressMappingType MappingType, bool Complete, bool Verified, string LegalReference, DateOnly EffectiveDate, string SourceUrl);
public sealed record VillageDataMetadata(string Version, DateOnly UpdatedAt, IReadOnlyList<AddressDataSource> Sources,
    IReadOnlyDictionary<string, int> Counts, bool InternalReusePermitted, string PermissionReference, string CompletenessNote);

public sealed partial class AdministrativeAddressService
{
    private FrozenDictionary<(string Ward, string Code), AdministrativeVillage> oldVillages = FrozenDictionary<(string, string), AdministrativeVillage>.Empty;
    private FrozenDictionary<(string Ward, string Code), AdministrativeVillage> newVillages = FrozenDictionary<(string, string), AdministrativeVillage>.Empty;
    private FrozenDictionary<string, IReadOnlyList<AdministrativeVillage>> oldVillagesByWard = FrozenDictionary<string, IReadOnlyList<AdministrativeVillage>>.Empty;
    private FrozenDictionary<string, IReadOnlyList<AdministrativeVillage>> newVillagesByWard = FrozenDictionary<string, IReadOnlyList<AdministrativeVillage>>.Empty;
    private FrozenDictionary<(string Ward, string Code), IReadOnlyList<VillageMapping>> villageMappings = FrozenDictionary<(string, string), IReadOnlyList<VillageMapping>>.Empty;
    public bool VillageCatalogAvailable { get; private set; }
    public bool VillageConversionAvailable { get; private set; }
    public string? VillageVersion { get; private set; }
    public int OldVillageCount => oldVillages.Count;
    public int NewVillageCount => newVillages.Count;
    public int VillageMappingCount => villageMappings.Values.Sum(x => x.Count);
    public int OldWardsWithVillages => oldVillagesByWard.Count;
    public int NewWardsWithVillages => newVillagesByWard.Count;

    private void LoadVillages(string directory, ILogger<AdministrativeAddressService> logger)
    {
        // An absent approved dataset is an explicit manual-only mode, never a fabricated empty catalog.
        if (!File.Exists(Path.Combine(directory, "villages-metadata.json"))) return;
        T Read<T>(string name)
        {
            using var stream = File.OpenRead(Path.Combine(directory, name + ".json"));
            return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new InvalidDataException("JSON thôn rỗng: " + name);
        }
        VillageDataMetadata metadata;
        try
        {
            if (!ConversionAvailable) throw new InvalidDataException("Cần danh mục xã cũ và mới hợp lệ.");
            metadata = Read<VillageDataMetadata>("villages-metadata");
            if (string.IsNullOrWhiteSpace(metadata.Version) || metadata.UpdatedAt == default || !metadata.InternalReusePermitted ||
                string.IsNullOrWhiteSpace(metadata.PermissionReference) || string.IsNullOrWhiteSpace(metadata.CompletenessNote) ||
                metadata.Sources.Count == 0 || metadata.Sources.Any(x => string.IsNullOrWhiteSpace(x.License) || !PublicUrl(x.Url)))
                throw new InvalidDataException("Thiếu phiên bản, nguồn hoặc xác nhận quyền sử dụng dữ liệu thôn.");
            var old = Read<AdministrativeVillage[]>("old-villages");
            var current = Read<AdministrativeVillage[]>("new-villages");
            bool Valid(AdministrativeVillage v, bool legacy) => v.Code.Length is > 0 and <= 64 &&
                !v.Code.Any(char.IsControl) && v.Name.Length is > 0 and <= 150 && !string.IsNullOrWhiteSpace(v.Name) &&
                !string.IsNullOrWhiteSpace(v.AdministrativeType) && PublicUrl(v.SourceUrl) && Ward(v.WardCode, legacy) is not null;
            if (metadata.Counts.GetValueOrDefault("old-villages") != old.Length || metadata.Counts.GetValueOrDefault("new-villages") != current.Length ||
                old.Length == 0 || current.Length == 0 || old.Any(x => !Valid(x, true)) || current.Any(x => !Valid(x, false)))
                throw new InvalidDataException("Danh mục thôn hoặc quan hệ thôn–xã không hợp lệ.");
            var oldIndex = old.ToFrozenDictionary(x => (x.WardCode, x.Code));
            var newIndex = current.ToFrozenDictionary(x => (x.WardCode, x.Code));
            static FrozenDictionary<string, IReadOnlyList<AdministrativeVillage>> GroupVillages(AdministrativeVillage[] rows) =>
                rows.GroupBy(x => x.WardCode).ToFrozenDictionary(x => x.Key,
                    x => (IReadOnlyList<AdministrativeVillage>)Array.AsReadOnly(x.OrderBy(v => Normalize(v.Name), StringComparer.Ordinal).ThenBy(v => v.Code, StringComparer.Ordinal).ToArray()), StringComparer.Ordinal);
            oldVillages = oldIndex; newVillages = newIndex;
            oldVillagesByWard = GroupVillages(old); newVillagesByWard = GroupVillages(current);
            VillageVersion = metadata.Version; VillageCatalogAvailable = true;
        }
        catch (Exception e) when (IsDataError(e))
        { logger.LogError(e, "Danh mục thôn không hợp lệ; chỉ cho nhập thủ công, không ảnh hưởng chuyển đổi cấp xã."); return; }
        try
        {
            if (!File.Exists(Path.Combine(directory, "village-mapping.json")) && metadata.Counts.GetValueOrDefault("village-mapping") == 0) return;
            var rows = Read<VillageMapping[]>("village-mapping");
            if (metadata.Counts.GetValueOrDefault("village-mapping") != rows.Length ||
                rows.Select(x => (x.OldWardCode, x.OldVillageCode, x.NewWardCode, x.NewVillageCode)).Distinct().Count() != rows.Length ||
                rows.Any(x => !oldVillages.ContainsKey((x.OldWardCode, x.OldVillageCode)) || !newVillages.ContainsKey((x.NewWardCode, x.NewVillageCode)) ||
                    !Enum.IsDefined(x.MappingType) || x.EffectiveDate == default || string.IsNullOrWhiteSpace(x.LegalReference) || !PublicUrl(x.SourceUrl) ||
                    !(mappings.GetValueOrDefault(x.OldWardCode) ?? []).Any(w => w.NewWardCode == x.NewWardCode)))
                throw new InvalidDataException("Ánh xạ thôn trùng hoặc không khớp mã thôn/xã và nguồn đối chiếu.");
            villageMappings = rows.GroupBy(x => (x.OldWardCode, x.OldVillageCode)).ToFrozenDictionary(x => x.Key,
                x => (IReadOnlyList<VillageMapping>)Array.AsReadOnly(x.ToArray()));
            VillageConversionAvailable = true;
        }
        catch (Exception e) when (IsDataError(e))
        { logger.LogError(e, "Ánh xạ thôn không hợp lệ; vô hiệu hóa chuyển đổi theo thôn."); }
    }
    private static bool PublicUrl(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == "https" && string.IsNullOrEmpty(parsed.UserInfo);
    public AdministrativeVillage? Village(string? ward, string? code, bool old = false) => ward is null || code is null ? null :
        (old ? oldVillages : newVillages).GetValueOrDefault((ward, code));
    public IReadOnlyList<AdministrativeVillage> Villages(string? ward, bool old = false) => ward is null ? [] :
        (old ? oldVillagesByWard : newVillagesByWard).GetValueOrDefault(ward) ?? [];
    public static IEnumerable<AdministrativeVillage> SearchVillages(IEnumerable<AdministrativeVillage> rows, string? query)
    {
        var term = Normalize(query?.Trim());
        return term.Length == 0 ? rows : rows.Where(x => Normalize(x.Name + " " + x.Code).Contains(term, StringComparison.Ordinal));
    }
    private AddressConversion ConvertVillage(string province, string district, string ward, string village)
    {
        if (Village(ward, village, true) is not { } origin)
            return new("InvalidVillage", false, "Thôn cũ không thuộc xã đã chọn. Không suy đoán theo tên thôn.", []);
        var fallback = Convert(province, district, ward);
        var rows = villageMappings.GetValueOrDefault((ward, village)) ?? [];
        if (!VillageConversionAvailable || rows.Count == 0)
            return fallback with { CanAutoFill = false, Status = "VillageMissing", Message = "Chưa có ánh xạ thôn được xác minh. Vui lòng xác minh và chọn địa chỉ mới thủ công." };
        var candidates = rows.Select(x => {
            var w = wards[x.NewWardCode];
            return new AddressCandidate(provinces[w.ProvinceCode!], w,
                mappings[ward].Single(m => m.NewWardCode == x.NewWardCode), newVillages[(x.NewWardCode, x.NewVillageCode)], x);
        }).ToArray();
        // Every edge must be explicitly verified and complete. A single surviving partial edge is never enough.
        var auto = candidates.Length == 1 && origin.Verified && candidates[0].Village!.Verified && rows[0].Verified && rows[0].Complete &&
            rows[0].MappingType is AddressMappingType.Unchanged or AddressMappingType.Renamed or AddressMappingType.FullMerger &&
            candidates[0].Mapping.MappingType != AddressMappingType.Incomplete;
        return new(auto ? "VillageUnique" : "VillageReview", auto,
            auto ? "Đã xác định xã và thôn mới bằng ánh xạ thôn được xác minh. Vui lòng xác nhận trước khi lưu." :
                "Ánh xạ thôn có nhiều kết quả, chưa đầy đủ hoặc chưa xác minh. Cần chọn và xác minh thủ công.", Array.AsReadOnly(candidates));
    }
}
