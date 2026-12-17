using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;

namespace NhatTanCard.Services;

public partial class Ledger
{
    private async Task<string> PaperRevisionSnapshot(Document d)
    {
        Dictionary<string, object?> Values(object entity)
        {
            var entry = db.Entry(entity);
            return entry.CurrentValues.Properties.ToDictionary(x => x.Name, x => entry.CurrentValues[x.Name]);
        }
        var movements = await db.Movements.Where(x => x.DocumentId == d.Id).ToListAsync();
        return JsonSerializer.Serialize(new { Header = Values(d), Lines = d.Lines.Select(Values), Movements = movements.Select(Values), SeparateDiscount = d.DiscountReconciliation != null }, Json);
    }

    private async Task<Document> RestorePaperPosting(Document d)
    {
        if (d.Kind is not (DocumentKind.Receipt or DocumentKind.Sale)) throw new BusinessException("Chỉ sửa trực tiếp phiếu nhập và xuất. Phiếu chuyển/trả/đảo dùng nghiệp vụ điều chỉnh.");
        if (!await access.Has(Perm.Document(d.Kind, "edit"), d.CompanyId) || !await access.Has(Perm.Document(d.Kind, "confirm"), d.CompanyId)) throw new UnauthorizedAccessException();
        if (await db.Documents.AnyAsync(x => x.OriginalId == d.Id && x.ConfirmedAt != null))
            throw new BusinessException("Phiếu đã có trả hàng hoặc đảo giao dịch. Dùng chứng từ điều chỉnh để giữ đúng liên kết.");
        var moves = await db.Movements.Where(x => x.DocumentId == d.Id).ToListAsync();
        var moveIds = moves.Select(x => x.Id).ToArray();
        if (d.Kind == DocumentKind.Receipt && await db.Movements.AnyAsync(x => x.RootId == d.Id && x.DocumentId != d.Id))
            throw new BusinessException("Lô nhập đã có giao dịch xuất/chuyển. Sửa hoặc đảo các phiếu liên quan trước khi sửa phiếu nhập.");
        var ranges = await db.Ranges.Where(x => moveIds.Contains(x.LastMovementId)).ToListAsync();
        foreach (var move in moves)
        {
            var parts = ranges.Where(x => x.LastMovementId == move.Id).ToList();
            if (parts.Sum(x => x.Quantity) != move.Quantity || parts.Any(x => x.OwnerId != move.ToId))
                throw new BusinessException("Sêri đã có giao dịch tiếp theo. Không thể sửa phiếu này trực tiếp.");
            foreach (var part in parts)
            {
                if (d.Kind == DocumentKind.Receipt) { db.Ranges.Remove(part); continue; }
                var previous = await db.Movements.Include(x => x.Document).Where(x => x.Id < move.Id && x.RootId == move.RootId &&
                    x.ProductId == move.ProductId && x.Width == move.Width && x.Start.CompareTo(part.Start) <= 0 && x.End.CompareTo(part.End) >= 0)
                    .OrderByDescending(x => x.Id).FirstOrDefaultAsync() ?? throw new BusinessException("Không xác định được lô sêri trước khi xuất.");
                part.OwnerId = move.FromId; part.LastMovementId = previous.Id;
                part.AcquisitionId = move.PriorAcquisitionId; part.Received = move.PriorReceived; part.AvailableFrom = previous.Document.Date;
                part.UnitCost = move.PriorUnitCost; part.OriginalUnitCost = move.OriginalUnitCost;
                part.CommissionUnit = move.CommissionUnit; part.OriginalCommissionUnit = move.OriginalCommissionUnit;
            }
        }
        foreach (var move in moves) move.Superseded = true;
        foreach (var line in d.Lines) line.Superseded = true;
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        return await db.Documents.Include(x => x.Lines).Include(x => x.DiscountReconciliation).SingleAsync(x => x.Id == d.Id);
    }
}
