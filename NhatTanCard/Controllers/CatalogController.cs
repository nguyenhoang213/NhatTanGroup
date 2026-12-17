using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

[Authorize]
public class CatalogController(CardDb db, Access access, UserManager<CardUser> users, ILedgerLock ledgerLock, ProductCatalog productCatalog) : Controller
{
    public async Task<IActionResult> Partners(string? search, int page = 1, string role = "all")
    {
        if (!await access.Any("catalog")) return Forbid();
        if (role is not ("all" or "supplier" or "customer")) return BadRequest();
        var query = db.Partners.AsNoTracking();
        if (role == "supplier") query = query.Where(x => x.Kind == PartnerKind.Supplier || x.Kind == PartnerKind.Both);
        if (role == "customer") query = query.Where(x => x.Kind == PartnerKind.Customer || x.Kind == PartnerKind.Both);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.Contains(search) || x.Code.Contains(search));
        page = Math.Clamp(page, 1, 100_000);
        var data = await query.OrderBy(x => x.Name).ThenBy(x => x.Id).Skip((page - 1) * 30).Take(31).ToListAsync();
        ViewBag.Search = search;
        ViewBag.Role = role;
        ViewBag.Page = page;
        ViewBag.More = data.Count > 30;
        var electronicScope = await access.Companies("electronic.view");
        var usage = await db.ElectronicPartners.AsNoTracking().Where(x => x.SharedPartnerId != null && electronicScope.Contains(x.CompanyId))
            .Where(x => x.Active)
            .Join(db.Companies, p => p.CompanyId, c => c.Id, (p, c) => new { Partner = p.SharedPartnerId!.Value, Company = c.Name }).ToListAsync();
        ViewBag.ElectronicUsage = usage.GroupBy(x => x.Partner).ToDictionary(x => x.Key, x => string.Join(", ", x.Select(y => y.Company).Distinct()));
        var setupScope = electronicScope.Intersect(await access.Companies("electronic.edit")).ToArray();
        ViewBag.ElectronicSetupCompanies = await db.Companies.AsNoTracking().Where(x => setupScope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        ViewBag.PartnerCompanies = (await db.ElectronicPartners.AsNoTracking().Where(x => x.SharedPartnerId != null && x.Active && setupScope.Contains(x.CompanyId))
            .Select(x => new { Partner = x.SharedPartnerId!.Value, x.CompanyId }).ToListAsync()).GroupBy(x => x.Partner).ToDictionary(x => x.Key, x => x.Select(y => y.CompanyId.ToString()).ToArray());
        return View(data.Take(30).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> UseElectronicPartner(int company, int sharedPartnerId, [FromServices] ElectronicCards electronic)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Chọn đối tác và công ty." });
        try
        {
            if (company == 0)
            {
                var companies = (await access.Companies("electronic.view")).Intersect(await access.Companies("electronic.edit")).ToArray();
                await electronic.LinkPartners(companies, sharedPartnerId);
            }
            else await electronic.LinkPartner(company, sharedPartnerId);
            return Json(new { saved = true });
        }
        catch (BusinessException error) { return BadRequest(new { message = error.Message }); }
        catch (DbUpdateException) { return Conflict(new { message = "Tài khoản đã được thiết lập hoặc dữ liệu đã thay đổi." }); }
    }

    [HttpPost]
    public async Task<IActionResult> Partner(Partner input, [FromServices] ElectronicCards electronic, int[]? electronicCompanies = null, bool configureElectronicCompanies = false)
    {
        if (!await access.Any("catalog")) return Forbid();
        if (!ModelState.IsValid || !Enum.IsDefined(input.Kind) || !Enum.IsDefined(input.CardScope) || string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Code))
            return BadRequest(new { message = "Nhập tên, mã và loại đối tác hợp lệ." });
        var code = input.Code.Trim();
        if (await db.Partners.AnyAsync(x => x.Code == code && x.Id != input.Id))
            return BadRequest(new { message = "Mã đối tác đã tồn tại." });
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        var entity = input.Id == 0 ? new Partner() : await db.Partners.FindAsync(input.Id);
        if (entity == null) return NotFound();
        entity.Name = input.Name.Trim(); entity.Code = code; entity.Kind = input.Kind;
        entity.CardScope = input.CardScope;
        entity.TaxCode = input.TaxCode; entity.Address = input.Address; entity.Contact = input.Contact;
        entity.Phone = input.Phone; entity.Note = input.Note;
        if (input.Id != 0)
        {
            var accounts = await db.ElectronicPartners.Where(x => x.SharedPartnerId == entity.Id).ToListAsync();
            foreach (var account in accounts) { account.Name = entity.Name; account.Code = entity.Code; account.Kind = entity.Kind; }
        }
        if (input.Id == 0) db.Partners.Add(entity);
        access.Log($"Lưu đối tác {code}");
        try
        {
            await db.SaveChangesAsync();
            if (configureElectronicCompanies) await electronic.SetPartnerCompanies(entity.Id, electronicCompanies ?? []);
            await transaction.CommitAsync();
            return Json(new { id = entity.Id, name = entity.Name });
        }
        catch (BusinessException error) { db.ChangeTracker.Clear(); return BadRequest(new { message = error.Message }); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return Conflict(new { message = "Dữ liệu đã thay đổi hoặc bị trùng. Tải lại và kiểm tra." }); }
    }

    public async Task<IActionResult> Products(string? search, string type = "all", int? company = null, int? carrier = null, string status = "all")
    {
        try { return View(await productCatalog.Read(type, carrier, status, search, company)); }
        catch (BusinessException error) { return BadRequest(error.Message); }
    }

    [HttpPost]
    public async Task<IActionResult> SaveProduct(CatalogProductInput input)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Kiểm tra thông tin sản phẩm." });
        try { await productCatalog.Save(input); return Json(new { saved = true }); }
        catch (BusinessException error) { return BadRequest(new { message = error.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "Dữ liệu đã đổi. Tải lại trang." }); }
        catch (DbUpdateException) { return Conflict(new { message = "Sản phẩm hoặc mã bị trùng. Kiểm tra lại danh mục." }); }
    }

    [HttpPost]
    public async Task<IActionResult> Carrier(Carrier input)
    {
        if (!await access.Any("catalog")) return Forbid();
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(input.Name))
            return BadRequest(new { message = "Nhập tên nhà mạng và thứ tự từ 0 đến 9999." });
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        var name = input.Name.Trim();
        if (await db.Carriers.AnyAsync(x => x.Name == name && x.Id != input.Id)) return BadRequest(new { message = "Tên nhà mạng đã tồn tại." });
        var entity = input.Id == 0 ? new Carrier() : await db.Carriers.FindAsync(input.Id);
        if (entity == null) return NotFound();
        entity.Name = name;
        entity.Active = input.Active;
        entity.SortOrder = input.SortOrder;
        if (input.Id != 0)
        {
            var electronic = await db.ElectronicProducts.Where(x => x.CarrierId == entity.Id).ToListAsync();
            foreach (var product in electronic) product.Carrier = entity.Name;
        }
        if (input.Id == 0) db.Carriers.Add(entity);
        access.Log($"Lưu nhà mạng {name}, {(entity.Active ? "bật" : "tắt")}, thứ tự {entity.SortOrder}");
        var result = await Save(() => Json(new { entity.Id }));
        if (result is JsonResult) await transaction.CommitAsync();
        return result;
    }

    [HttpPost]
    public async Task<IActionResult> Product(int id, int carrierId, string? face, long lowStock, string? code)
    {
        if (!await access.Any("catalog")) return Forbid();
        if (!ModelState.IsValid || !Money.TryParseFace(face, out var amount) || lowStock < 0 ||
            !await db.Carriers.AnyAsync(x => x.Id == carrierId && x.Active))
            return BadRequest(new { message = "Chọn nhà mạng, mệnh giá từ 1 đến 100.000.000 ₫ và ngưỡng tồn hợp lệ." });
        if (await db.Products.AnyAsync(x => x.CarrierId == carrierId && x.Face == amount && x.Id != id))
            return BadRequest(new { message = "Mệnh giá này đã có cho nhà mạng." });
        var productCode = string.IsNullOrWhiteSpace(code) ? ProductCodes.Default(carrierId, amount) : code.Trim().ToUpperInvariant();
        if (productCode.Length > 30 || productCode.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            return BadRequest(new { message = "Mã thẻ dùng tối đa 30 ký tự gồm chữ, số, dấu gạch ngang hoặc gạch dưới." });
        if (await db.Products.AnyAsync(x => x.Code == productCode && x.Id != id))
            return BadRequest(new { message = "Mã thẻ đã tồn tại." });
        var entity = id == 0 ? new Product() : await db.Products.FindAsync(id);
        if (entity == null) return NotFound();
        if (id != 0 && (entity.CarrierId != carrierId || entity.Face != amount) && await db.Lines.AnyAsync(x => x.ProductId == id))
            return BadRequest(new { message = "Mệnh giá đã dùng trên chứng từ. Hãy tạo mệnh giá mới." });
        entity.CarrierId = carrierId; entity.Face = amount; entity.LowStock = lowStock; entity.Code = productCode;
        if (id == 0) db.Products.Add(entity);
        access.Log($"Lưu mệnh giá {productCode} ({amount})");
        return await Save(() => Json(new { entity.Id }));
    }

    public async Task<IActionResult> Companies()
    {
        if (!await access.Any("company")) return Forbid();
        var scope = await access.Companies("company");
        ViewBag.Admin = access.Admin;
        return View(await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Company(Company input)
    {
        if (input.Id == 0 ? !access.Admin : !await access.Has("company", input.Id)) return Forbid();
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(input.Name)) return BadRequest(new { message = "Nhập tên và thông tin công ty hợp lệ." });
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        var entity = input.Id == 0 ? new Company() : await db.Companies.FindAsync(input.Id);
        if (entity == null) return NotFound();
        entity.Name = input.Name.Trim(); entity.TaxCode = input.TaxCode; entity.Address = input.Address;
        entity.Representative = input.Representative; entity.Contact = input.Contact;
        if (input.Id == 0) db.Companies.Add(entity);
        await db.SaveChangesAsync();
        if (input.Id == 0) await productCatalog.AddCompanyProducts(entity.Id);
        access.Log($"Lưu công ty {entity.Name}", entity.Id);
        var result = await Save(() => Json(new { entity.Id }));
        if (result is JsonResult) await transaction.CommitAsync();
        return result;
    }

    public async Task<IActionResult> Discounts(int? company, bool outgoing = false, int? partner = null)
    {
        var scope = await access.Companies("discount.view");
        if (!await access.Any("discount.view")) return Forbid();
        if (company is > 0 && !scope.Contains(company.Value)) return Forbid();
        var companies = await db.Companies.Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var id = company is > 0 ? company.Value : companies.FirstOrDefault()?.Id ?? 0;
        var products = await db.Products.AsNoTracking().Include(x => x.Carrier).Where(x => x.Carrier.Active && x.Active && (x.ScopeCompanyId == null || x.ScopeCompanyId == id))
            .OrderBy(x => x.Carrier.SortOrder).ThenBy(x => x.Carrier.Name).ThenBy(x => x.Face).ToListAsync();
        var flag = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
        var partners = await db.Partners.Where(x => (x.Kind & flag) == flag && (x.CardScope & PartnerCardScope.Paper) != 0).OrderBy(x => x.Name).ToListAsync();
        if (partner.HasValue && !partners.Any(x => x.Id == partner))
            return RedirectToAction(nameof(Discounts), new { company = id, outgoing });
        var rates = await db.Discounts.AsNoTracking().Where(x => x.CompanyId == id && x.Outgoing == outgoing && x.PartnerId == partner)
            .ToDictionaryAsync(x => x.ProductId);
        ViewBag.Partners = partners;
        ViewBag.Companies = companies;
        ViewBag.Company = id;
        ViewBag.Partner = partner;
        ViewBag.Outgoing = outgoing;
        ViewBag.Edit = id > 0 && await access.Has("discount.edit", id);
        return View(products.Select(x => new DiscountRow(x, rates.GetValueOrDefault(x.Id)?.Rate, rates.GetValueOrDefault(x.Id)?.BaseRate)).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Discounts(int company, bool outgoing, int? partner, string rows)
    {
        if (!await access.Has("discount.edit", company)) return Forbid();
        if (!ModelState.IsValid || company <= 0 || !await db.Companies.AnyAsync(x => x.Id == company) || rows.Length > 200_000)
            return BadRequest(new { message = "Dữ liệu chiết khấu không hợp lệ." });
        List<DiscountInput>? changes;
        try { changes = JsonSerializer.Deserialize<List<DiscountInput>>(rows, Ledger.Json); }
        catch (JsonException) { return BadRequest(new { message = "Dữ liệu chiết khấu không hợp lệ." }); }
        if (changes == null || changes.Count == 0 || changes.Any(x => x == null ||
            x.Rate.HasValue && !Money.ValidRate(x.Rate.Value) || x.BaseRate.HasValue && !Money.ValidRate(x.BaseRate.Value) || x.PartnerId != partner))
            return BadRequest(new { message = "Kiểm tra mức chiết khấu từ 0 đến 100%." });
        var ids = changes.Select(x => x.ProductId).Distinct().ToArray();
        var flag = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
        if (ids.Length != changes.Count || await db.Products.CountAsync(x => ids.Contains(x.Id) && x.Carrier.Active && x.Active && (x.ScopeCompanyId == null || x.ScopeCompanyId == company)) != ids.Length ||
            partner.HasValue && !await db.Partners.AnyAsync(x => x.Id == partner && (x.Kind & flag) == flag && (x.CardScope & PartnerCardScope.Paper) != 0))
            return BadRequest(new { message = "Kiểm tra đối tác và mệnh giá." });
        var current = await db.Discounts.Where(x => x.CompanyId == company && x.Outgoing == outgoing &&
            x.PartnerId == partner && ids.Contains(x.ProductId)).ToDictionaryAsync(x => x.ProductId);
        foreach (var change in changes)
        {
            var entity = current.GetValueOrDefault(change.ProductId);
            if (change.Remove || !change.Rate.HasValue && !change.BaseRate.HasValue)
            {
                if (entity != null) db.Discounts.Remove(entity);
                continue;
            }
            if (entity == null)
            {
                entity = new Discount { CompanyId = company, Outgoing = outgoing, PartnerId = partner, ProductId = change.ProductId };
                db.Discounts.Add(entity);
            }
            entity.Rate = change.Rate;
            entity.BaseRate = change.BaseRate;
        }
        access.Log($"Cập nhật {changes.Count} mức chiết khấu {(outgoing ? "xuất" : "nhập")}", company);
        return await Save(() => Json(new { count = changes.Count }));
    }

    public async Task<IActionResult> Settings(int? company)
    {
        if (!await access.Any("settings")) return Forbid();
        var scope = await access.Scope("settings", company);
        var options = await db.Companies.Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var id = options.FirstOrDefault()?.Id ?? 0;
        ViewBag.Companies = options;
        return View(await db.Settings.FindAsync(id) ?? new CompanySetting { CompanyId = id });
    }

    [HttpPost]
    public async Task<IActionResult> Settings(int companyId, long defaultLowStock)
    {
        if (!await access.Has("settings", companyId)) return Forbid();
        if (!ModelState.IsValid || defaultLowStock < 0 || !await db.Companies.AnyAsync(x => x.Id == companyId)) return BadRequest();
        var entity = await db.Settings.FindAsync(companyId);
        if (entity == null) db.Settings.Add(entity = new CompanySetting { CompanyId = companyId });
        entity.DefaultLowStock = defaultLowStock;
        access.Log("Cập nhật ngưỡng tồn kho", companyId);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã lưu cài đặt.";
        return RedirectToAction(nameof(Settings), new { company = companyId });
    }

    public async Task<IActionResult> Audit(int? company, int page = 1)
    {
        if (!await access.Any("audit")) return Forbid();
        var scope = await access.Scope("audit", company);
        var all = access.Admin && company is null or 0;
        page = Math.Clamp(page, 1, 100_000);
        var rows = await db.Audits.AsNoTracking().Where(x => all || x.CompanyId.HasValue && scope.Contains(x.CompanyId.Value))
            .OrderByDescending(x => x.Id).Skip((page - 1) * 30).Take(31).ToListAsync();
        ViewBag.Page = page; ViewBag.More = rows.Count > 30; ViewBag.Company = company;
        return View(rows.Take(30).ToList());
    }

    public async Task<IActionResult> Accounts(int? company, string? section = null)
    {
        if (!await access.Any("accounts")) return Forbid();
        var scope = await access.Scope("accounts", company);
        var companies = await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var selected = companies.FirstOrDefault()?.Id ?? 0;
        var admins = (await users.GetUsersInRoleAsync(Perm.Admin)).Select(x => x.Id).ToArray();
        var rows = await db.Users.AsNoTracking().Where(x => !admins.Contains(x.Id) &&
                (access.Admin || db.Grants.Any(g => g.UserId == x.Id && g.CompanyId == selected)))
            .OrderBy(x => x.UserName).Select(x => new AccountRow(x.Id, x.UserName!,
                db.Grants.Where(g => g.UserId == x.Id && g.CompanyId == selected).Select(g => g.Permission).ToList())).ToListAsync();
        ViewBag.Companies = companies; ViewBag.Company = selected;
        ViewBag.AccountSection = section is "accounts" or "permissions" ? section : "all";
        return View(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Account(int company, string? userId, string? username, string? password, string[] permissions)
    {
        if (!await access.Has("accounts", company)) return Forbid();
        if (!await db.Companies.AnyAsync(x => x.Id == company) || permissions.Any(x => !Perm.Labels.ContainsKey(x)))
            return BadRequest(new { message = "Công ty hoặc quyền không hợp lệ." });
        await using var tx = await db.Database.BeginTransactionAsync();
        CardUser user;
        if (string.IsNullOrEmpty(userId))
        {
            if (string.IsNullOrWhiteSpace(username) || username.Length > 100 || string.IsNullOrEmpty(password))
                return BadRequest(new { message = "Nhập tên đăng nhập và mật khẩu." });
            user = new CardUser { UserName = username.Trim() };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(x => x.Description)) });
        }
        else
        {
            var existing = await users.FindByIdAsync(userId);
            if (existing == null || await users.IsInRoleAsync(existing, Perm.Admin)) return Forbid();
            if (!access.Admin && !await db.Grants.AnyAsync(x => x.UserId == userId && x.CompanyId == company)) return Forbid();
            user = existing;
            if (!string.IsNullOrEmpty(password))
            {
                if (!access.Admin) return Forbid();
                var result = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password);
                if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(x => x.Description)) });
            }
        }
        var unique = permissions.Distinct().ToHashSet();
        var current = await db.Grants.Where(x => x.UserId == user.Id && x.CompanyId == company).ToListAsync();
        db.Grants.RemoveRange(current.Where(x => !unique.Contains(x.Permission)));
        db.Grants.AddRange(unique.Except(current.Select(x => x.Permission)).Select(x =>
            new Grant { UserId = user.Id, CompanyId = company, Permission = x }));
        access.Log($"Cập nhật tài khoản và quyền {user.UserName}", company);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Json(new { user.Id });
    }

    private async Task<IActionResult> Save(Func<IActionResult> result)
    {
        try { await db.SaveChangesAsync(); return result(); }
        catch (DbUpdateException) { return Conflict(new { message = "Dữ liệu đã thay đổi hoặc bị trùng. Tải lại và kiểm tra." }); }
    }
}

public record DiscountRow(Product Product, decimal? Rate, decimal? BaseRate = null);
public record AccountRow(string Id, string Username, List<string> Permissions);

