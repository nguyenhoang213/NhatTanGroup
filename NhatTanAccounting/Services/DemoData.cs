using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Services;
// Explicit Development --demo mode only; never called by SQL Server initialization.
public static class DemoData
{
    public static async Task Create(IServiceProvider sp)
    {
        var db=sp.GetRequiredService<AccountingDbContext>();var svc=sp.GetRequiredService<DocumentService>();var http=sp.GetRequiredService<IHttpContextAccessor>();var admin=await db.Users.SingleAsync(x=>x.UserName=="admin");
        http.HttpContext=new DefaultHttpContext{User=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,admin.Id),new(ClaimTypes.Role,"SystemAdmin")],"demo-seed"))};
        try{
        var c=await db.Companies.FirstAsync();var b=await db.Branches.FirstAsync();var a=await db.Accounts.ToDictionaryAsync(x=>x.Code,x=>x.Id);var catalog=await db.Catalog.ToListAsync();
        var branch2=new Branch{CompanyId=c.Id,Code="KS01",Name="Khách sạn Nhật Tân"};db.Branches.Add(branch2);await db.SaveChangesAsync();
        var date=DateOnly.FromDateTime(DateTime.Today);var month=new DateOnly(date.Year,date.Month,1);
        async Task Post(string number,string module,string op,string debit,string credit,decimal amount,int branch,int? party=null,DateOnly? when=null,int? item=null,decimal quantity=0,int? assetId=null)
        {
            var d=await svc.Save(new DocumentForm{CompanyId=c.Id,BranchId=branch,Module=module,Operation=op,Number=number,DocumentDate=when??date,PostingDate=when??date,PartyId=party,Description="DỮ LIỆU MẪU · "+number,DueDate=party.HasValue?date.AddDays(-2):null,Lines=[new(){Description="Dữ liệu mẫu phục vụ kiểm tra",DebitAccountId=a[debit],CreditAccountId=a[credit],Amount=amount,BranchId=branch,CostItemId=debit=="642"?catalog.Single(x=>x.Kind=="CostItem").Id:null,ItemId=item,WarehouseId=item.HasValue?catalog.Single(x=>x.Kind=="Warehouse").Id:null,Quantity=quantity,AssetId=assetId}]});
            await svc.Transition(d.Id,"Submit",Convert.ToBase64String(d.RowVersion));await svc.Transition(d.Id,"Approve",Convert.ToBase64String(d.RowVersion));await svc.Transition(d.Id,"Post",Convert.ToBase64String(d.RowVersion));
        }
        // Historic periods remain within the seeded year.
        for(int i=0;i<Math.Min(6,date.Month);i++)
        {
            var when=month.AddMonths(-i);
            await Post($"MAU-DT-{i}","Sales","Sale","112","511",(6-i)*17000000,b.Id,when:when);
            await Post($"MAU-CP-{i}","Cash","Payment","642","111",(6-i)*6500000,b.Id,when:when);
        }
        await Post("MAU-VON","General","Opening","111","411",300000000,b.Id);
        await Post("MAU-PT","Sales","Sale","131","511",42500000,b.Id,catalog.Single(x=>x.Kind=="Customer").Id,month);
        await Post("MAU-MUA","Purchases","Purchase","156","331",18000000,b.Id,catalog.Single(x=>x.Kind=="Supplier").Id,month,catalog.Single(x=>x.Kind=="Item").Id,100);
        await Post("MAU-KS-DT","Sales","Sale","112","511",121000000,branch2.Id);
        await Post("MAU-KS-CP","Cash","Payment","642","111",32000000,branch2.Id);
        db.Budgets.Add(new(){CompanyId=c.Id,CostItemId=catalog.Single(x=>x.Kind=="CostItem").Id,Start=month,End=month.AddMonths(1).AddDays(-1),Amount=60000000});
        var asset=new Asset{CompanyId=c.Id,BranchId=b.Id,Code="TS-MAU",Name="Máy tính văn phòng (mẫu)",Cost=24000000,Residual=0,Months=36,Start=month,ExpenseAccountId=a["642"],AccumulatedAccountId=a["214"]};db.Assets.Add(asset);await db.SaveChangesAsync();await Post("MAU-TS","Assets","AssetIncrease","211","111",24000000,b.Id,when:month,assetId:asset.Id);
        }finally{http.HttpContext=null;}
    }
}
