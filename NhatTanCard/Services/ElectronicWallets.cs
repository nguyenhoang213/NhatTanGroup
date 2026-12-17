using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public sealed partial class ElectronicCards
{
    public async Task<ElectronicHistory> History(int company, int partner, bool outgoing, DateOnly from, DateOnly to, int page)
    {
        await Require(company);
        if (from.Year < 2000 || to.Year > 2099 || from > to) throw new BusinessException("Khoảng thời gian không hợp lệ.");
        var owner = await db.ElectronicPartners.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == company && x.Id == partner)
            ?? throw new BusinessException("Đối tác không thuộc công ty.");
        var funds = db.ElectronicFunds.AsNoTracking().Where(x => x.CompanyId == company && x.PartnerId == partner && x.Outgoing == outgoing)
            .Select(x => new { x.Id, Source = 0, x.Date, Number = "TIEN-" + x.Id, Type = (int)x.Kind, Delta = x.Amount,
                DocumentId = (int?)null, FundId = (int?)x.Id, x.Note, x.Voided });
        var documents = db.ElectronicDocuments.AsNoTracking().Where(x => x.CompanyId == company && x.PartnerId == partner && x.Outgoing == outgoing && x.Status != ElectronicDocumentStatus.Draft)
            .Select(x => new { x.Id, Source = 1, x.Date, x.Number, Type = 10,
                Delta = -x.Lines.Sum(l => outgoing ? l.Revenue : l.Cost), DocumentId = (int?)x.Id, FundId = (int?)null, x.Note, Voided = x.Status == ElectronicDocumentStatus.Voided });
        var returns = db.ElectronicReturns.AsNoTracking().Where(x => outgoing && x.CompanyId == company && x.Original.PartnerId == partner)
            .Select(x => new { x.Id, Source = 2, x.Date, Number = "GIAM-" + x.Id, Type = 11, Delta = x.Amount,
                DocumentId = (int?)x.Original.DocumentId, FundId = (int?)null, Note = x.Reason, x.Voided });
        var query = funds.Concat(documents).Concat(returns).Where(x => x.Date >= from && x.Date <= to)
            .OrderByDescending(x => x.Date).ThenByDescending(x => x.Source).ThenByDescending(x => x.Id);
        page = Math.Clamp(page, 1, 100_000);
        var offset = (page - 1) * 30;
        var skipped = offset == 0 ? 0 : await query.Take(offset).SumAsync(x => x.Voided ? 0 : x.Delta);
        var rows = await query.Skip(offset).Take(31).ToListAsync();
        var balance = await Balance(company, partner, outgoing, to);
        var running = balance - skipped;
        var history = new List<ElectronicHistoryRow>();
        foreach (var row in rows.Take(30))
        {
            var type = row.Type switch { 1 => "Số dư khởi tạo", 2 => "Tiền nạp", 3 => "Hoàn tiền", 4 => "Điều chỉnh", 5 => "Hoa hồng",
                10 => outgoing ? "Xuất điện tử" : "Nhập điện tử", _ => "Trả hàng / giảm giao dịch" };
            history.Add(new ElectronicHistoryRow(row.Date, row.Number, type, row.Delta, row.DocumentId, row.FundId, row.Note, row.Voided, running));
            if (!row.Voided) running -= row.Delta;
        }
        return new ElectronicHistory(company, owner.Name, outgoing, balance, owner.AllowDebt, history, from, to, page, rows.Count > 30);
    }
}
