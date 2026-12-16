using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.ViewModels;

namespace NhatTanAccounting.Services;
public class DocumentService(AccountingDbContext db, AccessService access)
{
    public async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> Begin() => db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable) : null;
    public async Task CheckPeriod(int company,DateOnly date)
    {
        // A company update lock serializes posting, stock costing, reversal and period locking.
        await db.LockCompany(company);
        var periods=await db.Periods.AsNoTracking().Where(x=>x.CompanyId==company && x.Start<=date && x.End>=date).ToListAsync();
        if(periods.Count!=1) throw new InvalidOperationException("Ngày hạch toán phải thuộc đúng một kỳ kế toán.");
        if(periods[0].Locked) throw new InvalidOperationException("Kỳ kế toán đã khóa.");
    }
    public async Task Validate(Document d,string? action=null)
    {
        var module=Modules.Get(d.Module);
        if(!module.Operations.Any(x=>x.Key==d.Operation)) throw new InvalidOperationException("Nghiệp vụ không thuộc phân hệ.");
        if(!await db.Branches.AnyAsync(x=>x.Id==d.BranchId && x.CompanyId==d.CompanyId)) throw new InvalidOperationException("Cơ sở không thuộc công ty.");
        if(d.Lines.Count==0 || d.Lines.Count>500) throw new InvalidOperationException("Chứng từ cần từ 1 đến 500 dòng.");
        if(string.IsNullOrWhiteSpace(d.Number) || d.Number.Length>30) throw new InvalidOperationException("Số chứng từ không hợp lệ.");
        if(d.DueDate<d.DocumentDate) throw new InvalidOperationException("Hạn thanh toán không được trước ngày chứng từ.");
        if(d.CounterpartyCompanyId.HasValue && (!await db.Companies.AnyAsync(x=>x.Id==d.CounterpartyCompanyId) || string.IsNullOrWhiteSpace(d.InternalReference))) throw new InvalidOperationException("Giao dịch nội bộ cần công ty đối ứng và mã tham chiếu.");
        if(d.PartyId.HasValue && !await db.Catalog.AnyAsync(x=>x.Id==d.PartyId&&x.CompanyId==d.CompanyId&&x.Active&&(x.BranchId==null||x.BranchId==d.BranchId)&&(x.Kind=="Customer"||x.Kind=="Supplier"||x.Kind=="Employee"))) throw new InvalidOperationException("Đối tượng không hợp lệ.");
        var accounts=await db.Accounts.Where(x=>x.CompanyId==d.CompanyId && x.Active).ToDictionaryAsync(x=>x.Id);
        var parentIds=await db.Accounts.Where(x=>x.CompanyId==d.CompanyId && x.ParentId!=null).Select(x=>x.ParentId!.Value).ToListAsync();
        foreach(var l in d.Lines)
        {
            if(l.Amount<=0 || decimal.Round(l.Amount,4)!=l.Amount || Math.Abs(l.Amount)>999999999999999m || decimal.Round(l.Quantity,4)!=l.Quantity) throw new InvalidOperationException("Số tiền phải dương, tối đa 4 số lẻ; số lượng tối đa 4 số lẻ.");
            if(!accounts.ContainsKey(l.DebitAccountId)||!accounts.ContainsKey(l.CreditAccountId)||parentIds.Contains(l.DebitAccountId)||parentIds.Contains(l.CreditAccountId)) throw new InvalidOperationException("Chỉ được hạch toán vào tài khoản chi tiết đang hoạt động của công ty.");
            if((accounts[l.DebitAccountId].RequiresParty||accounts[l.CreditAccountId].RequiresParty)&&d.PartyId==null) throw new InvalidOperationException("Tài khoản yêu cầu đối tượng công nợ.");
            foreach(var debit in new[]{true,false})
            {
                var category=accounts[debit?l.DebitAccountId:l.CreditAccountId].Category;
                var fund=debit?l.DebitFundId:l.CreditFundId;
                if(category is "Cash" or "Bank")
                {
                    var kind=category=="Cash"?"CashFund":"Bank";
                    var funds=await db.Catalog.Where(x=>x.CompanyId==d.CompanyId&&x.Kind==kind&&x.Active&&(x.BranchId==null||x.BranchId==l.BranchId)).Select(x=>x.Id).ToListAsync();
                    if(fund==null&&funds.Count==1)fund=funds[0];
                    if(fund==null||!funds.Contains(fund.Value))throw new InvalidOperationException("Chọn quỹ tiền mặt / tài khoản ngân hàng cho từng bên hạch toán tiền.");
                    if(debit)l.DebitFundId=fund;else l.CreditFundId=fund;
                }
                else if(fund!=null)throw new InvalidOperationException("Chỉ chọn quỹ / ngân hàng cho tài khoản tiền.");
            }
            if(l.DebitAccountId==l.CreditAccountId&&(l.DebitFundId==null||l.CreditFundId==null||l.DebitFundId==l.CreditFundId))throw new InvalidOperationException("Cùng tài khoản Nợ / Có chỉ hợp lệ khi chuyển giữa hai quỹ / tài khoản ngân hàng khác nhau.");
            await access.Require(d.CompanyId,l.BranchId,d.Module,action??(d.Id==0?"Create":"Edit"));
            foreach(var (id,kind) in new (int?,string)[]{(l.CostItemId,"CostItem"),(l.ItemId,"Item"),(l.WarehouseId,"Warehouse"),(l.DepartmentId,"Department")})
                if(id.HasValue&&!await db.Catalog.AnyAsync(x=>x.Id==id&&x.CompanyId==d.CompanyId&&x.Kind==kind&&x.Active&&(x.BranchId==null||x.BranchId==l.BranchId))) throw new InvalidOperationException("Danh mục dòng không thuộc công ty / cơ sở hoặc đã ngừng dùng.");
            if(l.Quantity!=0&&(l.ItemId==null||l.WarehouseId==null)) throw new InvalidOperationException("Dòng kho cần hàng hóa và kho.");
            if(l.AssetId.HasValue)
            {
                var asset=await db.Assets.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==l.AssetId&&x.CompanyId==d.CompanyId)??throw new InvalidOperationException("Tài sản không thuộc công ty.");
                await access.Require(d.CompanyId,asset.BranchId,asset.IsTool?"Tools":"Assets","View");
            }
            if(l.SettlesDocumentId.HasValue && !await db.Documents.AnyAsync(x=>x.Id==l.SettlesDocumentId&&x.CompanyId==d.CompanyId&&x.BranchId==l.BranchId&&x.PartyId==d.PartyId&&x.Status==DocumentStatus.Posted)) throw new InvalidOperationException("Chứng từ đối trừ phải đã ghi sổ, cùng đối tượng, công ty và cơ sở.");
        }
    }
    public async Task<Document> Save(DocumentForm f)
    {
        await access.Require(f.CompanyId,f.BranchId,f.Module,f.Id==0?"Create":"Edit");
        await using var tx=await Begin();
        await CheckPeriod(f.CompanyId,f.PostingDate);
        Document d;
        if(f.Id==0) {d=new(){CompanyId=f.CompanyId,BranchId=f.BranchId,CreatedBy=access.UserId}; db.Documents.Add(d);}
        else
        {
            d=await Get(f.Id,"Edit");
            if(d.CompanyId!=f.CompanyId||d.BranchId!=f.BranchId||d.Module!=f.Module) throw new InvalidOperationException("Không được đổi phạm vi chứng từ.");
            if(d.Status!=DocumentStatus.Draft) throw new InvalidOperationException("Chỉ được sửa chứng từ nháp.");
            await CheckPeriod(d.CompanyId,d.PostingDate);
            if(f.Version!=Convert.ToBase64String(d.RowVersion)) throw new DbUpdateConcurrencyException("Chứng từ đã thay đổi. Hãy tải lại.");
            db.DocumentLines.RemoveRange(d.Lines); d.Lines=[];
        }
        d.Number=f.Number.Trim();d.Module=f.Module;d.Operation=f.Operation;d.DocumentDate=f.DocumentDate;d.PostingDate=f.PostingDate;
        d.DueDate=f.DueDate;d.PartyId=f.PartyId;d.Description=f.Description??"";d.CounterpartyCompanyId=f.CounterpartyCompanyId;d.InternalReference=f.InternalReference;
        d.Lines=f.Lines.Select((l,i)=>new DocumentLine{Position=i+1,Description=l.Description??"",DebitAccountId=l.DebitAccountId,CreditAccountId=l.CreditAccountId,Amount=l.Amount,BranchId=l.BranchId==0?f.BranchId:l.BranchId,CostItemId=l.CostItemId,ItemId=l.ItemId,WarehouseId=l.WarehouseId,Quantity=l.Quantity,SettlesDocumentId=l.SettlesDocumentId,DebitFundId=l.DebitFundId,CreditFundId=l.CreditFundId,DepartmentId=l.DepartmentId,AssetId=l.AssetId}).ToList();
        await Validate(d);
        if(await db.Documents.AnyAsync(x=>x.CompanyId==f.CompanyId&&x.Number==d.Number&&x.Id!=d.Id)) throw new InvalidOperationException("Số chứng từ đã tồn tại.");
        if(f.Files.Count>5 || f.Files.Sum(x=>x.Length)>10*1024*1024) throw new InvalidOperationException("Tối đa 5 tệp, tổng 10 MB.");
        foreach(var file in f.Files)
        {
            var ext=Path.GetExtension(file.FileName).ToLowerInvariant();
            if(!new[]{".pdf",".png",".jpg",".jpeg",".xlsx"}.Contains(ext)) throw new InvalidOperationException("Chỉ nhận PDF, ảnh và XLSX.");
            using var ms=new MemoryStream();await file.CopyToAsync(ms);
            d.Attachments.Add(new(){FileName=Path.GetFileName(file.FileName),Content=ms.ToArray()});
        }
        access.Audit(f.Id==0?"Create":"Edit","Document",d.Number,d.CompanyId,d.BranchId);
        await db.SaveChangesAsync(); if(tx!=null) await tx.CommitAsync();return d;
    }
    public async Task<Document> Get(long id,string action="View")
    {
        var d=await db.Documents.Include(x=>x.Lines).Include(x=>x.Attachments).SingleOrDefaultAsync(x=>x.Id==id)??throw new KeyNotFoundException("Không tìm thấy chứng từ.");
        await access.Require(d.CompanyId,d.BranchId,d.Module,action);
        foreach(var b in d.Lines.Select(x=>x.BranchId).Distinct()) await access.Require(d.CompanyId,b,d.Module,action);
        return d;
    }
    public async Task Transition(long id,string action,string version)
    {
        var meta=await db.Documents.AsNoTracking().Where(x=>x.Id==id).Select(x=>new{x.CompanyId,x.BranchId,x.Module}).SingleOrDefaultAsync()??throw new KeyNotFoundException("Không tìm thấy chứng từ.");
        await access.Require(meta.CompanyId,meta.BranchId,meta.Module,action=="Submit"||action=="Recall"?"Edit":action);
        await using var tx=await Begin();
        await db.LockCompany(meta.CompanyId);
        var d=await Get(id,action=="Submit"||action=="Recall"?"Edit":action);
        await db.Entry(d).ReloadAsync();
        await CheckPeriod(d.CompanyId,d.PostingDate);
        if(version!=Convert.ToBase64String(d.RowVersion)) throw new DbUpdateConcurrencyException("Chứng từ đã thay đổi. Hãy tải lại.");
        var company=await db.Companies.SingleAsync(x=>x.Id==d.CompanyId);
        switch(action)
        {
            case "Submit" when d.Status==DocumentStatus.Draft: d.Status=company.ApprovalRequired?DocumentStatus.Pending:DocumentStatus.Approved;break;
            case "Approve" when d.Status==DocumentStatus.Pending: d.Status=DocumentStatus.Approved;break;
            case "Recall" when d.Status is DocumentStatus.Pending or DocumentStatus.Approved: d.Status=DocumentStatus.Draft;break;
            case "Post" when d.Status==DocumentStatus.Approved || (!company.ApprovalRequired&&d.Status==DocumentStatus.Draft):
                if(await db.Ledger.AnyAsync(x=>x.DocumentId==id)) throw new InvalidOperationException("Chứng từ đã ghi sổ.");
                // Posting does not require Edit; validation rights are checked separately above.
                await Validate(d,"Post");
                await ValidateForPost(d);
                foreach(var l in d.Lines)
                {
                    foreach(var debit in new[]{true,false}) db.Ledger.Add(new(){DocumentId=d.Id,DocumentLineId=l.Id,CompanyId=d.CompanyId,BranchId=l.BranchId,IsDebit=debit,AccountId=debit?l.DebitAccountId:l.CreditAccountId,PartyId=d.PartyId,CostItemId=l.CostItemId,FinancialAccountId=debit?l.DebitFundId:l.CreditFundId,DepartmentId=l.DepartmentId,AssetId=l.AssetId,Date=d.PostingDate,Debit=debit?l.Amount:0,Credit=debit?0:l.Amount});
                    if(l.Quantity!=0) await PostStock(d,l);
                }
                d.Status=DocumentStatus.Posted;break;
            case "Unpost" when d.Status==DocumentStatus.Posted:
                if(await db.Statements.AnyAsync(x=>x.MatchedDocumentId==id)) throw new InvalidOperationException("Chứng từ đã đối soát ngân hàng. Bỏ đối soát trước khi bỏ ghi sổ.");
                if(await db.Documents.AnyAsync(x=>x.ReversesId==id)) throw new InvalidOperationException("Chứng từ đã có bút toán đảo.");
                if(await db.Ledger.Where(x=>x.DocumentLine.SettlesDocumentId==id).GroupBy(x=>x.AccountId).AnyAsync(g=>g.Sum(x=>x.Debit-x.Credit)!=0)) throw new InvalidOperationException("Chứng từ đã được thanh toán / bù trừ.");
                var stock=await db.Stock.Where(x=>x.DocumentId==id).ToListAsync();
                foreach(var s in stock) if(await db.Stock.AnyAsync(x=>x.CompanyId==s.CompanyId&&x.ItemId==s.ItemId&&x.WarehouseId==s.WarehouseId&&x.BranchId==s.BranchId&&x.Id>s.Id)) throw new InvalidOperationException("Kho đã có phát sinh tiếp theo. Hãy đảo bút toán.");
                db.Stock.RemoveRange(stock);db.Ledger.RemoveRange(await db.Ledger.Where(x=>x.DocumentId==id).ToListAsync());d.Status=DocumentStatus.Draft;break;
            case "Delete" when d.Status==DocumentStatus.Draft:
                if(await db.Allocations.AnyAsync(x=>x.DocumentId==id)||await db.Receipts.AnyAsync(x=>x.DocumentId==id)) throw new InvalidOperationException("Chứng từ có nguồn tích hợp / phân bổ; hãy điều chỉnh thay vì xóa.");
                db.Attachments.RemoveRange(d.Attachments);db.DocumentLines.RemoveRange(d.Lines);db.Documents.Remove(d);break;
            default: throw new InvalidOperationException("Thao tác không phù hợp trạng thái chứng từ.");
        }
        access.Audit(action,"Document",id,d.CompanyId,d.BranchId,d.Number);await db.SaveChangesAsync();
        if(action=="Post")
        {
            var totals=await db.Ledger.Where(x=>x.DocumentId==id).GroupBy(x=>x.DocumentId).Select(g=>new{D=g.Sum(x=>x.Debit),C=g.Sum(x=>x.Credit)}).SingleAsync();
            if(totals.D!=totals.C) throw new InvalidOperationException("Bút toán không cân đối.");
        }
        if(tx!=null) await tx.CommitAsync();
    }
    private async Task ValidateForPost(Document d)
    {
        if(d.Lines.Count==0) throw new InvalidOperationException("Chứng từ trống.");
        foreach(var l in d.Lines)
        {
            if(l.Amount<=0) throw new InvalidOperationException("Dòng hạch toán không hợp lệ.");
            foreach(var account in new[]{l.DebitAccountId,l.CreditAccountId})
                if(!await db.Accounts.AnyAsync(x=>x.Id==account&&x.CompanyId==d.CompanyId&&x.Active&&!db.Accounts.Any(c=>c.ParentId==x.Id))) throw new InvalidOperationException("Tài khoản không còn hoạt động hoặc không phải tài khoản chi tiết.");
        }
        var allocation=await db.Allocations.Include(x=>x.Asset).SingleOrDefaultAsync(x=>x.DocumentId==d.Id);
        if(allocation!=null)
        {
            var a=allocation.Asset;var offset=(allocation.Month.Year-a.Start.Year)*12+allocation.Month.Month-a.Start.Month;
            var regular=decimal.Round((a.Cost-a.Residual)/a.Months,4);var expected=offset==a.Months-1?a.Cost-a.Residual-regular*(a.Months-1):regular;
            if(d.Lines.Count!=1||d.Lines[0].AssetId!=a.Id||d.Lines[0].Amount!=expected||d.Lines[0].DebitAccountId!=a.ExpenseAccountId||d.Lines[0].CreditAccountId!=a.AccumulatedAccountId||d.PostingDate!=allocation.Month.AddMonths(1).AddDays(-1)||!a.Active)throw new InvalidOperationException("Chứng từ phân bổ không còn khớp hồ sơ và lịch phân bổ.");
        }
        if(d.ReversesId.HasValue)
        {
            var original=await db.Documents.AsNoTracking().Include(x=>x.Lines).SingleAsync(x=>x.Id==d.ReversesId);
            var debtAccounts=await db.Accounts.Where(x=>x.CompanyId==d.CompanyId&&(x.Category=="Receivable"||x.Category=="Payable"||x.Category=="Advance")).Select(x=>x.Id).ToListAsync();
            var source=original.Lines.OrderBy(x=>x.Position).ToArray();var dest=d.Lines.OrderBy(x=>x.Position).ToArray();
            if(original.Status!=DocumentStatus.Posted||original.CompanyId!=d.CompanyId||original.BranchId!=d.BranchId||original.PartyId!=d.PartyId||source.Length!=dest.Length)throw new InvalidOperationException("Chứng từ đảo không khớp chứng từ gốc.");
            for(int i=0;i<source.Length;i++)
            {
                var s=source[i];var t=dest[i];var settles=s.SettlesDocumentId??(debtAccounts.Contains(s.DebitAccountId)||debtAccounts.Contains(s.CreditAccountId)?original.Id:(long?)null);
                if(s.DebitAccountId!=t.CreditAccountId||s.CreditAccountId!=t.DebitAccountId||s.Amount!=t.Amount||s.BranchId!=t.BranchId||s.Quantity!=-t.Quantity||s.ItemId!=t.ItemId||s.WarehouseId!=t.WarehouseId||s.AssetId!=t.AssetId||s.CostItemId!=t.CostItemId||s.DebitFundId!=t.CreditFundId||s.CreditFundId!=t.DebitFundId||t.SettlesDocumentId!=settles)throw new InvalidOperationException("Chứng từ đảo phải giữ nguyên số tiền, chiều ngược và liên kết gốc.");
            }
            return;
        }
        foreach(var group in d.Lines.Where(x=>x.SettlesDocumentId.HasValue).GroupBy(x=>x.SettlesDocumentId!.Value))
        {
            var target=await db.Documents.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==group.Key);
            if(target==null||target.Status!=DocumentStatus.Posted||target.CompanyId!=d.CompanyId||target.PartyId!=d.PartyId||target.Id==d.Id) throw new InvalidOperationException("Chứng từ đối trừ không còn hợp lệ.");
            foreach(var branch in group.Select(x=>x.BranchId).Distinct())
            {
                if(branch!=target.BranchId)throw new InvalidOperationException("Đối trừ khác cơ sở.");
                var debtAccounts=await db.Ledger.Where(x=>x.DocumentId==target.Id&&(x.Account.Category=="Receivable"||x.Account.Category=="Payable"||x.Account.Category=="Advance")).Select(x=>x.AccountId).Distinct().ToListAsync();
                bool applied=false;
                foreach(var account in debtAccounts)
                {
                    var delta=group.Where(x=>x.BranchId==branch).Sum(x=>(x.DebitAccountId==account?x.Amount:0)-(x.CreditAccountId==account?x.Amount:0));
                    if(delta==0)continue;
                    var outstanding=await db.Ledger.Where(x=>x.AccountId==account&&(x.DocumentId==target.Id||x.DocumentLine.SettlesDocumentId==target.Id)).SumAsync(x=>x.Debit-x.Credit);
                    if(outstanding==0||Math.Sign(outstanding)==Math.Sign(delta)||Math.Abs(delta)>Math.Abs(outstanding))throw new InvalidOperationException("Số tiền đối trừ vượt số dư hoặc không đúng chiều công nợ.");
                    applied=true;
                }
                if(!applied)throw new InvalidOperationException("Dòng đối trừ phải hạch toán vào tài khoản công nợ / tạm ứng của chứng từ gốc.");
            }
        }
    }
    private async Task PostStock(Document d,DocumentLine l)
    {
        if(l.ItemId==null||l.WarehouseId==null) throw new InvalidOperationException("Dòng kho thiếu hàng / kho.");
        var movements=await db.Stock.Where(x=>x.CompanyId==d.CompanyId&&x.BranchId==l.BranchId&&x.ItemId==l.ItemId&&x.WarehouseId==l.WarehouseId).ToListAsync();
        movements.AddRange(db.Stock.Local.Where(x=>x.DocumentId==d.Id&&x.ItemId==l.ItemId&&x.WarehouseId==l.WarehouseId&&x.BranchId==l.BranchId&&x.Id==0));
        if(movements.Any(x=>x.Date>d.PostingDate)) throw new InvalidOperationException("Không được ghi lùi ngày kho khi đã có phát sinh sau.");
        var qty=movements.Sum(x=>x.Quantity);var value=movements.Sum(x=>x.Value);
        if(l.Quantity<0)
        {
            if(qty+l.Quantity<0) throw new InvalidOperationException("Xuất vượt tồn kho.");
            var cost=qty==-l.Quantity?value:decimal.Round(-l.Quantity*value/qty,4);
            if(l.Amount!=cost) throw new InvalidOperationException($"Giá xuất bình quân hiện tại là {cost:0.####}. Hãy cập nhật số tiền dòng kho.");
        }
        db.Stock.Add(new(){DocumentId=d.Id,DocumentLineId=l.Id,CompanyId=d.CompanyId,BranchId=l.BranchId,ItemId=l.ItemId.Value,WarehouseId=l.WarehouseId.Value,Quantity=l.Quantity,Value=l.Quantity>0?l.Amount:-l.Amount,Date=d.PostingDate});
    }
    public async Task<Document> Reverse(long id,DateOnly date,string number,string version)
    {
        var companyId=await db.Documents.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.CompanyId).SingleAsync();
        await using var tx=await Begin();await db.LockCompany(companyId);var original=await Get(id,"Unpost");await db.Entry(original).ReloadAsync();
        await access.Require(original.CompanyId,original.BranchId,original.Module,"Create");
        await CheckPeriod(original.CompanyId,date);
        if(await db.Ledger.Where(x=>x.DocumentLine.SettlesDocumentId==id).GroupBy(x=>x.AccountId).AnyAsync(g=>g.Sum(x=>x.Debit-x.Credit)!=0))throw new InvalidOperationException("Chứng từ đã được thanh toán / đối trừ. Hãy xử lý chứng từ thanh toán trước khi đảo.");
        if(original.Status!=DocumentStatus.Posted || original.RowVersion.Length==0||Convert.ToBase64String(original.RowVersion)!=version || await db.Documents.AnyAsync(x=>x.ReversesId==id)) throw new InvalidOperationException("Chỉ đảo chứng từ đã ghi sổ, chưa được đảo, với phiên bản hiện tại.");
        var debtAccounts=await db.Accounts.Where(x=>x.CompanyId==original.CompanyId&&(x.Category=="Receivable"||x.Category=="Payable"||x.Category=="Advance")).Select(x=>x.Id).ToListAsync();
        var f=new DocumentForm{CompanyId=original.CompanyId,BranchId=original.BranchId,Module=original.Module,Operation=original.Operation,Number=number,DocumentDate=date,PostingDate=date,PartyId=original.PartyId,Description="Đảo "+original.Number,CounterpartyCompanyId=original.CounterpartyCompanyId,InternalReference=original.InternalReference,Lines=original.Lines.OrderBy(l=>l.Position).Select(l=>new LineForm{Description="Đảo "+l.Description,DebitAccountId=l.CreditAccountId,CreditAccountId=l.DebitAccountId,Amount=l.Amount,BranchId=l.BranchId,CostItemId=l.CostItemId,ItemId=l.ItemId,WarehouseId=l.WarehouseId,Quantity=-l.Quantity,DebitFundId=l.CreditFundId,CreditFundId=l.DebitFundId,DepartmentId=l.DepartmentId,AssetId=l.AssetId,SettlesDocumentId=l.SettlesDocumentId??(debtAccounts.Contains(l.DebitAccountId)||debtAccounts.Contains(l.CreditAccountId)?original.Id:(long?)null)}).ToList()};
        var d=await Save(f);d.ReversesId=id;await db.SaveChangesAsync();access.Audit("ReverseDraft","Document",id,d.CompanyId,d.BranchId,$"Chứng từ đảo {d.Number}");await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return d;
    }
    public async Task LockPeriod(int id,bool locked,string reason)
    {
        if(string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần lý do khóa / mở kỳ.");
        var companyId=await db.Periods.AsNoTracking().Where(x=>x.Id==id).Select(x=>x.CompanyId).SingleAsync();
        await access.Require(companyId,null,"General","Lock");
        await using var tx=await Begin();await db.LockCompany(companyId);var p=await db.Periods.SingleAsync(x=>x.Id==id);
        await db.Entry(p).ReloadAsync();p.Locked=locked;access.Audit(locked?"Lock":"Unlock","Period",id,p.CompanyId,null,reason);
        await db.SaveChangesAsync();if(tx!=null) await tx.CommitAsync();
    }
    public async Task<long> ClosingDraft(int company,int branch,DateOnly from,DateOnly to,string number)
    {
        await access.Require(company,branch,"General","Create");await access.Require(company,branch,"Reports","View");
        if(from>to)throw new InvalidOperationException("Ngày kết chuyển không hợp lệ.");
        await using var tx=await Begin();await CheckPeriod(company,to);
        if(await db.Documents.AnyAsync(x=>x.CompanyId==company&&x.BranchId==branch&&x.Operation=="Closing"&&x.PostingDate==to))throw new InvalidOperationException("Ngày này đã có chứng từ kết chuyển của cơ sở. Xử lý chứng từ hiện tại trước.");
        var result=await db.Accounts.SingleOrDefaultAsync(x=>x.CompanyId==company&&x.Code=="911"&&x.Active)??throw new InvalidOperationException("Cần tài khoản 911.");
        var retained=await db.Accounts.SingleOrDefaultAsync(x=>x.CompanyId==company&&x.Code=="421"&&x.Active)??throw new InvalidOperationException("Cần tài khoản 421.");
        var totals=await db.Ledger.Where(x=>x.CompanyId==company&&x.BranchId==branch&&x.Date>=from&&x.Date<=to&&x.Document.Status==DocumentStatus.Posted&&(x.Account.Category=="Revenue"||x.Account.Category=="Expense")).GroupBy(x=>x.AccountId).Select(g=>new{AccountId=g.Key,Balance=g.Sum(x=>x.Debit-x.Credit)}).ToListAsync();
        var f=new DocumentForm{CompanyId=company,BranchId=branch,Module="General",Operation="Closing",Number=number,DocumentDate=to,PostingDate=to,Description=$"Kết chuyển {from:dd/MM/yyyy} – {to:dd/MM/yyyy}",Lines=[]};
        foreach(var a in totals.Where(x=>x.Balance!=0))f.Lines.Add(new(){BranchId=branch,Description="Kết chuyển doanh thu / chi phí",DebitAccountId=a.Balance>0?result.Id:a.AccountId,CreditAccountId=a.Balance>0?a.AccountId:result.Id,Amount=Math.Abs(a.Balance)});
        var net=-totals.Sum(x=>x.Balance);
        if(net!=0)f.Lines.Add(new(){BranchId=branch,Description="Kết chuyển kết quả kinh doanh",DebitAccountId=net>0?result.Id:retained.Id,CreditAccountId=net>0?retained.Id:result.Id,Amount=Math.Abs(net)});
        if(f.Lines.Count==0)throw new InvalidOperationException("Không có số dư doanh thu / chi phí cần kết chuyển.");
        var d=await Save(f);if(tx!=null)await tx.CommitAsync();return d.Id;
    }
}
