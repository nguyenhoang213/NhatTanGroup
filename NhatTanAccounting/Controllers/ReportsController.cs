using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Services;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class ReportsController(ReportService reports,AccessService access,AccountingDbContext db) : Controller
{
    public static readonly Dictionary<string,string> Kinds=new(){["Trial"]="Bảng cân đối tài khoản",["Income"]="Kết quả kinh doanh",["Balance"]="Tình hình tài chính",["Flow"]="Dòng tiền",["Branches"]="Lợi nhuận theo cơ sở",["Journal"]="Sổ nhật ký chung",["Ledger"]="Sổ cái / chi tiết tài khoản",["Debt"]="Công nợ và tuổi nợ",["Cash"]="Sổ quỹ tiền mặt",["Bank"]="Sổ tiền gửi ngân hàng",["Stock"]="Nhập xuất tồn",["Assets"]="Tài sản và khấu hao",["Budget"]="Ngân sách so với thực tế"};
    public async Task<IActionResult> Index(ReportFilter f)
    {if(!Kinds.ContainsKey(f.Kind))throw new InvalidOperationException("Báo cáo không hợp lệ.");ViewData["CompanyId"]=f.CompanyId;ViewData["BranchId"]=f.BranchId;return View(await reports.Build(f));}
    public async Task<IActionResult> Export(ReportFilter f)
    {
        var r=await reports.Build(f,"Export");access.Audit("Export","Report",f.Kind,f.Group?null:f.CompanyId,f.BranchId);await db.SaveChangesAsync();
        string[] headers;IEnumerable<object?[]> rows;
        switch(f.Kind)
        {
            case "Debt":headers=["ID","Chứng từ","Đối tượng","TK","Hạn thanh toán","Còn nợ","Quá hạn (ngày)"];rows=r.Debts.Select(x=>new object?[]{x.DocumentId,x.Number,x.Party,x.Account,x.Due,x.Outstanding,x.OverdueDays});break;
            case "Stock":headers=["Hàng hóa","Kho","Đầu kỳ","Nhập","Xuất","Cuối kỳ","Giá trị"];rows=r.Stock.Select(x=>new object?[]{x.Item,x.Warehouse,x.OpeningQuantity,x.InQuantity,x.OutQuantity,x.Quantity,x.Value});break;
            case "Budget":headers=["Khoản mục","Cơ sở","Kế hoạch","Thực tế","Chênh lệch"];rows=r.Budgets.Select(x=>new object?[]{x.CostItem,x.Branch,x.Planned,x.Actual,x.Planned-x.Actual});break;
            case "Assets":headers=["Mã","Tên","Nguyên giá","Đã phân bổ","Còn lại"];rows=r.Assets.Select(x=>new object?[]{x.Code,x.Name,x.Cost,x.Accumulated,x.Remaining});break;
            case "Journal":case "Ledger":case "Cash":case "Bank":headers=["Ngày","Chứng từ","TK","Tên TK","Nợ","Có"];rows=r.Entries.Select(x=>new object?[]{x.Date,x.Document.Number,x.Account.Code,x.Account.Name,x.Debit,x.Credit});break;
            case "Income":headers=["Chỉ tiêu","Giá trị"];rows=r.Metrics.Take(3).Select(x=>new object?[]{x.Name,x.Value});break;
            case "Balance":headers=["TK","Tên","Số dư cuối (Nợ - Có)"];rows=r.Trial.Where(x=>x.Category!="Revenue"&&x.Category!="Expense").Select(x=>new object?[]{x.Code,x.Name,x.Balance}).Append(new object?[]{"KQKD","Kết quả kinh doanh chưa kết chuyển",r.Trial.Where(x=>x.Category=="Revenue"||x.Category=="Expense").Sum(x=>x.Balance)});break;
            case "Flow":headers=["Tháng","Dòng tiền thuần"];rows=r.CashFlow.Select(x=>new object?[]{x.Name,x.Value});break;
            case "Branches":headers=["Công ty / cơ sở","Lợi nhuận"];rows=r.BranchComparison.Select(x=>new object?[]{x.Name,x.Value});break;
            default:headers=["TK","Tên","Loại","Đầu kỳ","PS Nợ","PS Có","Cuối kỳ"];rows=r.Trial.Select(x=>new object?[]{x.Code,x.Name,x.Category,x.Opening,x.Debit,x.Credit,x.Balance});break;
        }
        return File(ExcelService.Workbook("BaoCao",headers,rows),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","BaoCao.xlsx");
    }
}
