using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;

namespace NhatTanCard.Services;

public sealed partial class ElectronicCards
{
    // Keep old financial lines and lot allocations as history; only the current revision participates in balances/reports.
    private async Task ArchivePosting(params ElectronicDocument[] documents)
    {
        var ids = documents.SelectMany(x => x.Lines).Select(x => x.Id).ToArray();
        var saleIds = documents.Where(x => x.Outgoing).SelectMany(x => x.Lines).Select(x => x.Id).ToArray();
        foreach (var d in documents)
        {
            await Require(d.CompanyId, true);
            if (!await access.Has("electronic.confirm", d.CompanyId)) throw new UnauthorizedAccessException();
            if (d.Status != ElectronicDocumentStatus.Posted) throw new BusinessException("Chỉ sửa phiếu đang ghi sổ.");
        }
        if (await db.ElectronicReturns.AnyAsync(x => ids.Contains(x.OriginalId)))
            throw new BusinessException("Phiếu đã có chứng từ trả/giảm. Dùng điều chỉnh để giữ đúng lịch sử liên quan.");
        if (await db.ElectronicAllocations.AnyAsync(x => ids.Contains(x.PurchaseId) && !saleIds.Contains(x.SaleId) && x.Sale.Posted && !x.Sale.Voided))
            throw new BusinessException("Phiếu nhập đã được phiếu xuất khác sử dụng. Sửa hoặc hủy các phiếu liên quan trước.");
        foreach (var d in documents)
        {
            foreach (var line in d.Lines) line.Superseded = true;
            d.Status = ElectronicDocumentStatus.Draft;
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private void AttachPrepared(IEnumerable<ElectronicTrade> lines)
    {
        foreach (var line in lines)
        {
            var tracked = db.ElectronicProducts.Local.FirstOrDefault(x => x.Id == line.ProductId);
            if (tracked != null) line.Product = tracked;
            else db.Entry(line.Product).State = EntityState.Unchanged;
        }
    }

    private async Task<decimal> ReplacedDebit(int id, int company, int partner, bool outgoing)
    {
        return await db.ElectronicTrades.AsNoTracking().Where(x => x.DocumentId == id && x.CompanyId == company && x.PartnerId == partner &&
            x.Outgoing == outgoing && x.Posted && !x.Voided).SumAsync(x => outgoing ? x.Revenue : x.Cost);
    }
}
