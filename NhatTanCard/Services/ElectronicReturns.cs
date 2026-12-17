using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;

namespace NhatTanCard.Services;

public sealed partial class ElectronicCards
{
    public async Task<int> Return(int originalId, DateOnly date, long quantity, decimal nominal, string reason, Guid requestKey)
    {
        if (requestKey == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new BusinessException("Nhập lý do trả hàng/giảm giao dịch.");
        CheckDate(date);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        try
        {
            var original = await db.ElectronicTrades.Include(x => x.Product).SingleOrDefaultAsync(x => x.Id == originalId && x.Outgoing && x.Posted && !x.Voided)
                ?? throw new BusinessException("Không tìm thấy dòng xuất đã ghi sổ.");
            await Require(original.CompanyId);
            if (!await access.Has("electronic.adjust", original.CompanyId)) throw new UnauthorizedAccessException();
            if (date < original.Date) throw new BusinessException("Ngày trả/giảm không được trước ngày xuất.");
            if (await db.ElectronicReturns.AnyAsync(x => x.CompanyId == original.CompanyId && x.RequestKey == requestKey))
                throw new BusinessException("Khoản trả/giảm này đã ghi nhận.");
            var pin = original.Product.Kind == ElectronicProductKind.Pincode;
            if (!pin && (nominal <= 0 || nominal > MaxAmount || decimal.Round(nominal, 0) != nominal))
                throw new BusinessException("Mệnh giá giảm Topup phải là số nguyên dương hợp lệ.");
            var total = pin ? original.Quantity : checked((long)original.Nominal);
            var units = pin ? quantity : checked((long)nominal);
            var returned = await db.ElectronicReturns.Where(x => x.OriginalId == originalId && !x.Voided)
                .Select(x => new { Units = pin ? x.Quantity : (long)x.Nominal, x.Amount }).ToListAsync();
            var used = returned.Sum(x => x.Units);
            if (units <= 0 || units > total - used || !pin && decimal.Round(nominal, 0) != nominal)
                throw new BusinessException("Lượng trả/giảm vượt phần còn lại của dòng xuất.");
            var entity = new ElectronicReturn { CompanyId = original.CompanyId, RequestKey = requestKey, OriginalId = originalId,
                Date = date, Quantity = pin ? units : 0, Nominal = pin ? units * (decimal)original.Product.Face : units,
                Amount = Money.Round((original.Revenue - returned.Sum(x => x.Amount)) * units / (total - used)),
                Reason = reason.Trim(), CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow };
            var allocations = await db.ElectronicAllocations.Where(x => x.SaleId == originalId).OrderByDescending(x => x.Id).ToListAsync();
            var reversals = await db.ElectronicAllocationReturns.Where(x => x.Allocation.SaleId == originalId && !x.Return.Voided)
                .GroupBy(x => x.AllocationId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) }).ToDictionaryAsync(x => x.Id);
            var remaining = units;
            if (!original.Product.TrackStock && allocations.Count == 0)
            {
                var previousCost = await db.ElectronicReturns.Where(x => x.OriginalId == originalId && !x.Voided).SumAsync(x => x.Cost);
                entity.Cost = original.CostKnown ? Money.Round((original.Cost - previousCost) * units / (total - used)) : 0;
                remaining = 0;
            }
            foreach (var allocation in allocations)
            {
                var prior = reversals.GetValueOrDefault(allocation.Id);
                var available = allocation.Quantity - (prior?.Quantity ?? 0);
                var take = Math.Min(remaining, available);
                if (take <= 0) continue;
                var cost = Money.Round((allocation.Cost - (prior?.Cost ?? 0)) * take / available);
                db.ElectronicAllocationReturns.Add(new ElectronicAllocationReturn { AllocationId = allocation.Id, Return = entity, Quantity = take, Cost = cost });
                entity.Cost += cost; remaining -= take;
                if (remaining == 0) break;
            }
            if (remaining > 0) throw new BusinessException("Dữ liệu phân bổ giá vốn chưa đủ để hoàn trả. Kiểm tra phiếu gốc.");
            db.ElectronicReturns.Add(entity);
            access.Log($"Điện tử: trả/giảm dòng xuất #{originalId}, mệnh giá {entity.Nominal}, hoàn {entity.Amount}", original.CompanyId);
            await db.SaveChangesAsync();
            await commissions.Synchronize(entity.CompanyId, original.PartnerId);
            await transaction.CommitAsync();
            return entity.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task CancelReturn(int id, string version, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new BusinessException("Nhập lý do hủy khoản trả/giảm.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        try
        {
            var entity = await db.ElectronicReturns.Include(x => x.Original).SingleOrDefaultAsync(x => x.Id == id)
                ?? throw new BusinessException("Không tìm thấy khoản trả/giảm.");
            await Require(entity.CompanyId);
            if (!await access.Has("electronic.adjust", entity.CompanyId)) throw new UnauthorizedAccessException();
            Version(entity.Version, version);
            if (entity.Voided) throw new BusinessException("Khoản trả/giảm đã hủy.");
            var reversals = await db.ElectronicAllocationReturns.Include(x => x.Allocation).Where(x => x.ReturnId == id).ToListAsync();
            foreach (var purchaseId in reversals.Select(x => x.Allocation.PurchaseId).Distinct())
            {
                var purchase = await db.ElectronicTrades.Include(x => x.Product).SingleAsync(x => x.Id == purchaseId);
                var total = purchase.Product.Kind == ElectronicProductKind.Pincode ? purchase.Quantity : checked((long)purchase.Nominal);
                var sales = await db.ElectronicAllocations.Where(x => x.PurchaseId == purchaseId && x.Sale.Posted && !x.Sale.Voided)
                    .Select(x => new { Date = x.Sale.Date, Units = -x.Quantity }).ToListAsync();
                var returns = await db.ElectronicAllocationReturns.Where(x => x.Allocation.PurchaseId == purchaseId && !x.Return.Voided && !x.Allocation.Sale.Voided && x.ReturnId != id)
                    .Select(x => new { Date = x.Return.Date, Units = x.Quantity }).ToListAsync();
                foreach (var day in sales.Concat(returns).GroupBy(x => x.Date).OrderBy(x => x.Key))
                {
                    total += day.Sum(x => x.Units);
                    if (total < 0) throw new BusinessException("Lượng hoàn đã được xuất lại. Hủy các phiếu xuất liên quan trước.");
                }
            }
            await CheckBalanceChange(entity.CompanyId, entity.Original.PartnerId, true, entity.Date, -entity.Amount);
            entity.Voided = true; entity.VoidedBy = access.Actor; entity.VoidedAt = DateTime.UtcNow; entity.VoidReason = reason.Trim();
            access.Log($"Điện tử: hủy khoản trả/giảm #{id}: {reason.Trim()}"[..Math.Min(230, $"Điện tử: hủy khoản trả/giảm #{id}: {reason.Trim()}".Length)], entity.CompanyId);
            await db.SaveChangesAsync();
            await commissions.Synchronize(entity.CompanyId, entity.Original.PartnerId);
            await transaction.CommitAsync();
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
