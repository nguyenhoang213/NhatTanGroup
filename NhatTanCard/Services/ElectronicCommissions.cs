using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public sealed class ElectronicCommissions(CardDb db, Access access, ILedgerLock ledgerLock)
{
    public static int[] Products(CommissionPolicy policy)
    {
        try
        {
            var ids = JsonSerializer.Deserialize<int[]>(policy.ProductIdsJson ?? "[]") ?? [];
            return ids.Length > 0 ? ids : policy.ProductId.HasValue ? [policy.ProductId.Value] : [];
        }
        catch (JsonException) { throw new BusinessException("Danh sách sản phẩm của chính sách không hợp lệ."); }
    }

    private static bool SameProductScope(CommissionPolicy a, CommissionPolicy b)
    {
        var first = Products(a); var second = Products(b);
        return first.Length > 0 && second.Length > 0 ? first.Intersect(second).Any() : first.Length == 0 && second.Length == 0 && a.CarrierId == b.CarrierId;
    }
    public async Task Require(int company, string permission = "commission.view")
    {
        if (company <= 0 || !await access.Has("commission.view", company) || !await access.Has(permission, company))
            throw new UnauthorizedAccessException();
        if (!await db.Companies.AnyAsync(x => x.Id == company)) throw new BusinessException("Công ty không tồn tại.");
    }

    public static List<CommissionTier> Tiers(string json)
    {
        if (json.Length > 20000) throw new BusinessException("Tối đa 50 mốc hoa hồng.");
        try
        {
            var tiers = JsonSerializer.Deserialize<List<CommissionTier>>(json, Ledger.Json);
            if (tiers == null || tiers.Count is < 1 or > 50 || tiers.Any(x => x == null || x.Threshold < 0 || x.Threshold > ElectronicCards.MaxAmount ||
                !Money.ValidRate(x.Rate)) || tiers.Select(x => x.Threshold).Distinct().Count() != tiers.Count)
                throw new BusinessException("Mốc doanh số không âm, không trùng; tỷ lệ từ 0 đến 100%.");
            return tiers.OrderBy(x => x.Threshold).ToList();
        }
        catch (JsonException) { throw new BusinessException("Dữ liệu mốc hoa hồng không hợp lệ."); }
    }

    public static decimal Reward(decimal basis, CommissionPolicy policy)
    {
        if (basis <= 0 || policy.Mode == CommissionMode.Manual) return 0;
        if (policy.Mode == CommissionMode.Fixed) return Money.Round(basis * policy.Rate / 100);
        var tiers = Tiers(policy.Tiers);
        if (!policy.Progressive) return Money.Round(basis * (tiers.LastOrDefault(x => x.Threshold <= basis)?.Rate ?? 0) / 100);
        decimal amount = 0;
        for (var i = 0; i < tiers.Count; i++)
        {
            var width = Math.Max(0, Math.Min(basis, i + 1 < tiers.Count ? tiers[i + 1].Threshold : basis) - tiers[i].Threshold);
            amount += width * tiers[i].Rate / 100;
        }
        return Money.Round(amount);
    }

    public static CommissionCalculation Calculate(List<CommissionSource> sources, List<CommissionPolicy> policies)
    {
        var selected = new List<(CommissionSource Source, CommissionPolicy Policy, int Bucket)>();
        foreach (var source in sources)
        {
            var eligible = policies.Where(x => x.Active && x.CompanyId == source.CompanyId && x.From <= source.Date &&
                (x.To == null || x.To >= source.Date) && (x.CustomerId == null || x.CustomerId == source.CustomerId) &&
                (Products(x).Length == 0 || Products(x).Contains(source.ProductId)) && (x.CarrierId == null || x.CarrierId == source.CarrierId))
                .Select(x => new { Policy = x, Rank = (x.CustomerId.HasValue ? 100 : 0) + (Products(x).Length > 0 ? 20 : x.CarrierId.HasValue ? 10 : 0) })
                .OrderByDescending(x => x.Rank).ToList();
            if (eligible.Count == 0) continue;
            if (eligible.Count > 1 && eligible[0].Rank == eligible[1].Rank) throw new BusinessException("Có chính sách hoa hồng xung đột cùng mức ưu tiên.");
            var policy = eligible[0].Policy;
            selected.Add((source, policy, policy.Period == CommissionPeriod.Monthly ? source.Date.Year * 12 + source.Date.Month : 0));
        }
        var result = new List<CommissionContribution>();
        result.AddRange(sources.Where(x => !selected.Any(s => s.Source.Id == x.Id)).Select(x =>
            new CommissionContribution(x.Id, 0, x.Date, x.Number, x.Product, x.Nominal, x.Revenue, 0)));
        foreach (var group in selected.GroupBy(x => (x.Source.CompanyId, x.Source.CustomerId, x.Policy.Id, x.Bucket)))
        {
            var policy = group.First().Policy;
            var items = group.OrderBy(x => x.Source.Id).ToList();
            decimal Basis(CommissionSource source) => policy.Basis == CommissionBasis.Nominal ? source.Nominal : source.Revenue;
            var totalBasis = items.Sum(x => Basis(x.Source));
            var reward = Reward(totalBasis, policy);
            decimal distributed = 0;
            decimal cumulative = 0;
            for (var i = 0; i < items.Count; i++)
            {
                var source = items[i].Source;
                cumulative += Basis(source);
                var amount = i == items.Count - 1 ? reward - distributed : totalBasis <= 0 ? 0 : Money.Round(reward * cumulative / totalBasis) - distributed;
                distributed += amount;
                result.Add(new CommissionContribution(source.Id, policy.Id, source.Date, source.Number, source.Product, source.Nominal, source.Revenue, amount));
            }
        }
        return new CommissionCalculation(sources.Sum(x => x.Nominal), sources.Sum(x => x.Revenue), result.Sum(x => x.Commission), result);
    }

    public async Task<List<CommissionSource>> Sources(int[] scope, DateOnly from, DateOnly to, int? customer = null)
    {
        var query = db.ElectronicTrades.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Outgoing && x.Posted && !x.Voided && x.Date >= from && x.Date <= to);
        if (customer.HasValue) query = query.Where(x => x.PartnerId == customer);
        var rows = await query.Include(x => x.Document).Include(x => x.Product).ToListAsync();
        var ids = rows.Select(x => x.Id).ToArray();
        var returned = await db.ElectronicReturns.AsNoTracking().Where(x => ids.Contains(x.OriginalId) && !x.Voided)
            .GroupBy(x => x.OriginalId).Select(g => new { Id = g.Key, Nominal = g.Sum(x => x.Nominal), Revenue = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.Id);
        return rows.Select(x => new CommissionSource(x.Id, x.CompanyId, x.PartnerId, x.ProductId, x.Product.CarrierId, x.Date,
            Math.Max(x.Nominal - (returned.GetValueOrDefault(x.Id)?.Nominal ?? 0), 0),
            Math.Max(x.Revenue - (returned.GetValueOrDefault(x.Id)?.Revenue ?? 0), 0), x.Document?.Number ?? $"EX-{x.Id}", x.Product.Label)).ToList();
    }

    public async Task<int> SavePolicy(CommissionPolicyInput input)
    {
        await Require(input.CompanyId, "commission.policy");
        var selected = input.ProductIds.Concat(input.ProductId.HasValue ? [input.ProductId.Value] : Array.Empty<int>()).Distinct().ToArray();
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 150 || input.From.Year is < 2000 or > 2099 || input.To < input.From ||
            !Enum.IsDefined(input.Basis) || !Enum.IsDefined(input.Mode) || !Enum.IsDefined(input.Period) || !Money.ValidRate(input.Rate) ||
            selected.Length > 200 || selected.Any(x => x <= 0) || selected.Length > 0 && input.CarrierId.HasValue) throw new BusinessException("Kiểm tra tên, phạm vi, ngày và tỷ lệ chính sách.");
        if (input.CustomerId.HasValue && !await db.ElectronicPartners.AnyAsync(x => x.Id == input.CustomerId && x.CompanyId == input.CompanyId && (x.Kind & PartnerKind.Customer) != 0))
            throw new BusinessException("Khách hàng không thuộc công ty.");
        if (await db.ElectronicProducts.CountAsync(x => selected.Contains(x.Id) && x.CompanyId == input.CompanyId) != selected.Length)
            throw new BusinessException("Sản phẩm không thuộc công ty.");
        if (input.CarrierId.HasValue && !await db.Carriers.AnyAsync(x => x.Id == input.CarrierId)) throw new BusinessException("Nhà mạng không tồn tại.");
        var tiers = input.Mode == CommissionMode.Tiered ? JsonSerializer.Serialize(Tiers(input.Tiers), Ledger.Json) : "[]";
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        var existing = input.Id == 0 ? null : (await db.CommissionPolicies.SingleOrDefaultAsync(x => x.Id == input.Id)
            ?? throw new BusinessException("Không tìm thấy chính sách."));
        if (existing != null)
        {
            await Require(existing.CompanyId, "commission.policy");
            if (existing.CompanyId != input.CompanyId) throw new BusinessException("Không đổi công ty của chính sách đã tạo.");
            CheckVersion(existing.Version, input.Version);
        }
        var candidate = new CommissionPolicy { ProductIdsJson = JsonSerializer.Serialize(selected), CarrierId = input.CarrierId };
        var overlapping = await db.CommissionPolicies.AsNoTracking().Where(x => x.Id != input.Id && x.CompanyId == input.CompanyId && x.Active && x.CustomerId == input.CustomerId &&
            (x.To == null || x.To >= input.From) && (input.To == null || x.From <= input.To)).ToListAsync();
        if ((existing == null || existing.Active) && overlapping.Any(x => SameProductScope(x, candidate)))
            throw new BusinessException("Đã có chính sách cùng phạm vi chồng thời gian. Ngừng chính sách cũ hoặc chọn khoảng khác.");
        var policy = existing ?? new CommissionPolicy { CompanyId = input.CompanyId, CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow };
        if (existing != null) access.Log($"Hoa hồng: trước sửa #{policy.Id}, {policy.Name}, {policy.Rate}%, {policy.From:yyyy-MM-dd}–{policy.To:yyyy-MM-dd}, cơ sở {policy.Basis}, hình thức {policy.Mode}", input.CompanyId);
        policy.Name = input.Name.Trim(); policy.CustomerId = input.CustomerId;
        policy.ProductId = selected.Length == 1 ? selected[0] : null; policy.ProductIdsJson = JsonSerializer.Serialize(selected);
        policy.CarrierId = input.CarrierId; policy.From = input.From; policy.To = input.To; policy.Basis = input.Basis;
        policy.Mode = input.Mode; policy.Period = input.Period; policy.Rate = input.Rate; policy.Progressive = input.Progressive; policy.Tiers = tiers;
        if (existing == null) db.CommissionPolicies.Add(policy);
        access.Log("Hoa hồng: " + (existing == null ? "thêm" : "sửa") + " chính sách #" + policy.Id + " " + policy.Name, input.CompanyId);
        await db.SaveChangesAsync(); await transaction.CommitAsync(); return policy.Id;
    }

    public async Task PolicyActive(int id, bool active, string version)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        var policy = await db.CommissionPolicies.SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessException("Không tìm thấy chính sách.");
        await Require(policy.CompanyId, "commission.policy");
        CheckVersion(policy.Version, version);
        var others = active ? await db.CommissionPolicies.AsNoTracking().Where(x => x.Id != id && x.CompanyId == policy.CompanyId && x.Active &&
            x.CustomerId == policy.CustomerId && (x.To == null || x.To >= policy.From) && (policy.To == null || x.From <= policy.To)).ToListAsync() : [];
        if (others.Any(x => SameProductScope(x, policy)))
            throw new BusinessException("Có chính sách khác cùng phạm vi chồng thời gian.");
        policy.Active = active; access.Log($"Hoa hồng: chính sách #{id}, hoạt động = {active}", policy.CompanyId);
        await db.SaveChangesAsync(); await transaction.CommitAsync();
    }

    private static void CheckVersion(byte[] value, string version)
    {
        try { if (!value.SequenceEqual(Convert.FromBase64String(version))) throw new FormatException(); }
        catch (FormatException) { throw new BusinessException("Dữ liệu đã thay đổi. Tải lại trang."); }
    }

    private IQueryable<CommissionAdjustment> Pending(int company, int customer, DateOnly from, DateOnly to) =>
        db.CommissionAdjustments.Where(x => x.CompanyId == company && x.CustomerId == customer && x.AppliedSettlementId == null &&
            (x.SourceSettlementId != null ? x.Date <= to : x.PeriodFrom >= from && x.PeriodTo <= to));

    public async Task Adjust(int company, int customer, DateOnly from, DateOnly to, decimal amount, string reason, Guid requestKey)
    {
        await Require(company, "commission.adjust"); CheckPeriod(from, to);
        if (amount == 0 || Math.Abs(amount) > ElectronicCards.MaxAmount || Money.Round(amount) != amount ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 500 || requestKey == Guid.Empty) throw new BusinessException("Nhập số tiền điều chỉnh hợp lệ và lý do.");
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        if (!await db.ElectronicPartners.AnyAsync(x => x.Id == customer && x.CompanyId == company && (x.Kind & PartnerKind.Customer) != 0))
            throw new BusinessException("Khách hàng không thuộc công ty.");
        if (await db.CommissionSettlements.AnyAsync(x => x.CompanyId == company && x.CustomerId == customer && x.From <= to && x.To >= from))
            throw new BusinessException("Kỳ đã chốt. Ghi khoản điều chỉnh vào kỳ chưa chốt tiếp theo.");
        if (await db.CommissionAdjustments.AnyAsync(x => x.CompanyId == company && x.RequestKey == requestKey)) throw new BusinessException("Khoản điều chỉnh đã ghi.");
        db.CommissionAdjustments.Add(new CommissionAdjustment { CompanyId = company, CustomerId = customer, RequestKey = requestKey,
            Date = Ledger.Today, PeriodFrom = from, PeriodTo = to, Amount = amount, Reason = reason.Trim(), CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow });
        access.Log($"Hoa hồng: điều chỉnh khách #{customer}, {amount}: {reason}"[..Math.Min(230, $"Hoa hồng: điều chỉnh khách #{customer}, {amount}: {reason}".Length)], company);
        await db.SaveChangesAsync(); await transaction.CommitAsync();
    }

    public static void CheckPeriod(DateOnly from, DateOnly to)
    {
        if (from.Year < 2000 || to.Year > 2099 || from > to || to.DayNumber - from.DayNumber > 3660)
            throw new BusinessException("Chọn khoảng thời gian hợp lệ, tối đa 10 năm.");
    }

    public async Task<List<CommissionSummary>> Summary(int[] scope, DateOnly from, DateOnly to)
    {
        CheckPeriod(from, to);
        foreach (var company in scope) await Require(company);
        var sources = await Sources(scope, from, to);
        var policies = await db.CommissionPolicies.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Active && x.From <= to && (x.To == null || x.To >= from)).ToListAsync();
        var customers = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && (x.Kind & PartnerKind.Customer) != 0).OrderBy(x => x.Name).ToListAsync();
        var companies = await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        var closed = await db.CommissionSettlements.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.From <= to && x.To >= from).ToListAsync();
        var result = new List<CommissionSummary>();
        foreach (var customer in customers)
        {
            var matching = closed.Where(x => x.CompanyId == customer.CompanyId && x.CustomerId == customer.Id).ToList();
            var exact = matching.SingleOrDefault(x => x.From == from && x.To == to);
            if (matching.Count > 0)
            {
                var ids = matching.Select(x => x.Id).ToArray();
                var paid = await db.CommissionPayments.Where(x => ids.Contains(x.SettlementId)).SumAsync(x => x.Amount);
                var lines = matching.SelectMany(x => JsonSerializer.Deserialize<List<CommissionContribution>>(x.TransactionSnapshot, Ledger.Json) ?? []).Where(x => x.Date >= from && x.Date <= to).ToList();
                var partial = matching.Any(x => x.From < from || x.To > to);
                var openSources = sources.Where(x => x.CompanyId == customer.CompanyId && x.CustomerId == customer.Id && !matching.Any(s => s.From <= x.Date && s.To >= x.Date)).ToList();
                var open = Calculate(openSources, policies);
                var pending = exact == null ? await Pending(customer.CompanyId, customer.Id, from, to).SumAsync(x => x.Amount) : 0;
                result.Add(new CommissionSummary(customer.CompanyId, companies[customer.CompanyId], customer.Id, customer.Name,
                    exact?.Nominal ?? lines.Sum(x => x.Nominal) + open.Nominal,
                    exact?.Revenue ?? lines.Sum(x => x.Revenue) + open.Revenue,
                    exact?.Automatic ?? lines.Sum(x => x.Commission) + open.Automatic,
                    exact?.Adjustment ?? matching.Where(x => x.To >= from && x.To <= to).Sum(x => x.Adjustment) + pending,
                    partial ? 0 : paid, exact?.Id, exact == null, lines.Concat(open.Lines).ToList(), partial, ids));
                continue;
            }
            var calculation = Calculate(sources.Where(x => x.CompanyId == customer.CompanyId && x.CustomerId == customer.Id).ToList(), policies);
            var adjustment = await Pending(customer.CompanyId, customer.Id, from, to).SumAsync(x => x.Amount);
            result.Add(new CommissionSummary(customer.CompanyId, companies[customer.CompanyId], customer.Id, customer.Name,
                calculation.Nominal, calculation.Revenue, calculation.Automatic, adjustment, 0, null, false, calculation.Lines));
        }
        return result;
    }

    public async Task<int> Close(int company, int customer, DateOnly from, DateOnly to, Guid requestKey)
    {
        await Require(company, "commission.close"); CheckPeriod(from, to);
        if (to > Ledger.Today || requestKey == Guid.Empty) throw new BusinessException("Chỉ chốt đến ngày hiện tại với mã yêu cầu hợp lệ.");
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        try
        {
            if (!await db.ElectronicPartners.AnyAsync(x => x.Id == customer && x.CompanyId == company && (x.Kind & PartnerKind.Customer) != 0))
                throw new BusinessException("Khách hàng không thuộc công ty.");
            if (await db.CommissionSettlements.AnyAsync(x => x.CompanyId == company &&
                (x.RequestKey == requestKey || x.CustomerId == customer && x.From <= to && x.To >= from)))
                throw new BusinessException("Kỳ đã chốt hoặc chồng thời gian với kỳ đã chốt.");
            var policies = await db.CommissionPolicies.AsNoTracking().Where(x => x.CompanyId == company && x.Active && x.From <= to && (x.To == null || x.To >= from)).ToListAsync();
            var calculation = Calculate(await Sources([company], from, to, customer), policies);
            var adjustments = await Pending(company, customer, from, to).ToListAsync();
            var manual = adjustments.Sum(x => x.Amount);
            if (calculation.Automatic + manual < 0) throw new BusinessException("Khoản giảm lớn hơn hoa hồng kỳ này. Giữ khoản giảm để bù vào kỳ có hoa hồng đủ.");
            var snapshotLines = calculation.Lines.ToList();
            var genericAdjustment = adjustments.Where(x => !x.SourceSettlementId.HasValue).Sum(x => x.Amount);
            var totalRevenue = snapshotLines.Sum(x => x.Revenue);
            decimal cumulativeRevenue = 0, allocated = 0;
            for (var i = 0; i < snapshotLines.Count; i++)
            {
                var line = snapshotLines[i]; cumulativeRevenue += line.Revenue;
                var share = totalRevenue <= 0 ? 0 : i == snapshotLines.Count - 1 ? genericAdjustment - allocated : Money.Round(genericAdjustment * cumulativeRevenue / totalRevenue) - allocated;
                allocated += share; snapshotLines[i] = line with { Adjustment = share };
            }
            foreach (var correction in adjustments.Where(x => x.SourceSettlementId.HasValue))
                snapshotLines.AddRange((JsonSerializer.Deserialize<List<CommissionContribution>>(correction.TransactionSnapshot, Ledger.Json) ?? [])
                    .Select(x => x with { Commission = 0, Adjustment = x.Commission, Nominal = 0, Revenue = 0, Date = correction.Date }));
            var settlement = new CommissionSettlement { CompanyId = company, CustomerId = customer, From = from, To = to, RequestKey = requestKey,
                Nominal = calculation.Nominal, Revenue = calculation.Revenue, Automatic = calculation.Automatic, Adjustment = manual,
                PolicySnapshot = JsonSerializer.Serialize(policies, Ledger.Json), TransactionSnapshot = JsonSerializer.Serialize(snapshotLines, Ledger.Json),
                ClosedBy = access.Actor, ClosedAt = DateTime.UtcNow };
            db.CommissionSettlements.Add(settlement);
            foreach (var adjustment in adjustments) adjustment.AppliedSettlement = settlement;
            access.Log($"Hoa hồng: chốt khách #{customer}, {from:dd/MM/yyyy}–{to:dd/MM/yyyy}, {calculation.Automatic + manual}", company);
            await db.SaveChangesAsync(); await transaction.CommitAsync(); return settlement.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    // Runs inside the transaction that changes a posted sale. Settlements and payments remain immutable.
    public async Task Synchronize(int company, int customer)
    {
        var settlements = await db.CommissionSettlements.AsNoTracking().Where(x => x.CompanyId == company && x.CustomerId == customer).ToListAsync();
        foreach (var settlement in settlements)
        {
            var policies = JsonSerializer.Deserialize<List<CommissionPolicy>>(settlement.PolicySnapshot, Ledger.Json) ?? [];
            var expected = Calculate(await Sources([company], settlement.From, settlement.To, customer), policies);
            var prior = await db.CommissionAdjustments.Where(x => x.SourceSettlementId == settlement.Id).SumAsync(x => x.Amount);
            var delta = Money.Round(expected.Automatic - settlement.Automatic - prior);
            if (delta == 0) continue;
            var originalLines = JsonSerializer.Deserialize<List<CommissionContribution>>(settlement.TransactionSnapshot, Ledger.Json) ?? [];
            var earlier = await db.CommissionAdjustments.AsNoTracking().Where(x => x.SourceSettlementId == settlement.Id).Select(x => x.TransactionSnapshot).ToListAsync();
            var earlierLines = earlier.SelectMany(x => JsonSerializer.Deserialize<List<CommissionContribution>>(x, Ledger.Json) ?? []).ToList();
            var ids = expected.Lines.Select(x => x.TradeId).Union(originalLines.Select(x => x.TradeId)).Union(earlierLines.Select(x => x.TradeId));
            var correctionLines = new List<CommissionContribution>();
            foreach (var id in ids)
            {
                var change = expected.Lines.Where(x => x.TradeId == id).Sum(x => x.Commission) - originalLines.Where(x => x.TradeId == id).Sum(x => x.Commission) - earlierLines.Where(x => x.TradeId == id).Sum(x => x.Commission);
                if (change == 0) continue;
                var reference = expected.Lines.FirstOrDefault(x => x.TradeId == id) ?? originalLines.FirstOrDefault(x => x.TradeId == id) ?? earlierLines.Last(x => x.TradeId == id);
                correctionLines.Add(reference with { Date = Ledger.Today, Nominal = 0, Revenue = 0, Commission = change, Adjustment = 0 });
            }
            db.CommissionAdjustments.Add(new CommissionAdjustment { CompanyId = company, CustomerId = customer, RequestKey = Guid.NewGuid(),
                Date = Ledger.Today, SourceSettlementId = settlement.Id, Amount = delta,
                TransactionSnapshot = JsonSerializer.Serialize(correctionLines, Ledger.Json),
                Reason = $"Điều chỉnh tự động kỳ #{settlement.Id} do biến động phiếu xuất/trả hàng sau chốt", CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow });
            access.Log($"Hoa hồng: điều chỉnh kỳ #{settlement.Id}, {delta}", company);
            await db.SaveChangesAsync();
        }
    }

    public async Task<int> Pay(int settlementId, decimal amount, CommissionPaymentMode mode, DateOnly date, string? reference, string? note, Guid requestKey, string version)
    {
        if (amount <= 0 || amount > ElectronicCards.MaxAmount || Money.Round(amount) != amount || !Enum.IsDefined(mode) ||
            date > Ledger.Today || date.Year < 2000 || reference?.Length > 100 || note?.Length > 500 || requestKey == Guid.Empty)
            throw new BusinessException("Kiểm tra số tiền, ngày và hình thức chi trả.");
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        try
        {
            var settlement = await db.CommissionSettlements.SingleOrDefaultAsync(x => x.Id == settlementId) ?? throw new BusinessException("Không tìm thấy kỳ đã chốt.");
            await Require(settlement.CompanyId, "commission.pay");
            CheckVersion(settlement.Version, version);
            if (date < settlement.To) throw new BusinessException("Ngày chi trả không được trước ngày cuối kỳ đã chốt.");
            if (await db.CommissionPayments.AnyAsync(x => x.CompanyId == settlement.CompanyId && x.RequestKey == requestKey)) throw new BusinessException("Lệnh chi này đã ghi nhận.");
            var paid = await db.CommissionPayments.Where(x => x.SettlementId == settlementId).SumAsync(x => x.Amount);
            if (amount > settlement.Automatic + settlement.Adjustment - paid) throw new BusinessException("Số tiền chi vượt hoa hồng còn phải trả.");
            var payment = new CommissionPayment { CompanyId = settlement.CompanyId, SettlementId = settlementId, RequestKey = requestKey,
                Date = date, Mode = mode, Amount = amount, Reference = reference?.Trim() ?? "", Note = note?.Trim() ?? "", CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow };
            if (mode == CommissionPaymentMode.CustomerBalance)
            {
                payment.Fund = new ElectronicFund { CompanyId = settlement.CompanyId, PartnerId = settlement.CustomerId, Outgoing = true,
                    Kind = ElectronicFundKind.Commission, Date = date, Amount = amount, RequestKey = requestKey,
                    Reference = $"HH-{settlementId}", Note = "Cộng số dư từ chi trả hoa hồng", CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow };
            }
            db.CommissionPayments.Add(payment);
            settlement.PaymentCount++;
            access.Log($"Hoa hồng: chi kỳ #{settlementId}, {amount}, {mode}", settlement.CompanyId);
            await db.SaveChangesAsync(); await transaction.CommitAsync(); return payment.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task<CommissionFinance> Finance(int[] scope, DateOnly from, DateOnly to)
    {
        foreach (var company in scope) await Require(company);
        var closed = await db.CommissionSettlements.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).ToListAsync();
        var facts = new List<CommissionFinanceFact>();
        foreach (var settlement in closed)
        {
            var lines = JsonSerializer.Deserialize<List<CommissionContribution>>(settlement.TransactionSnapshot, Ledger.Json) ?? [];
            facts.AddRange(lines.Where(x => x.Date >= from && x.Date <= to).Select(x =>
                new CommissionFinanceFact(settlement.CompanyId, settlement.CustomerId, x.TradeId, x.Date, 0, x.Commission)));
            if (settlement.To >= from && settlement.To <= to)
            {
                facts.AddRange(lines.Where(x => x.Adjustment != 0).Select(x => new CommissionFinanceFact(settlement.CompanyId,
                    settlement.CustomerId, x.TradeId, settlement.To, 0, x.Adjustment)));
                var unallocated = settlement.Adjustment - lines.Sum(x => x.Adjustment);
                if (unallocated != 0) facts.Add(new CommissionFinanceFact(settlement.CompanyId, settlement.CustomerId, null, settlement.To, 0, unallocated));
            }
        }
        var sources = (await Sources(scope, from, to)).Where(x => !closed.Any(s => s.CompanyId == x.CompanyId && s.CustomerId == x.CustomerId && s.From <= x.Date && s.To >= x.Date)).ToList();
        var policies = await db.CommissionPolicies.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Active && x.From <= to && (x.To == null || x.To >= from)).ToListAsync();
        var calculation = Calculate(sources, policies);
        var byId = sources.ToDictionary(x => x.Id);
        facts.AddRange(calculation.Lines.Select(x => new CommissionFinanceFact(byId[x.TradeId].CompanyId, byId[x.TradeId].CustomerId, x.TradeId, x.Date, x.Commission, 0)));
        var pending = await db.CommissionAdjustments.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.AppliedSettlementId == null &&
            (x.SourceSettlementId != null ? x.Date >= from && x.Date <= to : x.PeriodTo >= from && x.PeriodTo <= to)).ToListAsync();
        foreach (var adjustment in pending)
        {
            var lines = JsonSerializer.Deserialize<List<CommissionContribution>>(adjustment.TransactionSnapshot, Ledger.Json) ?? [];
            var date = adjustment.SourceSettlementId.HasValue ? adjustment.Date : adjustment.PeriodTo!.Value;
            if (lines.Count == 0) facts.Add(new CommissionFinanceFact(adjustment.CompanyId, adjustment.CustomerId, null, date, adjustment.Amount, 0));
            else facts.AddRange(lines.Select(x => new CommissionFinanceFact(adjustment.CompanyId, adjustment.CustomerId, x.TradeId, date, x.Commission, 0)));
        }
        var paid = await db.CommissionPayments.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Date >= from && x.Date <= to).SumAsync(x => x.Amount);
        var ids = closed.Where(x => x.To <= to).Select(x => x.Id).ToArray();
        var outstanding = closed.Where(x => x.To <= to).Sum(x => x.Automatic + x.Adjustment) -
            await db.CommissionPayments.Where(x => ids.Contains(x.SettlementId) && x.Date <= to).SumAsync(x => x.Amount);
        return new CommissionFinance(facts, paid, Math.Max(outstanding, 0));
    }
}
