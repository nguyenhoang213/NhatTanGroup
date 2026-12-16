using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
namespace NhatTanAccounting.Services;
public static class Bootstrap
{
    public static async Task Seed(IServiceProvider sp)
    {
        var password=Environment.GetEnvironmentVariable("ACCOUNTING_ADMIN_PASSWORD");
        if(string.IsNullOrEmpty(password))throw new InvalidOperationException("Đặt ACCOUNTING_ADMIN_PASSWORD (>=12 ký tự, hoa/thường/số/ký hiệu), không có mật khẩu mặc định.");
        var db=sp.GetRequiredService<AccountingDbContext>();var users=sp.GetRequiredService<UserManager<AppUser>>();var roles=sp.GetRequiredService<RoleManager<IdentityRole>>();
        await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync():null;
        foreach(var name in new[]{"SystemAdmin","Accountant","Approver","Viewer"})if(!await roles.RoleExistsAsync(name)){var r=await roles.CreateAsync(new(name));if(!r.Succeeded)throw new InvalidOperationException(string.Join("; ",r.Errors.Select(x=>x.Description)));}
        var admin=await users.FindByNameAsync("admin");
        if(admin==null){admin=new(){UserName="admin",Email="admin@nhattan.local",DisplayName="Quản trị kế toán",EmailConfirmed=true};var r=await users.CreateAsync(admin,password);if(!r.Succeeded)throw new InvalidOperationException(string.Join("; ",r.Errors.Select(x=>x.Description)));var add=await users.AddToRoleAsync(admin,"SystemAdmin");if(!add.Succeeded)throw new InvalidOperationException("Không cấp được vai trò quản trị.");}
        if(!await db.Companies.AnyAsync())
        {
            var c=new Company{Code="NTG",Name="Nhật Tân Group — Dữ liệu khởi tạo",AccountingRegime="Kế toán nội bộ"};db.Companies.Add(c);await db.SaveChangesAsync();
            var branch=new Branch{CompanyId=c.Id,Code="VP",Name="Văn phòng"};db.Branches.Add(branch);
            var year=DateTime.Today.Year;
            for(int month=1;month<=12;month++)db.Periods.Add(new(){CompanyId=c.Id,Start=new(year,month,1),End=new DateOnly(year,month,1).AddMonths(1).AddDays(-1)});
            foreach(var (code,name,category,party) in new (string,string,string,bool)[]{("111","Tiền mặt","Cash",false),("112","Tiền gửi ngân hàng","Bank",false),("131","Phải thu khách hàng","Receivable",true),("138","Phải thu khác / chuyển nội bộ","Asset",false),("141","Tạm ứng nhân viên","Advance",true),("156","Hàng hóa","Inventory",false),("211","Tài sản cố định","Asset",false),("214","Hao mòn tài sản","ContraAsset",false),("242","Chi phí trả trước","Asset",false),("331","Phải trả nhà cung cấp","Payable",true),("334","Phải trả người lao động","Payable",true),("336","Phải trả nội bộ","Payable",true),("411","Vốn chủ sở hữu","Equity",false),("421","Lợi nhuận chưa phân phối","Equity",false),("511","Doanh thu","Revenue",false),("632","Giá vốn","Expense",false),("642","Chi phí quản lý","Expense",false),("911","Xác định kết quả kinh doanh","Result",false)})
                db.Accounts.Add(new(){CompanyId=c.Id,Code=code,Name=name,Category=category,RequiresParty=party});
            foreach(var (kind,code,name) in new[]{("CostItem","VP","Chi phí văn phòng"),("Warehouse","KHO","Kho chính"),("Item","HH01","Hàng hóa mẫu"),("Unit","CAI","Cái"),("Customer","KH01","Khách hàng mẫu"),("Supplier","NCC01","Nhà cung cấp mẫu"),("Employee","NV01","Nhân viên mẫu"),("Bank","NH01","Tài khoản ngân hàng mẫu"),("CashFund","TM","Quỹ tiền mặt"),("Department","KT","Phòng kế toán")})db.Catalog.Add(new(){CompanyId=c.Id,Kind=kind,Code=code,Name=name});
            await db.SaveChangesAsync();
            var a=await db.Accounts.Where(x=>x.CompanyId==c.Id).ToDictionaryAsync(x=>x.Code,x=>x.Id);
            foreach(var m in Modules.All)foreach(var op in m.Operations)
            {
                var pair=op.Key switch {"Receipt"=>("111","131"),"Payment"=>("642","111"),"BankReceipt"=>("112","131"),"BankPayment"=>("331","112"),"Purchase"=>("156","331"),"Sale"=>("131","511"),"StockIn"=>("156","331"),"StockOut"=>("632","156"),"Advance"=>("141","111"),"AdvanceSettlement"=>("642","141"),"PayrollAccrual"=>("642","334"),"PayrollPayment"=>("334","112"),"AssetIncrease"=>("211","331"),"Depreciation"=>("642","214"),"ToolIncrease"=>("242","331"),"ToolAllocation"=>("642","242"),_=>("642","111")};
                db.Defaults.Add(new(){CompanyId=c.Id,Operation=op.Key,DebitAccountId=a[pair.Item1],CreditAccountId=a[pair.Item2]});
            }
            foreach(var provider in Integrations.IntegrationService.Providers)db.IntegrationConfigs.Add(new(){CompanyId=c.Id,Provider=provider,Enabled=false});
        }
        db.Audit.Add(new(){UserId=admin.Id,Action="Bootstrap",Entity="System",Detail="Khởi tạo có chủ đích; không tạo chứng từ đã ghi sổ."});await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();
        Console.WriteLine("Đã khởi tạo dữ liệu danh mục; đăng nhập admin bằng mật khẩu cung cấp qua môi trường.");
    }
}
