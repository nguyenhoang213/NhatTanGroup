using System.Globalization;
using System.Text;
using System.Text.Json;
using NhatTanHRM.Models.AuthorizationV2;

internal sealed record AccountRow(int EmployeeId, string EmployeeCode, string Name, string Login, string Role, DataScopeV2 Scope);
internal static class AccountPlan
{
    private const string Directors = "Ban giám đốc", Hr = "Hành chính nhân sự", Accounting = "Kế toán",
        Control = "Kiểm soát nội bộ", Manager = "Quản lý cơ sở", Employee = "Nhân viên";
    public static readonly AccountRow[] Rows = LoadRows();
    private static AccountRow[] LoadRows()
    {
        var path = Environment.GetEnvironmentVariable("HRM_ACCOUNT_PLAN");
        return string.IsNullOrWhiteSpace(path) ? DefaultRows :
            JsonSerializer.Deserialize<AccountRow[]>(File.ReadAllText(path)) ?? throw new InvalidOperationException("Missing account plan.");
    }
    private static AccountRow[] DefaultRows => [
        new(1022,"NV000002","Nguyễn Vũ Thực","thucnv",Directors,DataScopeV2.All),
        new(1023,"NV000003","Hà Ngọc Linh","linhhn",Directors,DataScopeV2.All),
        new(1020,"NV000004","Hà Ngọc Ánh","anhhn",Directors,DataScopeV2.All),
        new(1024,"NV000005","Đỗ Ngọc Anh","anhdn",Accounting,DataScopeV2.All),
        new(1025,"NV000006","Nguyễn Thị Liên","liennt",Accounting,DataScopeV2.All),
        new(1026,"NV000007","Nguyễn Thị Ngân","ngannt",Control,DataScopeV2.All),
        new(1021,"NV000008","Nguyễn Vũ Long","longnv",Directors,DataScopeV2.All),
        new(1027,"NV000009","Phan Thị Thanh Huyền","huyenpt",Hr,DataScopeV2.All),
        new(1028,"NV000010","Hoàng Nguyệt Minh","minhhn",Accounting,DataScopeV2.All),
        new(1029,"NV000011","Hoàng Thu Thảo","thaoht",Employee,DataScopeV2.Self),
        new(1031,"NV000013","Trịnh Đức Triển","trientd",Manager,DataScopeV2.All),
        new(1033,"NV000015","Phạm Thuỳ Linh","linhpt",Hr,DataScopeV2.All),
        new(1034,"NV000016","Bùi Thị Thuỳ Dung","dungbt",Accounting,DataScopeV2.All),
        new(1035,"NV000017","Đàm Văn Long","longdv",Control,DataScopeV2.All),
        new(1036,"NV000018","Nguyễn Văn Tú","tunv",Employee,DataScopeV2.Self),
        new(1037,"NV000019","Lê Trung Hiếu","hieult",Control,DataScopeV2.All),
        new(1038,"NV000020","Vương Thị Toan","toanvt",Accounting,DataScopeV2.All),
        new(1039,"NV000021","Phạm Thị Thu Trang","trangpt",Accounting,DataScopeV2.All),
        new(1040,"NV000022","Nguyễn Mạnh Cường","cuongnm",Hr,DataScopeV2.All),
        new(1041,"NV000023","Nguyễn Mai Phương","phuongnm",Accounting,DataScopeV2.All),
        new(1042,"NV000024","Nguyễn Thị Thu Trang","trangnt",Hr,DataScopeV2.All),
        new(1043,"NV000025","Phạm Huy Thắng","thangph",Employee,DataScopeV2.Self),
        new(1044,"NV000026","Trịnh Minh Tâm","tamtm",Employee,DataScopeV2.Self),
        new(1045,"NV000027","Đặng Thế Được","duocdt",Employee,DataScopeV2.Self),
        new(1046,"NV000028","Hà Quang Huy","huyhq",Employee,DataScopeV2.Self),
        new(1047,"NV000029","Lê Duy Tính","tinhld",Employee,DataScopeV2.Self),
        new(1048,"NV000030","Trần Văn Kiên","kientv",Employee,DataScopeV2.Self)
    ];
    public static string NameKey(string value) => string.Concat(value.Replace('đ','d').Replace('Đ','D')
        .Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant().Trim();
    public static void Validate()
    {
        if (Rows.Length == 0 || Rows.Select(r=>r.Login).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Rows.Length ||
            Rows.Select(r=>r.EmployeeId).Distinct().Count()!=Rows.Length || Rows.Any(r=>string.IsNullOrWhiteSpace(r.Login) ||
                r.Role is not (Directors or Hr or Accounting or Control or Manager or Employee or "Trưởng bộ phận") ||
                r.Scope is not (DataScopeV2.All or DataScopeV2.Self or DataScopeV2.OwnBranch or DataScopeV2.OwnDepartment)))
            throw new InvalidOperationException("Invalid account plan.");
    }
}
