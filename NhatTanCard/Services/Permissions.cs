using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;

namespace NhatTanCard.Services;

public static class Perm
{
    public const string Admin = "Administrator";
    public static readonly Dictionary<string, string> Labels = new()
    {
        ["electronic.view"]="Thẻ điện tử: xem giá, giao dịch và số dư",
        ["electronic.edit"]="Thẻ điện tử: quản lý giá và ghi giao dịch",
        ["electronic.export"]="Thẻ điện tử: xuất báo cáo",
        ["electronic.confirm"]="Thẻ điện tử: ghi sổ phiếu",
        ["electronic.cancel"]="Thẻ điện tử: hủy phiếu đã ghi sổ",
        ["electronic.rate"]="Thẻ điện tử: thay đổi chiết khấu trên phiếu",
        ["electronic.adjust"]="Thẻ điện tử: hoàn tiền, điều chỉnh và chính sách công nợ",
        ["commission.view"]="Hoa hồng: xem chính sách, tổng hợp và chi trả",
        ["commission.policy"]="Hoa hồng: cấu hình chính sách",
        ["commission.adjust"]="Hoa hồng: thưởng bổ sung và điều chỉnh",
        ["commission.close"]="Hoa hồng: chốt kỳ",
        ["commission.pay"]="Hoa hồng: chi trả",
        ["receipt.view"]="Xem phiếu nhập", ["receipt.create"]="Tạo phiếu nhập", ["receipt.edit"]="Sửa/xóa nháp nhập", ["receipt.confirm"]="Xác nhận nhập",
        ["sale.view"]="Xem phiếu xuất", ["sale.create"]="Tạo phiếu xuất", ["sale.edit"]="Sửa/xóa nháp xuất", ["sale.confirm"]="Xác nhận xuất",
        ["transfer"]="Chuyển công ty", ["adjust"]="Trả hàng và đảo giao dịch", ["stock"]="Xem tồn kho", ["serial"]="Tra cứu sêri",
        ["report"]="Xem doanh số", ["discount.view"]="Xem chiết khấu", ["discount.edit"]="Sửa chiết khấu",
        ["cost"]="Xem giá vốn", ["profit"]="Xem lợi nhuận", ["catalog"]="Quản lý danh mục",
        ["company"]="Quản lý công ty", ["accounts"]="Quản lý tài khoản", ["audit"]="Nhật ký hoạt động", ["settings"]="Cài đặt"
    };
    public static string Document(DocumentKind kind, string action) => kind switch
    {
        DocumentKind.Receipt => "receipt." + action,
        DocumentKind.Sale => "sale." + action,
        DocumentKind.TransferOut or DocumentKind.TransferIn => "transfer",
        _ => "adjust"
    };
}

public class Access(CardDb db, IHttpContextAccessor context)
{
    private List<Grant>? grants;
    public ClaimsPrincipal User => context.HttpContext!.User;
    public bool Admin => User.IsInRole(Perm.Admin);
    public string Actor => User.Identity?.Name ?? "";
    public string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private async Task<List<Grant>> Grants() => grants ??= await db.Grants.AsNoTracking().Where(x => x.UserId == UserId).ToListAsync();
    public async Task<bool> Has(string permission, int company) =>
        Admin || (await Grants()).Any(x => x.CompanyId == company && x.Permission == permission);
    public async Task<bool> Any(string permission) => Admin || (await Grants()).Any(x => x.Permission == permission);
    public async Task<int[]> Companies(string? permission = null) => Admin
        ? await db.Companies.Select(x => x.Id).ToArrayAsync()
        : (await Grants()).Where(x => permission == null || x.Permission == permission).Select(x => x.CompanyId).Distinct().ToArray();
    public async Task<int[]> Scope(string permission, int? company)
    {
        if (company is > 0)
        {
            if (!await Has(permission, company.Value)) throw new UnauthorizedAccessException();
            return [company.Value];
        }
        return await Companies(permission);
    }
    public void Log(string action, int? company = null) => db.Audits.Add(new Audit { Actor = Actor, Action = action, CompanyId = company });
}

