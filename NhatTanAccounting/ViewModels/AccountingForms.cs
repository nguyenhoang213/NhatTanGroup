using System.ComponentModel.DataAnnotations;
using NhatTanAccounting.Models;
namespace NhatTanAccounting.ViewModels;
public class DocumentForm
{
    public long Id { get; set; } public int CompanyId { get; set; } public int BranchId { get; set; }
    [Required(ErrorMessage="Vui lòng nhập số chứng từ."),MaxLength(30,ErrorMessage="Số chứng từ tối đa 30 ký tự.")] public string Number { get; set; } = "";
    public string Module { get; set; } = "General"; public string Operation { get; set; } = "Journal";
    public DateOnly DocumentDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly PostingDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? DueDate { get; set; } public int? PartyId { get; set; }
    [MaxLength(1000)] public string Description { get; set; } = "";
    public int? CounterpartyCompanyId { get; set; } public string? InternalReference { get; set; }
    public string? Version { get; set; } public List<LineForm> Lines { get; set; } = [new()];
    public List<IFormFile> Files { get; set; } = [];
    public DocumentStatus Status { get; set; }
}
public class LineForm
{
    public string Description { get; set; } = ""; public int DebitAccountId { get; set; } public int CreditAccountId { get; set; }
    public decimal Amount { get; set; } public int BranchId { get; set; } public int? CostItemId { get; set; }
    public int? ItemId { get; set; } public int? WarehouseId { get; set; } public decimal Quantity { get; set; }
    public long? SettlesDocumentId { get; set; }
    public int? DebitFundId { get; set; } public int? CreditFundId { get; set; } public int? DepartmentId { get; set; }
    public int? AssetId { get; set; }
}
public class LoginForm { [Required] public string UserName { get; set; }=""; [Required,DataType(DataType.Password)] public string Password { get; set; }=""; public string? ReturnUrl { get; set; } }
public class ReportFilter
{
    public int CompanyId { get; set; } public int? BranchId { get; set; }
    public DateOnly From { get; set; } = new(DateTime.Today.Year,1,1);
    public DateOnly To { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public bool Group { get; set; } public bool EliminateInternal { get; set; }
    public string Kind { get; set; }="Trial";
    public int? FinancialAccountId { get; set; } public int? AccountId { get; set; }
}
public record TrialRow(string Code,string Name,string Category,decimal Opening,decimal Debit,decimal Credit,decimal Balance);
public record Metric(string Name,decimal Value);
public class ReportPage
{
    public ReportFilter Filter { get; set; }=new(); public List<TrialRow> Trial { get; set; }=[];
    public List<Metric> Metrics { get; set; }=[]; public List<Metric> Previous { get; set; }=[];
    public List<Metric> PriorYear { get; set; }=[];
    public List<LedgerEntry> Entries { get; set; }=[];
    public List<ChartPoint> Timeline { get; set; }=[];
    public List<Metric> BranchComparison { get; set; }=[];
    public List<Metric> ExpenseStructure { get; set; }=[];
    public List<Metric> CashFlow { get; set; }=[];
    public List<DebtRow> Debts { get; set; }=[]; public List<StockRow> Stock { get; set; }=[];
    public List<BudgetRow> Budgets { get; set; }=[];
    public List<AssetRow> Assets { get; set; }=[];
    public List<Metric> FinancialBalances { get; set; }=[];
}
public record ChartPoint(string Label,decimal Revenue,decimal Expense,decimal Profit);
public record DebtRow(long DocumentId,string Number,string Party,string Account,DateOnly? Due,decimal Outstanding,int OverdueDays);
public record StockRow(string Item,string Warehouse,decimal OpeningQuantity,decimal InQuantity,decimal OutQuantity,decimal Quantity,decimal Value);
public record BudgetRow(string CostItem,string Branch,decimal Planned,decimal Actual);
public record AssetRow(string Code,string Name,decimal Cost,decimal Accumulated,decimal Remaining);
