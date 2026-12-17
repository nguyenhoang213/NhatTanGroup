using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

// One catalog interface; electronic company records retain their IDs and financial links.
public sealed class ProductCatalog(CardDb db, Access access, ILedgerLock ledgerLock)
{
    public async Task<ProductCatalogPage> Read(string type, int? carrier, string status, string? search, int? company)
    {
        if (!await access.Any("catalog")) throw new UnauthorizedAccessException();
        if (type is not ("all" or "paper" or "topup" or "pincode") || status is not ("all" or "active" or "inactive")) throw new BusinessException("Bộ lọc sản phẩm không hợp lệ.");
        var companies = await db.Companies.AsNoTracking().Where(x => (access.Admin || db.Grants.Any(g => g.UserId == access.UserId && g.CompanyId == x.Id))).OrderBy(x => x.Name).ToListAsync();
        if (company is > 0 && !companies.Any(x => x.Id == company)) throw new UnauthorizedAccessException();
        var digitalScope = await access.Companies("electronic.view"); var edits = await access.Companies("electronic.edit");
        var allCompanyIds = await db.Companies.Select(x => x.Id).ToArrayAsync();
        var paper = await db.Products.AsNoTracking().Include(x => x.Carrier).Where(x => company == null || company == 0 || x.ScopeCompanyId == null || x.ScopeCompanyId == company).ToListAsync();
        var digital = await db.ElectronicProducts.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && (company == null || company == 0 || x.CompanyId == company)).ToListAsync();
        var carriers = await db.Carriers.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync();
        string ScopeName(int? id) => id.HasValue ? companies.FirstOrDefault(c => c.Id == id)?.Name ?? "Giới hạn công ty" : "Tất cả công ty";
        var rows = paper.Select(p => new CatalogProductRow("p:" + p.Id, "paper", p.CarrierId, p.Carrier.Name,
            p.Code ?? ProductCodes.Default(p.CarrierId, p.Face), p.Name ?? p.Carrier.Name + " · " + DocumentExport.N(p.Face) + " đ",
            p.Face, p.LowStock, p.Active, p.Carrier.Active, p.ScopeCompanyId, ScopeName(p.ScopeCompanyId), 1, true, true)).ToList();
        foreach (var group in digital.GroupBy(x => x.CatalogKey))
        {
            var eligible = group.Where(x => x.ScopeCompanyId == null || x.ScopeCompanyId == x.CompanyId).ToList();
            var p = eligible.FirstOrDefault() ?? group.First(); var network = carriers.FirstOrDefault(c => c.Id == p.CarrierId);
            var targets = p.ScopeCompanyId.HasValue ? new[] { p.ScopeCompanyId.Value } : allCompanyIds;
            rows.Add(new CatalogProductRow("e:" + group.Key, p.Kind == ElectronicProductKind.Pincode ? "pincode" : "topup", p.CarrierId ?? 0,
                network?.Name ?? p.Carrier, p.Code ?? "DT-" + p.Id, p.Name ?? p.Label, p.Face, 0, eligible.Count > 0 && eligible.All(x => x.Active), network?.Active ?? true,
                p.ScopeCompanyId, ScopeName(p.ScopeCompanyId), (int)p.Kind, p.TrackStock, targets.All(edits.Contains)));
        }
        var model = new ProductCatalogPage { Companies = companies, Carriers = carriers, Company = company, Type = type, Carrier = carrier, Status = status,
            Search = search, PaperCount = rows.Count(x => x.Type == "paper"), TopupCount = rows.Count(x => x.Type == "topup"), PincodeCount = rows.Count(x => x.Type == "pincode"), CanEditElectronic = edits.Length > 0 };
        model.Rows = rows.Where(x => (type == "all" || x.Type == type) && (carrier is not > 0 || x.CarrierId == carrier) &&
            (status == "all" || (x.Active && x.CarrierActive) == (status == "active")) &&
            (string.IsNullOrWhiteSpace(search) || (x.Code + " " + x.Name + " " + x.Carrier).Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase)))
            .OrderBy(x => carriers.FindIndex(c => c.Id == x.CarrierId)).ThenBy(x => x.Type).ThenBy(x => x.Face).ToList();
        return model;
    }

    public async Task Save(CatalogProductInput input)
    {
        if (input.Type is not ("paper" or "topup" or "pincode") || input.ScopeCompanyId is <= 0 || input.LowStock < 0 ||
            input.Type == "topup" && input.TopupKind is not (1 or 2) ||
            input.LowStock > 1_000_000_000_000L || input.Name?.Length > 150 || input.Code?.Length > 30)
            throw new BusinessException("Kiểm tra loại, phạm vi công ty và thông tin sản phẩm.");
        var carrier = await db.Carriers.SingleOrDefaultAsync(x => x.Id == input.CarrierId) ?? throw new BusinessException("Chọn nhà mạng.");
        if (input.Active && !carrier.Active) throw new BusinessException("Nhà mạng đã ngừng hoạt động.");
        var face = 0;
        if (input.Type != "topup" && !Money.TryParseFace(input.Face, out face)) throw new BusinessException("Mệnh giá từ 1 đến 100.000.000đ.");
        var allCompanies = await db.Companies.Select(x => x.Id).ToArrayAsync();
        if (input.ScopeCompanyId.HasValue && !allCompanies.Contains(input.ScopeCompanyId.Value)) throw new BusinessException("Công ty không hợp lệ.");
        var targets = input.ScopeCompanyId.HasValue ? new[] { input.ScopeCompanyId.Value } : allCompanies;
        var kind = input.Type == "pincode" ? ElectronicProductKind.Pincode : input.TopupKind == 2 ? ElectronicProductKind.TopupPostpaid : ElectronicProductKind.TopupPrepaid;
        var code = (input.Code ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) code = input.Type == "paper" ? ProductCodes.Default(carrier.Id, face) : $"N{carrier.Id}-{(int)kind}-{face}";
        if (code.Length > 30 || code.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) throw new BusinessException("Mã dùng tối đa 30 chữ/số, gạch ngang hoặc gạch dưới.");
        var name = string.IsNullOrWhiteSpace(input.Name) ? carrier.Name + " · " + (input.Type == "topup" ? "Topup" : DocumentExport.N(face) + " đ") : input.Name.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        try
        {
            if (input.Type == "paper")
            {
                if (!await access.Any("catalog")) throw new UnauthorizedAccessException();
                var id = ParsePaper(input.Key); var p = id == 0 ? new Product() : await db.Products.SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessException("Không tìm thấy sản phẩm.");
                if (await db.Products.AnyAsync(x => x.Id != id && (x.Code == code || x.CarrierId == carrier.Id && x.Face == face)) || await db.ElectronicProducts.AnyAsync(x => x.Code == code)) throw new BusinessException("Mã hoặc mệnh giá này đã tồn tại. Sửa sản phẩm hiện có.");
                if (id > 0 && (p.CarrierId != carrier.Id || p.Face != face) && await db.Lines.IgnoreQueryFilters().AnyAsync(x => x.ProductId == id)) throw new BusinessException("Sản phẩm đã có chứng từ, không đổi nhà mạng/mệnh giá.");
                p.CarrierId = carrier.Id; p.Face = face; p.Code = code; p.Name = name; p.LowStock = input.LowStock; p.Active = input.Active; p.ScopeCompanyId = input.ScopeCompanyId;
                if (id == 0) db.Products.Add(p);
            }
            else
            {
                if (targets.Length == 0) throw new BusinessException("Tạo công ty trước khi thêm sản phẩm điện tử.");
                Guid key;
                if (string.IsNullOrEmpty(input.Key)) key = Guid.NewGuid();
                else if (!input.Key.StartsWith("e:") || !Guid.TryParse(input.Key[2..], out key)) throw new BusinessException("Không đổi loại sản phẩm đã tạo.");
                var entries = await db.ElectronicProducts.Where(x => x.CatalogKey == key).ToListAsync();
                if (!string.IsNullOrEmpty(input.Key) && entries.Count == 0) throw new BusinessException("Không tìm thấy sản phẩm.");
                foreach (var company in targets.Union(entries.Select(x => x.CompanyId)))
                    if (!await access.Has("electronic.view", company) || !await access.Has("electronic.edit", company)) throw new UnauthorizedAccessException();
                var ids = entries.Select(x => x.Id).ToArray();
                var changedIdentity = entries.Any(x => x.CarrierId != carrier.Id || x.Kind != kind || x.Face != face || x.TrackStock != input.TrackStock);
                if (changedIdentity && (await db.ElectronicTrades.IgnoreQueryFilters().AnyAsync(x => ids.Contains(x.ProductId)) || await db.ElectronicRates.AnyAsync(x => ids.Contains(x.ProductId)) ||
                    (await db.CommissionPolicies.AsNoTracking().ToListAsync()).Any(x => ElectronicCommissions.Products(x).Intersect(ids).Any()))) throw new BusinessException("Sản phẩm đã được sử dụng, không đổi nhà mạng, loại, mệnh giá hoặc cách quản lý kho.");
                if (await db.Products.AnyAsync(x => x.Code == code) || await db.ElectronicProducts.AnyAsync(x => x.CatalogKey != key && (x.Code == code || targets.Contains(x.CompanyId) && x.CarrierId == carrier.Id && x.Kind == kind && x.Face == face))) throw new BusinessException("Mã hoặc sản phẩm này đã tồn tại. Sửa sản phẩm hiện có.");
                foreach (var company in targets.Where(c => !entries.Any(x => x.CompanyId == c)))
                { var p = new ElectronicProduct { CompanyId = company, CatalogKey = key }; entries.Add(p); db.ElectronicProducts.Add(p); }
                foreach (var p in entries)
                {
                    p.CarrierId = carrier.Id; p.Carrier = carrier.Name; p.Kind = kind; p.Face = face; p.Code = code; p.Name = name;
                    p.ScopeCompanyId = input.ScopeCompanyId; p.Active = input.Active && targets.Contains(p.CompanyId); p.TrackStock = input.Type != "pincode" || input.TrackStock;
                }
            }
            access.Log("Lưu sản phẩm chung " + code, input.ScopeCompanyId);
            await db.SaveChangesAsync(); await transaction.CommitAsync();
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private static int ParsePaper(string? key) => string.IsNullOrEmpty(key) ? 0 : key.StartsWith("p:") && int.TryParse(key[2..], out var id) && id > 0 ? id : throw new BusinessException("Không đổi loại sản phẩm đã tạo.");

    public async Task AddCompanyProducts(int company)
    {
        var shared = await db.ElectronicProducts.AsNoTracking().Where(x => x.ScopeCompanyId == null).ToListAsync();
        var existing = await db.ElectronicProducts.Where(x => x.CompanyId == company).Select(x => x.CatalogKey).ToListAsync();
        foreach (var group in shared.GroupBy(x => x.CatalogKey).Where(x => !existing.Contains(x.Key)))
        {
            var p = group.First();
            db.ElectronicProducts.Add(new ElectronicProduct { CompanyId = company, CatalogKey = p.CatalogKey, Code = p.Code, Name = p.Name,
                CarrierId = p.CarrierId, Carrier = p.Carrier, Kind = p.Kind, Face = p.Face, Active = p.Active, TrackStock = p.TrackStock });
        }
        await db.SaveChangesAsync();
    }
}
