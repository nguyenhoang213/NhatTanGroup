using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EmployeeAddressController(ApplicationDbContext db, PermissionService permissions,
    AdministrativeAddressService addresses, AdministrativeAddressPersistence persistence) : Controller
{
    private async Task<IQueryable<Employee>?> Visible(CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return null;
        var edit = (await permissions.GetScopeAsync(actor, "Employees.Edit", ct))?.V2Scope;
        var view = (await permissions.GetScopeAsync(actor, "Employees.View", ct))?.V2Scope;
        return edit is null || view is null ? null : db.Employees.Where(edit.Predicate<Employee>(x => x.EmployeeID, x => x.BranchID, x => x.DepartmentID))
            .Where(view.Predicate<Employee>(x => x.EmployeeID, x => x.BranchID, x => x.DepartmentID));
    }
    private (bool Safe, string? Permanent, string? Temporary, string Message) Proposal(EmployeeProfile profile)
    {
        if (!addresses.NewCatalogAvailable) return (false, null, null, "Danh mục đang lỗi; chưa thể xác minh địa chỉ.");
        string? Prepare(string? p, string? w, string? detail, string? json)
        {
            var saved = AdministrativeAddressSnapshot.Read(json);
            if (p is null && w is null && string.IsNullOrWhiteSpace(detail)) return null;
            // Existing SQL catalogs use the NEW hierarchy. Never interpret a reused code as an old ward.
            if (!addresses.ValidNew(p, w))
                throw new RequestRuleException("Địa chỉ thiếu hoặc không khớp danh mục. Cần chỉnh sửa và xác minh riêng.");
            if (saved?.OriginalAddress is { } original && original.DistrictCode is not null)
            {
                var converted = addresses.Convert(original.ProvinceCode, original.DistrictCode, original.WardCode, original.Village?.Code);
                if (!converted.CanAutoFill) throw new RequestRuleException("Ánh xạ cũ cần xác minh; không chuẩn hóa tự động.");
                // Do not override a manually confirmed destination with a different successor.
                if (converted.Candidates[0].Ward.Code != w || converted.Candidates[0].Province.Code != p)
                    throw new RequestRuleException("Địa chỉ đã xác nhận khác đề xuất. Cần xác minh riêng.");
            }
            var state = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
            var next = persistence.Build(p, w, detail, new() { VillageCode = saved?.Village?.Code, VillageName = saved?.Village?.Name }, state, "Address");
            if (!state.IsValid) throw new RequestRuleException("Chưa thể xác minh địa chỉ.");
            var snapshot = AdministrativeAddressSnapshot.Read(next);
            return snapshot is null ? null : (snapshot with { OriginalAddress = saved?.OriginalAddress }).ToJson();
        }
        try { return (true, Prepare(profile.PermanentProvinceCode, profile.PermanentWardCode, profile.PermanentAddressDetail, profile.PermanentAddressSnapshot),
            Prepare(profile.TemporaryProvinceCode, profile.TemporaryWardCode, profile.TemporaryAddressDetail, profile.TemporaryAddressSnapshot), "Có thể xác nhận chuẩn hóa."); }
        catch (RequestRuleException e) { return (false, null, null, e.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> Index(int? branchId, string status = "unverified", int page = 1, CancellationToken ct = default)
    {
        if (branchId is <= 0 || status is not ("all" or "unverified" or "verified")) return BadRequest();
        var visible = await Visible(ct);
        if (visible is null) return Forbid();
        var query = visible.AsNoTracking().Where(x => x.Profile != null);
        if (branchId.HasValue) query = query.Where(x => x.BranchID == branchId);
        var version = "\"addressDataVersion\":\"" + addresses.Version + "\"";
        if (status == "unverified") query = query.Where(x =>
            (x.Profile!.PermanentProvinceCode != null || x.Profile.PermanentWardCode != null || x.Profile.PermanentAddressDetail != null) &&
                (x.Profile.PermanentProvinceCode == null || x.Profile.PermanentWardCode == null || x.Profile.PermanentAddressSnapshot == null || !x.Profile.PermanentAddressSnapshot.Contains(version)) ||
            (x.Profile.TemporaryProvinceCode != null || x.Profile.TemporaryWardCode != null || x.Profile.TemporaryAddressDetail != null) &&
                (x.Profile.TemporaryProvinceCode == null || x.Profile.TemporaryWardCode == null || x.Profile.TemporaryAddressSnapshot == null || !x.Profile.TemporaryAddressSnapshot.Contains(version)));
        if (status == "verified") query = query.Where(x =>
            (x.Profile!.PermanentProvinceCode == null && x.Profile.PermanentWardCode == null && x.Profile.PermanentAddressDetail == null ||
                x.Profile.PermanentProvinceCode != null && x.Profile.PermanentWardCode != null && x.Profile.PermanentAddressSnapshot != null && x.Profile.PermanentAddressSnapshot.Contains(version)) &&
            (x.Profile.TemporaryProvinceCode == null && x.Profile.TemporaryWardCode == null && x.Profile.TemporaryAddressDetail == null ||
                x.Profile.TemporaryProvinceCode != null && x.Profile.TemporaryWardCode != null && x.Profile.TemporaryAddressSnapshot != null && x.Profile.TemporaryAddressSnapshot.Contains(version)));
        var total = await query.CountAsync(ct); page = Math.Clamp(page, 1, Math.Max(1, (total + 24) / 25));
        var employees = await query.Include(x => x.Profile).Include(x => x.Branch).OrderBy(x => x.EmployeeCode).ThenBy(x => x.EmployeeID)
            .Skip((page - 1) * 25).Take(25).ToListAsync(ct);
        var rows = employees.Select(x =>
        {
            var p = Proposal(x.Profile!);
            return new AddressNormalizationRow(x.EmployeeID, x.EmployeeCode, x.LastName + " " + x.FirstName, x.Branch?.BranchName ?? "Chưa phân chi nhánh",
                x.Profile!.PermanentFullAddress, x.Profile.TemporaryFullAddress, AdministrativeAddressSnapshot.Read(p.Permanent)?.FullAddress,
                AdministrativeAddressSnapshot.Read(p.Temporary)?.FullAddress, p.Safe, p.Message, Convert.ToBase64String(x.Profile.AddressRowVersion));
        }).ToArray();
        var branchIds = visible.Where(x => x.BranchID.HasValue).Select(x => x.BranchID!.Value).Distinct();
        var branches = await db.Branches.AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).InDisplayOrder().ToListAsync(ct);
        return View(new AddressNormalizationPage(rows, page, total, branchId, status, branches, addresses.Version));
    }
    [HttpPost]
    public async Task<IActionResult> Confirm(List<AddressNormalizationSelection> rows, bool confirmed, string? dataVersion, CancellationToken ct)
    {
        if (dataVersion != addresses.Version) return Conflict("Phiên bản danh mục đã thay đổi. Vui lòng xem lại đề xuất trước khi xác nhận.");
        var chosen = rows.Where(x => x.Selected).ToArray();
        if (!ModelState.IsValid || rows.Count > 25 || !confirmed || chosen.Length is < 1 or > 25 || chosen.Any(x => x.EmployeeId <= 0 || string.IsNullOrWhiteSpace(x.RowVersion) || x.RowVersion.Length > 100) ||
            chosen.Select(x => x.EmployeeId).Distinct().Count() != chosen.Length) return BadRequest("Chọn tối đa 25 hồ sơ và xác nhận thay đổi.");
        var visible = await Visible(ct); if (visible is null) return Forbid();
        var ids = chosen.Select(x => x.EmployeeId).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var employees = await visible.Include(x => x.Profile).Where(x => ids.Contains(x.EmployeeID)).ToListAsync(ct);
        if (employees.Count != ids.Length) return Forbid();
        foreach (var employee in employees)
        {
            if (employee.Profile is not { } profile) return Conflict("Hồ sơ đã thay đổi. Vui lòng tải lại danh sách.");
            byte[] expected;
            try { expected = Convert.FromBase64String(chosen.Single(x => x.EmployeeId == employee.EmployeeID).RowVersion); }
            catch (FormatException) { return BadRequest(); }
            if (!profile.AddressRowVersion.AsSpan().SequenceEqual(expected)) return Conflict("Địa chỉ đã được người khác cập nhật. Vui lòng xem lại.");
            var proposal = Proposal(profile);
            if (!proposal.Safe) return Conflict(proposal.Message);
            profile.PermanentAddressSnapshot = proposal.Permanent;
            profile.TemporaryAddressSnapshot = proposal.Temporary;
        }
        try { await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict("Hồ sơ vừa thay đổi. Chưa ghi đè dữ liệu; vui lòng tải lại."); }
        TempData["Success"] = $"Đã chuẩn hóa địa chỉ của {chosen.Length} nhân viên và ghi nhật ký thay đổi.";
        return RedirectToAction(nameof(Index));
    }
}
