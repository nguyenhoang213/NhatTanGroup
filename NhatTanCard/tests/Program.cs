using System.Security.Claims;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

AppDomain.CurrentDomain.UnhandledException += (_, error) => { Console.Error.WriteLine(error.ExceptionObject); Environment.Exit(1); };
var browser = args.Contains("--browser");
var localCheck = args.Contains("--localhost-check");
var sql = localCheck ? "Server=localhost;Database=NhatTanCard_DB;Integrated Security=True;TrustServerCertificate=True;Application Intent=ReadOnly"
    : Environment.GetEnvironmentVariable("NHATTANCARD_TEST_SQL");
if (sql != null)
{
    var builder = new SqlConnectionStringBuilder(sql);
    if (!localCheck && !builder.InitialCatalog.StartsWith("NhatTanCard_Test_", StringComparison.Ordinal))
        throw new InvalidOperationException("Use a dedicated NhatTanCard_Test_* database.");
}
var root = Directory.GetCurrentDirectory();
var app = CardApplication.Build(new WebApplicationOptions
{
    Args = [],
    ApplicationName = typeof(CardApplication).Assembly.GetName().Name,
    EnvironmentName = "Development",
    ContentRootPath = root,
    WebRootPath = Path.Combine(root, "wwwroot")
}, builder =>
{
    builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("NHATTANCARD_TEST_URL") ?? "http://127.0.0.1:5230");
    var testKeys = Path.Combine(root, "artifacts", "test-keys");
    Directory.CreateDirectory(testKeys);
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(testKeys)).UseEphemeralDataProtectionProvider();
    builder.Logging.ClearProviders().AddConsole().AddFilter("Microsoft", LogLevel.Error);
    builder.Services.RemoveAll<DbContextOptions<CardDb>>();
    builder.Services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<CardDb>>();
    builder.Services.AddDbContext<CardDb>(options =>
    {
        if (sql != null) options.UseSqlServer(sql);
        else options.UseInMemoryDatabase("card-tests").ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
    });
    if (sql == null) builder.Services.AddScoped<ILedgerLock, OfflineLock>();
});

if (localCheck)
{
    await LocalDatabaseChecks.Run(app);
    return;
}

static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
}

static async Task Reject(Func<Task> operation, string message)
{
    try { await operation(); }
    catch (BusinessException) { Check(true, message); return; }
    throw new InvalidOperationException("Accepted invalid operation: " + message);
}

SerialRange interval = new("00000000000000000000000000000001", "00000000000000000000000000000010");
Check(interval.Quantity == 10 && interval.Remainder(new("00000000000000000000000000000003", "00000000000000000000000000000007"))
    .Select(x => x.Quantity).SequenceEqual(new long[] { 2, 3 }), "exact serial arithmetic including leading zeros");
await Reject(() => Task.FromResult(new SerialRange("001", "01")), "inconsistent serial width");
Check(Money.Round(1.005m) == 1.01m && Money.Unit(100000, 2.125m) == 97875m, "discount and financial rounding");
Check(Money.TryParseFace("100,000", out var groupedFace) && groupedFace == 100000 &&
    Money.TryParseFace("100.000", out var excelFace) && excelFace == groupedFace &&
    !Money.TryParseFace("100,50", out _), "denomination grouping preserves integer amount");

int a, b, product, partner, slip;
string viewerId;
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CardDb>();
    if (sql != null) await db.Database.MigrateAsync(); else await db.Database.EnsureCreatedAsync();
    if (await db.Companies.AnyAsync()) throw new InvalidOperationException("Test database must be empty.");
    var admin = new CardUser { UserName = "acceptance-admin" };
    var viewer = new CardUser { UserName = "acceptance-viewer" };
    var users = scope.ServiceProvider.GetRequiredService<UserManager<CardUser>>();
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    Check((await roles.CreateAsync(new IdentityRole(Perm.Admin))).Succeeded, "Identity administrator role");
    Check((await users.CreateAsync(admin, "Card!Smoke2026")).Succeeded && (await users.AddToRoleAsync(admin, Perm.Admin)).Succeeded,
        "Identity administrator login");
    Check((await users.CreateAsync(viewer, "Card!Smoke2026")).Succeeded, "Identity restricted account");
    viewerId = viewer.Id;
    var one = new Company { Name = "Nhật Tân Hà Nội", Address = "Hà Nội" };
    var two = new Company { Name = "Nhật Tân Sài Gòn", Address = "TP. Hồ Chí Minh" };
    var both = new Partner { Name = "Đối tác thử nghiệm", Code = "THU", Kind = PartnerKind.Both, Address = "Địa chỉ bàn giao" };
    var card = new Product { CarrierId = 1, Face = 100000 };
    db.AddRange(one, two, both, card);
    await db.SaveChangesAsync();
    (a, b, product, partner) = (one.Id, two.Id, card.Id, both.Id);
    db.Grants.AddRange(new[] { "stock", "serial", "report", "sale.view" }.Select(x =>
        new Grant { UserId = viewerId, CompanyId = a, Permission = x }));
    db.Discounts.AddRange(new Discount { CompanyId = a, ProductId = product, Rate = 5 },
        new Discount { CompanyId = a, ProductId = product, PartnerId = partner, Rate = 6 },
        new Discount { CompanyId = a, ProductId = product, Outgoing = true, Rate = 2 },
        new Discount { CompanyId = b, ProductId = product, Outgoing = true, Rate = 2 });
    await db.SaveChangesAsync();
}

DocumentInput Input(DocumentKind kind, int company, params (string Start, string End, decimal? Rate)[] rows) => new()
{
    CompanyId = company, Kind = kind, Date = Ledger.Today, PartnerId = partner,
    Rows = JsonSerializer.Serialize(rows.Select(x => new LineInput(product, x.Start, x.End, x.Rate)), Ledger.Json)
};

void Actor(IServiceProvider services, string? user = null)
{
    var claims = new List<Claim> { new(ClaimTypes.Name, user == null ? "acceptance-admin" : "acceptance-viewer") };
    if (user == null) claims.Add(new(ClaimTypes.Role, Perm.Admin));
    else claims.Add(new(ClaimTypes.NameIdentifier, user));
    services.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
    { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "tests")) };
}

async Task<int> Post(DocumentInput input)
{
    await using var scope = app.Services.CreateAsyncScope();
    Actor(scope.ServiceProvider);
    return await scope.ServiceProvider.GetRequiredService<Ledger>().Save(input, true);
}

int first = await Post(Input(DocumentKind.Receipt, a, ("0001", "0010", null), ("0100", "0105", null)));
int second = await Post(Input(DocumentKind.Receipt, a, ("0011", "0020", 9)));
await Reject(() => Post(Input(DocumentKind.Receipt, b, ("0010", "0013", 0))), "overlapping serials across companies");
await Reject(() => Post(Input(DocumentKind.Receipt, a, ("0400", "0402", 0), ("0402", "0403", 0))), "overlapping rows on one receipt");
slip = await Post(Input(DocumentKind.Sale, a, ("0008", "0013", null)));
await Reject(() => Post(Input(DocumentKind.Sale, a, ("0008", "0008", null))), "already sold range");
var move = Input(DocumentKind.TransferOut, a, ("0001", "0003", 3));
move.ToCompanyId = b;
int transfer = await Post(move);
await Post(Input(DocumentKind.Sale, b, ("0001", "0001", null)));
var returned = Input(DocumentKind.CustomerReturn, a, ("0010", "0011", null));
returned.OriginalId = slip;
int customerReturn = await Post(returned);
var vendor = Input(DocumentKind.SupplierReturn, a, ("0100", "0101", null));
vendor.OriginalId = first;
int supplierReturn = await Post(vendor);
var reverse = Input(DocumentKind.Reversal, a);
reverse.OriginalId = supplierReturn;
await Post(reverse);
var reverseReturn = Input(DocumentKind.Reversal, a);
reverseReturn.OriginalId = customerReturn;
await Post(reverseReturn);
var fullSaleInput = Input(DocumentKind.Sale, a, ("0100", "0105", 0));
fullSaleInput.DeliveryAddress = "Địa chỉ giao riêng";
var fullSale = await Post(fullSaleInput);
var noStock = Input(DocumentKind.Reversal, a);
noStock.OriginalId = transfer;
await Reject(() => Post(noStock), "transfer reversal blocked after resale of a transferred serial");

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CardDb>();
    var sales = scope.ServiceProvider.GetRequiredService<Analytics>();
    var today = Ledger.Today;
    var receipt = await db.Documents.Include(x => x.Lines).SingleAsync(x => x.Id == first);
    Check(receipt.Lines.All(x => x.Rate == 6), "partner rate overrides company default");
    Check((await db.Lines.SingleAsync(x => x.DocumentId == second)).Rate == 9, "manual discount saved");
    var legs = await db.Movements.Where(x => x.DocumentId == slip).OrderBy(x => x.Start).ToListAsync();
    Check(legs.Select(x => x.Quantity).SequenceEqual(new long[] { 3, 3 }) &&
        legs.Sum(x => x.Quantity * x.PriorUnitCost) == 555000, "partial sale across two different receipt costs");
    var companyB = Totals.From(await sales.SalesGroup([b], b, today, today, "day"));
    var consolidated = Totals.From(await sales.SalesGroup([a, b], null, today, today, "day"));
    Check(companyB.Cost == 97000 && companyB.Profit == 1000 && consolidated.Quantity == 13 && consolidated.Cost == 1213000,
        "company cost, consolidated original basis, returned and reversed sales");
    var remaining = await sales.Inventory([a, b], null);
    Check(remaining.Single().Quantity == 13 && remaining.Single().Value == 1201000, "consolidated stock excludes internal margin");
    Actor(scope.ServiceProvider);
    var combinedPaper = await scope.ServiceProvider.GetRequiredService<BusinessReports>().Read(new BusinessFilter { From = today, To = today, Type = "paper" });
    Check(combinedPaper.Facts.Sum(x => x.OutNominal) == 1300000m && combinedPaper.Facts.Sum(x => x.Cost) == 1213000m &&
        combinedPaper.Stock.Sum(x => x.Value) == 1201000m, "unified paper report preserves consolidated COGS and removes internal inventory margin");
    var allocated = await db.Ranges.Where(x => x.OwnerId == b).OrderBy(x => x.Start).ToListAsync();
    Check(allocated.Single().Start == "0002" && allocated.Single().End == "0003" && allocated.Single().RootId == first,
        "transfer preserves source and remaining slices");
    var sale = await db.Documents.Include(x => x.Company).Include(x => x.Lines).SingleAsync(x => x.Id == slip);
    Check(sale.ReceiverAddress == "Hà Nội" && HandoverDocument.ReceivingAddress(sale) == sale.SenderAddress,
        "handover receiving address defaults to the issuing company's snapshot");
    var customDelivery = await db.Documents.SingleAsync(x => x.Id == fullSale);
    Check(customDelivery.ReceiverAddress == "Địa chỉ giao riêng" &&
        HandoverDocument.ReceivingAddress(customDelivery) == customDelivery.DeliveryAddress, "explicit delivery address takes precedence");
    var handover = HandoverDocument.From(sale);
    Check(handover.Groups.Any(x => x.Ranges.Any(r => r.Start == "0008")) &&
        !HandoverDocument.Headings.Any(x => x.Contains("CK")), "handover grouping and financial privacy");
    var exports = scope.ServiceProvider.GetRequiredService<Exports>();
    using var workbook = new XLWorkbook(new MemoryStream(exports.Excel(handover)));
    var sheet = workbook.Worksheet(1);
    Check(sheet.CellsUsed().Any(x => x.GetString() == "0008" && x.DataType == XLDataType.Text) &&
        sheet.PageSetup.PageOrientation == XLPageOrientation.Landscape &&
        sheet.MergedRanges.Any(x => x.RangeAddress.FirstAddress.ColumnNumber == 5 && x.RangeAddress.LastAddress.ColumnNumber == 6),
        "handover Excel uses landscape A4, merged serial header, and preserves leading zeros");
    var totalRow = sheet.CellsUsed().Single(x => x.GetString() == "Tổng cộng").Address.RowNumber;
    Check(Enumerable.Range(1, 7).All(column => sheet.Cell(totalRow, column).Style.Border.BottomBorder == XLBorderStyleValues.Thin),
        "handover Excel total has a continuous bottom border including merged cells");
    var handoverPdf = exports.Pdf(handover);
    Check(System.Text.Encoding.ASCII.GetString(handoverPdf, 0, 5) == "%PDF-", "Vietnamese A4 PDF generated");
    if (Environment.GetEnvironmentVariable("NHATTANCARD_CAPTURE_UI") == "1")
    {
        Directory.CreateDirectory("artifacts/redesign-ui");
        File.WriteAllBytes("artifacts/redesign-ui/handover-border.xlsx", exports.Excel(handover));
        File.WriteAllBytes("artifacts/redesign-ui/handover-border.pdf", handoverPdf);
    }
    Actor(scope.ServiceProvider);
    var ledger = scope.ServiceProvider.GetRequiredService<Ledger>();
    var month = new DateOnly(today.Year, today.Month, 1);
    await ledger.ChangeDiscountReconciliation(slip, false, true);
    var discounts = await sales.DiscountActivities([a, b], month, partner);
    var separate = discounts.Where(x => x.Separate).ToList();
    Check(separate.Select(x => x.Amount).Order().SequenceEqual(new decimal[] { -4000, 4000, 12000 }) &&
        separate.All(x => x.CompanyId == a) && discounts.Where(x => !x.Separate).Sum(x => x.Amount) == 2000,
        "monthly discounts separate companies, exclude transfers and offset returns and reversals");
    await ledger.ChangeDiscountReconciliation(slip, true, false);
    Check(!(await sales.DiscountActivities([a], month, partner)).Any(x => x.Separate),
        "reclassifying a posted sale updates reconciliation without rewriting document amounts");
    Actor(scope.ServiceProvider, viewerId);
    var access = scope.ServiceProvider.GetRequiredService<Access>();
    Check(await access.Has("stock", a) && !await access.Has("stock", b) && !await access.Has("cost", a), "backend company and finance grants");
    Console.WriteLine($"Sample documents: A={a}, B={b}, sale={slip}, full sale={fullSale}");
}

await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<CardDb>();
    Actor(services);
    var ledger = services.GetRequiredService<Ledger>();
    var draftId = await ledger.Save(Input(DocumentKind.Receipt, a, ("0700", "0701", null)), false);
    var draft = await db.Documents.AsNoTracking().SingleAsync(d => d.Id == draftId);
    Check(draft.ConfirmedAt == null, "draft has no effect on stock");
    db.Grants.Add(new Grant { UserId = viewerId, CompanyId = a, Permission = "receipt.confirm" });
    await db.SaveChangesAsync();
    Actor(services, viewerId);
    await ledger.ConfirmDraft(draftId, Convert.ToBase64String(draft.Version));
    Check(await db.Ranges.AnyAsync(r => r.Start == "0700" && r.OwnerId == a), "separate confirm permission confirms saved draft");
}

if (sql != null)
{
    var duplicate = Input(DocumentKind.Sale, a, ("0018", "0019", 0));
    async Task<bool> Compete()
    {
        try { await Post(duplicate); return true; }
        catch (BusinessException) { return false; }
    }
    var outcomes = await Task.WhenAll(Compete(), Compete());
    Check(outcomes.Count(x => x) == 1, "SQL Server concurrent sale allows one confirmation");
    await using var scope = app.Services.CreateAsyncScope();
    var analytics = scope.ServiceProvider.GetRequiredService<Analytics>();
    foreach (var group in ReportsControllerGroups())
        _ = await analytics.SalesGroup([a, b], null, Ledger.Today, Ledger.Today, group);
    Check(true, "SQL Server executes all report groupings");
}
else
{
    Console.WriteLine("SKIP SQL Server concurrency and SQL report translation. Set NHATTANCARD_TEST_SQL to a disposable database.");
}
await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<CardDb>();
    var stock = services.GetRequiredService<SaleStock>();
    var today = Ledger.Today;
    var inside = (await stock.Check(a, today, [new LineInput(product, "0007", "0015", null)])).Single();
    Check(inside.Valid == 3 && inside.Invalid == 6 && inside.Issues.All(x => x.Reason == "Đã xuất"),
        "stock validation inspects sold serials between available endpoints");
    var other = (await stock.Check(b, today, [new LineInput(product, "0004", "0004", null)])).Single();
    Check(other.Issues.Single().Reason == "Thuộc công ty khác", "stock validation rejects another company");
    var overlaps = await stock.Check(a, today, [new LineInput(product, "0004", "0006", null), new LineInput(product, "0006", "0007", null)]);
    Check(overlaps.All(x => x.Invalid == 1 && x.Issues.Single().Start == "0006" && x.Issues.Single().Reason == "Trùng dải sêri"),
        "stock validation identifies the precise interval duplicated on a sale");

    await Post(Input(DocumentKind.Receipt, a, ("0601", "0602", 0), ("0604", "0605", 0)));
    var missing = (await stock.Check(a, today, [new LineInput(product, "0601", "0605", null)])).Single();
    Check(missing.Valid == 4 && missing.Invalid == 1 && missing.Issues.Single() == new SaleStockIssue("0603", "0603", "Chưa nhập kho"),
        "stock validation detects an unreceived serial between two stocked ranges");
    var differentProduct = new Product { CarrierId = 1, Face = 200000, Code = "VT200" };
    db.Products.Add(differentProduct);
    await db.SaveChangesAsync();
    var wrong = (await stock.Check(a, today, [new LineInput(differentProduct.Id, "0601", "0602", null)])).Single();
    Check(wrong.Invalid == 2 && wrong.Issues.Single().Reason == "Sai loại thẻ", "stock validation rejects serials of another card type");
    Actor(services);
    var ledger = services.GetRequiredService<Ledger>();
    var draft = Input(DocumentKind.Sale, a);
    draft.SaleDraft = JsonSerializer.Serialize(new[]
    {
        new SaleDraftGroup(product, "2", true, [new SaleDraftRange("0601", "0605", null, false),
            new SaleDraftRange("07", "", "200", true)])
    }, Ledger.Json);
    var draftId = await ledger.Save(draft, false);
    var saved = await db.Documents.AsNoTracking().SingleAsync(d => d.Id == draftId);
    Check(saved.SaleDraft == draft.SaleDraft && saved.ConfirmedAt == null && !await db.Movements.AnyAsync(x => x.DocumentId == draftId),
        "sale draft preserves invalid ranges without deducting stock");
    await Reject(() => ledger.ConfirmDraft(draftId, Convert.ToBase64String(saved.Version)), "invalid sale draft cannot be confirmed");
    var templateDraft = Input(DocumentKind.Sale, a);
    templateDraft.SaleDraft = JsonSerializer.Serialize(new[] { new SaleDraftGroup(product, "3.4", true, [new SaleDraftRange("", "", "5000", true)]) }, Ledger.Json);
    var templateId = await ledger.Save(templateDraft, false);
    var templateSaved = await db.Documents.AsNoTracking().SingleAsync(x => x.Id == templateId);
    Check(Ledger.ReadSaleDraft(templateSaved.SaleDraft!).Single().Ranges.Single().Quantity == "5000" &&
        !await db.Movements.AnyAsync(x => x.DocumentId == templateId) && !await db.Lines.AnyAsync(x => x.DocumentId == templateId),
        "quantity-only sale template preserves planned quantity without creating serials or stock movements");
    await Reject(() => ledger.ConfirmDraft(templateId, Convert.ToBase64String(templateSaved.Version)), "quantity-only template cannot post without serials");
    var receiptDraftCompany = new Company { Name = "Incomplete receipt draft checks" };
    db.Companies.Add(receiptDraftCompany); await db.SaveChangesAsync();
    var receiptDraft = Input(DocumentKind.Receipt, receiptDraftCompany.Id);
    receiptDraft.SaleDraft = JsonSerializer.Serialize(new[] {
        new SaleDraftGroup(product, "3.2", true, [new SaleDraftRange("", "", "20000", true)]),
        new SaleDraftGroup(differentProduct.Id, "3.2", true, [new SaleDraftRange("", "", "8000", true)])
    }, Ledger.Json);
    var receiptDraftId = await ledger.Save(receiptDraft, false);
    var pendingReceipt = await db.Documents.AsNoTracking().SingleAsync(x => x.Id == receiptDraftId);
    Check(pendingReceipt.SaleDraft == receiptDraft.SaleDraft && pendingReceipt.ConfirmedAt == null &&
        Ledger.ReadSaleDraft(pendingReceipt.SaleDraft!).SelectMany(x => x.Ranges).Select(x => x.Quantity).SequenceEqual(["20000", "8000"]) &&
        !await db.Lines.AnyAsync(x => x.DocumentId == receiptDraftId) && !await db.Movements.AnyAsync(x => x.DocumentId == receiptDraftId) &&
        !await db.Ranges.AnyAsync(x => x.OwnerId == receiptDraftCompany.Id),
        "receipt draft preserves product groups, discount and planned quantities without serials or inventory posting");
    await Reject(() => ledger.ConfirmDraft(receiptDraftId, Convert.ToBase64String(pendingReceipt.Version)), "incomplete receipt draft cannot be confirmed");
    var completedReceipt = Input(DocumentKind.Receipt, receiptDraftCompany.Id);
    completedReceipt.Id = receiptDraftId; completedReceipt.Version = Convert.ToBase64String(pendingReceipt.Version);
    completedReceipt.SaleDraft = JsonSerializer.Serialize(new[] {
        new SaleDraftGroup(product, "3.2", true, [new SaleDraftRange("8900000001", "", "20000", true)]),
        new SaleDraftGroup(differentProduct.Id, "3.2", true, [new SaleDraftRange("9000000001", "", "8000", true)])
    }, Ledger.Json);
    await ledger.Save(completedReceipt, false);
    var completedDraft = await db.Documents.AsNoTracking().SingleAsync(x => x.Id == receiptDraftId);
    await ledger.ConfirmDraft(receiptDraftId, Convert.ToBase64String(completedDraft.Version));
    var postedReceipt = await db.Documents.AsNoTracking().SingleAsync(x => x.Id == receiptDraftId);
    Check(postedReceipt.ConfirmedAt != null && postedReceipt.SaleDraft == null &&
        await db.Ranges.Where(x => x.OwnerId == receiptDraftCompany.Id).SumAsync(x => x.Quantity) == 28000 &&
        await db.Movements.Where(x => x.DocumentId == receiptDraftId).SumAsync(x => x.Quantity) == 28000,
        "completing and confirming a receipt draft posts planned quantities exactly once");
    var suggested = await stock.Suggest(a, product, today, 2, [new SerialRange("0005", "0006")]);
    Check(suggested.Select(x => x.Start).SequenceEqual(["0004", "0007"]), "FIFO excludes serials already allocated on the draft");
    var lot = await db.Documents.Where(x => x.Id == first).Select(x => x.Number).SingleAsync();
    var browse = await stock.Browse(a, product, today, partner, today, lot, 1, [a]);
    var restricted = await stock.Browse(a, product, today, partner, today, lot, 1, []);
    Check(browse.Suppliers.Any(x => x.Id == partner) && browse.Rows.Any(x => x.Start == "0004" && x.Rate == 6) &&
        restricted.Rows.All(x => x.Rate == null), "stock picker filters by supplier, date and lot while protecting purchase discounts");
}
var electronicCompany = await ElectronicCardChecks.Run(app.Services);
await ElectronicRedesignChecks.Run(app.Services);
await ProductCatalogChecks.Run(app.Services);
await ElectronicDirectChecks.Run(app.Services);
await PostedEditChecks.Run(app.Services);
await StatisticsAndPriceChecks.Run(app.Services);
await PaperCommissionChecks.Run(app.Services);
await BalanceEventChecks.Run(app.Services);
if (!browser) await ElectronicCardChecks.Http(app, electronicCompany);
if (!browser) await DocumentNumberChecks.Run(app.Services);
if (browser)
{
    using var importSample = new XLWorkbook();
    var sheet = importSample.Worksheets.Add("Dải sêri");
    sheet.Cell("A1").Value = "Nhà mạng";
    sheet.Cell("B1").Value = "Mệnh giá";
    sheet.Cell("C1").Value = "Sêri đầu";
    sheet.Cell("D1").Value = "Sêri cuối";
    sheet.Cell("E1").Value = "CK (%)";
    sheet.Cell("A2").Value = "Viettel";
    sheet.Cell("B2").Value = "100,000";
    sheet.Cell("C2").Value = "0991";
    sheet.Cell("D2").Value = "0993";
    sheet.Cell("E2").Value = 4;
    importSample.SaveAs(Path.Combine(root, "artifacts", "browser-import.xlsx"));
    await app.RunAsync();
}

static IEnumerable<string> ReportsControllerGroups() => NhatTanCard.Controllers.ReportsController.Groups.Keys;

internal sealed class OfflineLock : ILedgerLock
{
    public Task Acquire() => Task.CompletedTask;
}








