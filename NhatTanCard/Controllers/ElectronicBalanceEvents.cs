using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

public partial class ElectronicCardsController
{
    private async Task LoadBalanceEvents(ElectronicPage model, int[] scope, int? partner, bool outgoing)
    {
        var funds = db.ElectronicFunds.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Outgoing == outgoing &&
            x.Date < model.To && (!partner.HasValue || x.PartnerId == partner));
        var documents = db.ElectronicDocuments.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Outgoing == outgoing && x.PostedAt != null &&
            x.Date < model.To && (!partner.HasValue || x.PartnerId == partner));
        var returns = db.ElectronicReturns.AsNoTracking().Where(x => outgoing && scope.Contains(x.CompanyId) && x.Original.Posted &&
            x.Date < model.To && (!partner.HasValue || x.Original.PartnerId == partner));
        var timeline = funds.Select(x => new { x.Date, At = x.CreatedAt, Source = 0, x.Id, x.CompanyId, x.PartnerId, Delta = x.Voided ? 0m : x.Amount })
            .Concat(documents.Select(x => new { x.Date, At = x.CreatedAt, Source = 1, x.Id, x.CompanyId, PartnerId = x.PartnerId!.Value,
                Delta = x.Status == ElectronicDocumentStatus.Voided ? 0m : -x.Lines.Sum(l => outgoing ? l.Revenue : l.Cost) }))
            .Concat(returns.Select(x => new { x.Date, At = x.CreatedAt, Source = 2, x.Id, x.CompanyId, PartnerId = x.Original.PartnerId,
                Delta = x.Voided || x.Original.Voided ? 0m : x.Amount }));
        var closing = await timeline.GroupBy(x => new { x.CompanyId, x.PartnerId })
            .Select(g => new { g.Key.CompanyId, g.Key.PartnerId, Amount = g.Sum(x => x.Delta) }).ToListAsync();
        var running = closing.ToDictionary(x => (x.CompanyId, x.PartnerId), x => x.Amount);
        var ordered = timeline.Where(x => x.Date >= model.From)
            .OrderByDescending(x => x.Date).ThenByDescending(x => x.At).ThenByDescending(x => x.Source).ThenByDescending(x => x.Id);
        var skip = (model.Page - 1) * 30;
        if (skip > 0)
        {
            var skipped = await ordered.Take(skip).GroupBy(x => new { x.CompanyId, x.PartnerId })
                .Select(g => new { g.Key.CompanyId, g.Key.PartnerId, Amount = g.Sum(x => x.Delta) }).ToListAsync();
            foreach (var account in skipped) running[(account.CompanyId, account.PartnerId)] -= account.Amount;
        }
        var keys = await ordered.Skip(skip).Take(31).ToListAsync();
        model.More = keys.Count > 30; keys = keys.Take(30).ToList();
        var fundIds = keys.Where(x => x.Source == 0).Select(x => x.Id).ToArray();
        var docIds = keys.Where(x => x.Source == 1).Select(x => x.Id).ToArray();
        var returnIds = keys.Where(x => x.Source == 2).Select(x => x.Id).ToArray();
        model.Funds = await funds.Where(x => fundIds.Contains(x.Id)).Include(x => x.Partner).ToListAsync();
        var docs = await documents.Where(x => docIds.Contains(x.Id)).Include(x => x.Partner).Include(x => x.Lines).ToDictionaryAsync(x => x.Id);
        var returned = await returns.Where(x => returnIds.Contains(x.Id)).Include(x => x.Original).ThenInclude(x => x.Partner).Include(x => x.Original).ThenInclude(x => x.Document).ToDictionaryAsync(x => x.Id);
        foreach (var key in keys)
        {
            if (key.Source == 0)
            {
                var f = model.Funds.Single(x => x.Id == key.Id);
                model.BalanceEvents.Add(new(f.Date, f.CompanyId, f.PartnerId, f.Partner.Name, "#" + f.Id,
                    f.Kind switch { ElectronicFundKind.Opening => "Khởi tạo", ElectronicFundKind.Deposit => "Tiền nạp", ElectronicFundKind.Refund => "Hoàn tiền", ElectronicFundKind.Commission => "Hoa hồng", _ => "Điều chỉnh" },
                    f.Amount, f.Reference, f.Note, f.Voided, null, f));
            }
            else if (key.Source == 1)
            {
                var d = docs[key.Id];
                model.BalanceEvents.Add(new(d.Date, d.CompanyId, d.PartnerId!.Value, d.Partner!.Name, d.Number,
                    outgoing ? "Tiền bán hàng" : "Tiền mua hàng", -d.Lines.Sum(x => outgoing ? x.Revenue : x.Cost),
                    d.Reference, d.Note, d.Status == ElectronicDocumentStatus.Voided, d.Id));
            }
            else
            {
                var r = returned[key.Id];
                model.BalanceEvents.Add(new(r.Date, r.CompanyId, r.Original.PartnerId, r.Original.Partner.Name, "Trả/giảm #" + r.Id,
                    "Hoàn do trả/giảm", r.Amount, r.Original.Document.Number, r.Reason, r.Voided || r.Original.Voided, r.Original.DocumentId));
            }
            var account = (key.CompanyId, key.PartnerId);
            var after = running.GetValueOrDefault(account);
            model.BalanceEvents[^1] = model.BalanceEvents[^1] with { BalanceAfter = after, BalanceBefore = after - key.Delta };
            running[account] = after - key.Delta;
        }
    }
}
