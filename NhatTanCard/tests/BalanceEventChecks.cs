using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Controllers;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class BalanceEventChecks
{
    static void Check(bool valid, string message) { if (!valid) throw new Exception(message); Console.WriteLine("PASS balance events: " + message); }
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope(); var sp = scope.ServiceProvider;
        var context = new DefaultHttpContext { RequestServices = sp, User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.Name, "balance-event-checks"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests")) };
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var db = sp.GetRequiredService<CardDb>(); var company = new Company { Name = "Balance event company" };
        db.Companies.Add(company); await db.SaveChangesAsync();
        var first = new ElectronicPartner { CompanyId = company.Id, Code = "BE1", Name = "Balance account 1", Kind = PartnerKind.Customer };
        var second = new ElectronicPartner { CompanyId = company.Id, Code = "BE2", Name = "Balance account 2", Kind = PartnerKind.Customer };
        db.AddRange(first, second); await db.SaveChangesAsync();
        var at = DateTime.UtcNow.AddHours(-2);
        var records = new List<ElectronicFund> {
            new() { CompanyId = company.Id, PartnerId = first.Id, Outgoing = true, Kind = ElectronicFundKind.Opening, Date = Ledger.Today.AddDays(-1), Amount = 1000m, CreatedAt = at, RequestKey = Guid.NewGuid() },
            new() { CompanyId = company.Id, PartnerId = second.Id, Outgoing = true, Kind = ElectronicFundKind.Opening, Date = Ledger.Today.AddDays(-1), Amount = 2000m, CreatedAt = at, RequestKey = Guid.NewGuid() }
        };
        for (var i = 0; i < 42; i++) records.Add(new ElectronicFund { CompanyId = company.Id, PartnerId = i % 2 == 0 ? first.Id : second.Id,
            Outgoing = true, Kind = ElectronicFundKind.Deposit, Date = Ledger.Today, Amount = i + 1, CreatedAt = at.AddSeconds(i + 1), Voided = i == 7, RequestKey = Guid.NewGuid() });
        db.ElectronicFunds.AddRange(records); await db.SaveChangesAsync();
        var controller = ActivatorUtilities.CreateInstance<ElectronicCardsController>(sp);
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        async Task<ElectronicPage> Page(int page, int? partner = null) => (ElectronicPage)((ViewResult)await controller.Funds(company.Id, null,
            page: page, outgoing: true, partner: partner, from: Ledger.Today, to: Ledger.Today)).Model!;
        var page1 = await Page(1); var page2 = await Page(2);
        var all = page1.BalanceEvents.Concat(page2.BalanceEvents).ToList();
        Check(page1.BalanceEvents.Count == 30 && page1.More && page2.BalanceEvents.Count == 12 && !page2.More,
            "balance history retains pagination across mixed accounts");
        Check(all.All(x => x.BalanceBefore + x.EffectiveAmount == x.BalanceAfter), "each row satisfies opening plus change equals closing");
        foreach (var partner in new[] { first, second })
        {
            var account = all.Where(x => x.PartnerId == partner.Id).ToArray();
            var opening = partner.Id == first.Id ? 1000m : 2000m;
            var expected = records.Where(x => x.PartnerId == partner.Id && !x.Voided).Sum(x => x.Amount);
            Check(account[0].BalanceAfter == expected && account[^1].BalanceBefore == opening &&
                account.Zip(account.Skip(1)).All(pair => pair.First.BalanceBefore == pair.Second.BalanceAfter),
                "account balances include prior-period opening and remain continuous across pages: " + partner.Code);
        }
        var cancelled = all.Single(x => x.Voided);
        Check(cancelled.Amount == 8m && cancelled.EffectiveAmount == 0 && cancelled.BalanceBefore == cancelled.BalanceAfter,
            "cancelled fund keeps its original amount but does not change the balance");
        var filtered = await Page(1, first.Id);
        Check(filtered.BalanceEvents.Count == 21 && filtered.BalanceEvents.All(x => x.BalanceAfter == all.Single(y => y.Fund!.Id == x.Fund!.Id).BalanceAfter),
            "partner filtering leaves historical per-account balances unchanged");
    }
}
