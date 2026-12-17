using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.Controllers;

public record ElectronicPriceEdit(int ProductId, decimal? Rate, int? OriginalId, decimal? OriginalRate = null);
public partial class ElectronicCardsController
{
    [HttpPost]
    public async Task<IActionResult> PriceGrid(int company, int partner, bool outgoing, DateOnly effectiveFrom, DateOnly? effectiveTo, DateOnly asOf, string rows)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Kiểm tra dữ liệu chiết khấu." });
        await cards.Require(company, true);
        try
        {
            if (rows == null || rows.Length > 150000 || effectiveFrom.Year is < 2000 or > 2099 || asOf.Year is < 2000 or > 2099 ||
                effectiveTo.HasValue && (effectiveTo < effectiveFrom || effectiveTo.Value.Year > 2099)) throw new BusinessException("Kiểm tra ngày hiệu lực.");
            List<ElectronicPriceEdit>? edits;
            try { edits = JsonSerializer.Deserialize<List<ElectronicPriceEdit>>(rows, Ledger.Json); }
            catch (JsonException) { throw new BusinessException("Dữ liệu chiết khấu không hợp lệ."); }
            if (edits == null || edits.Count is < 1 or > 500 || edits.Any(x => x == null || x.Rate.HasValue && !Money.ValidRate(x.Rate.Value)) || edits.Select(x => x.ProductId).Distinct().Count() != edits.Count)
                throw new BusinessException("Chọn từ 1 đến 500 sản phẩm và nhập chiết khấu 0–100%, tối đa 4 số thập phân.");
            await using var tx = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
            var kind = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
            if (!await db.ElectronicPartners.AnyAsync(x => x.CompanyId == company && x.Id == partner && x.Active && (x.Kind & kind) != 0)) throw new BusinessException("Chọn đối tác thuộc công ty và đúng loại.");
            var ids = edits.Select(x => x.ProductId).ToArray();
            if (await db.ElectronicProducts.CountAsync(x => ids.Contains(x.Id) && x.CompanyId == company && x.Active && (x.ScopeCompanyId == null || x.ScopeCompanyId == company) && (x.Network == null || x.Network.Active)) != ids.Length)
                throw new BusinessException("Sản phẩm không thuộc công ty hoặc đã ngừng sử dụng.");
            var rates = await db.ElectronicRates.Where(x => x.CompanyId == company && x.PartnerId == partner && x.Outgoing == outgoing && ids.Contains(x.ProductId)).ToListAsync();
            foreach (var edit in edits)
            {
                var current = rates.Where(x => x.ProductId == edit.ProductId && x.Active && x.EffectiveFrom <= asOf && (x.EffectiveTo == null || x.EffectiveTo >= asOf))
                    .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.Id).FirstOrDefault();
                if (current?.Id != edit.OriginalId || current?.Rate != edit.OriginalRate) throw new BusinessException("Bảng giá đã thay đổi. Tải lại trước khi lưu.");
                if (!edit.Rate.HasValue)
                {
                    if (current != null) current.Active = false;
                    continue;
                }
                if (rates.Any(x => x.Active && x.ProductId == edit.ProductId && x.Rate == edit.Rate && x.EffectiveFrom == effectiveFrom && x.EffectiveTo == effectiveTo)) continue;
                var sameDate = rates.SingleOrDefault(x => x.ProductId == edit.ProductId && x.EffectiveFrom == effectiveFrom);
                if (sameDate != null)
                {
                    access.Log($"Điện tử: sửa CK #{sameDate.Id}, {sameDate.Rate}% → {edit.Rate}%, từ {effectiveFrom:dd/MM/yyyy}", company);
                    sameDate.Rate = edit.Rate.Value; sameDate.EffectiveTo = effectiveTo; sameDate.Active = true;
                    continue;
                }
                db.ElectronicRates.Add(new ElectronicRate { CompanyId = company, PartnerId = partner, ProductId = edit.ProductId, Outgoing = outgoing,
                    EffectiveFrom = effectiveFrom, EffectiveTo = effectiveTo, Rate = edit.Rate.Value, CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow });
            }
            access.Log($"Điện tử: cập nhật {edits.Count} dòng chiết khấu {(outgoing ? "xuất" : "nhập")}, đối tác #{partner}", company);
            await db.SaveChangesAsync(); await tx.CommitAsync();
            return Json(new { saved = true, redirectUrl = Url.Action(nameof(Prices), new { company, outgoing, partner, date = effectiveFrom.ToString("yyyy-MM-dd") }) });
        }
        catch (BusinessException e) { return BadRequest(new { message = e.Message }); }
    }
}
