using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed class CompanyDocumentService(ApplicationDbContext db, AuthorizationEngineV2 authorization, CompanyDocumentStorage storage)
{
    public async Task<bool> Can(string user,string action,CancellationToken ct) => (await authorization.CheckAsync(user,"Documents."+action,ct)).Allowed;
    private async Task<ScopeSnapshotV2> Scope(string user,string action,CancellationToken ct)
    {
        var decision=await authorization.CheckAsync(user,"Documents."+action,ct);
        if(!decision.Allowed || decision.Scope is not { IsValid:true } scope)throw new UnauthorizedAccessException();
        return scope;
    }
    private async Task<IQueryable<CompanyDocumentFolder>> Folders(string user,string action,CancellationToken ct,bool archived=false)
    {
        var scope=await Scope(user,action,ct);
        var view=await Scope(user,"View",ct);
        var query=db.CompanyDocumentFolders.Where(scope.Predicate<CompanyDocumentFolder>(x=>x.OwnerEmployeeId,x=>x.BranchId,x=>x.DepartmentId))
            .Where(view.Predicate<CompanyDocumentFolder>(x=>x.OwnerEmployeeId,x=>x.BranchId,x=>x.DepartmentId));
        return archived?query:query.Where(x=>!x.IsArchived);
    }
    private async Task<IQueryable<CompanyDocument>> Documents(string user,string action,CancellationToken ct)
    {
        var folders=await Folders(user,action,ct,true);
        return db.CompanyDocuments.Where(d=>folders.Any(f=>f.Id==d.FolderId));
    }
    private static Task<List<SelectListItem>> Choices(IQueryable<CompanyDocumentFolder> folders,CancellationToken ct) => folders.OrderBy(f=>f.Name).ThenBy(f=>f.Id)
        .Select(f=>new SelectListItem {Value=f.Id.ToString(),Text=f.Name+" · "+(f.Branch==null?"Toàn công ty":f.Branch.BranchName)+(f.Department==null?"":" / "+f.Department.DepartmentName)}).ToListAsync(ct);
    public Task<CompanyDocumentList> List(string user,string? keyword,int? folderId,bool archived,int page,int pageSize,CancellationToken ct) =>
        List(user,keyword,folderId,archived,page,pageSize,null,null,ct);
    public async Task<CompanyDocumentList> List(string user,string? keyword,int? folderId,bool archived,int page,int pageSize,int? branchId,int? departmentId,CancellationToken ct)
    {
        if(departmentId.HasValue&&!branchId.HasValue)throw new RequestRuleException("Chọn chi nhánh trước khi chọn phòng ban.");
        keyword=keyword?.Trim();if(keyword?.Length>200)keyword=keyword[..200];
        var scope=await Scope(user,"View",ct);
        var folders=await Folders(user,"View",ct,true);
        if(folderId.HasValue&&!await folders.AnyAsync(f=>f.Id==folderId,ct))throw new KeyNotFoundException();
        var query=(await Documents(user,"View",ct)).AsNoTracking().Where(d=>d.IsArchived==archived && (archived||!d.Folder.IsArchived));
        if(!string.IsNullOrWhiteSpace(keyword))query=query.Where(d=>d.Title.Contains(keyword)||d.DocumentCode!=null&&d.DocumentCode.Contains(keyword)||
            d.Description!=null&&d.Description.Contains(keyword)||d.Versions.Any(v=>v.FileName.Contains(keyword)));
        // Counts use the same permission, search and status predicates as the list.
        // They precede the selected organization/folder filter so sibling branches remain navigable.
        var counts=await query.GroupBy(d=>new{d.Folder.BranchId,d.Folder.DepartmentId})
            .Select(g=>new{g.Key.BranchId,g.Key.DepartmentId,Count=g.Count()}).ToArrayAsync(ct);
        var branchQuery=db.Branches.AsNoTracking().Where(b=>b.isActive||folders.Any(f=>f.BranchId==b.BranchId));
        if(scope.Kind==DataScopeV2.OwnBranch||scope.Kind==DataScopeV2.OwnDepartment)branchQuery=branchQuery.Where(b=>b.BranchId==scope.BranchId);
        else if(scope.Kind==DataScopeV2.CustomBranches){var ids=scope.CustomBranches.ToArray();branchQuery=branchQuery.Where(b=>ids.Contains(b.BranchId));}
        else if(scope.Kind==DataScopeV2.Self)branchQuery=branchQuery.Where(b=>b.BranchId==scope.BranchId||folders.Any(f=>f.BranchId==b.BranchId));
        var branches=await branchQuery.InDisplayOrder().Select(b=>new{b.BranchId,b.BranchName,b.WorkScope,b.isActive}).ToArrayAsync(ct);
        if(branchId.HasValue&&branches.All(b=>b.BranchId!=branchId.Value))throw new KeyNotFoundException();
        var departmentQuery=db.Departments.AsNoTracking().Where(d=>d.isActive||folders.Any(f=>f.DepartmentId==d.DepartmentId));
        if(scope.Kind==DataScopeV2.OwnDepartment)departmentQuery=departmentQuery.Where(d=>d.DepartmentId==scope.DepartmentId);
        else if(scope.Kind==DataScopeV2.Self)departmentQuery=departmentQuery.Where(d=>d.DepartmentId==scope.DepartmentId||folders.Any(f=>f.DepartmentId==d.DepartmentId));
        var departments=await departmentQuery.OrderBy(d=>d.DepartmentName).Select(d=>new{d.DepartmentId,d.DepartmentName}).ToArrayAsync(ct);
        var folderOrganizations=await folders.Select(f=>new{f.BranchId,f.DepartmentId}).Distinct().ToArrayAsync(ct);
        var nodes=branches.Select(b=>new CompanyDocumentBranchNode(b.BranchId,b.BranchName,b.isActive,counts.Where(c=>c.BranchId==b.BranchId).Sum(c=>c.Count),
            departments.Where(d=>b.WorkScope==BranchWorkScope.Department&&(scope.Kind!=DataScopeV2.Self||d.DepartmentId==scope.DepartmentId&&b.BranchId==scope.BranchId||
                folderOrganizations.Any(c=>c.BranchId==b.BranchId&&c.DepartmentId==d.DepartmentId)))
                .Select(d=>new CompanyDocumentDepartmentNode(d.DepartmentId,d.DepartmentName,counts.Where(c=>c.BranchId==b.BranchId&&c.DepartmentId==d.DepartmentId).Sum(c=>c.Count))).ToArray())).ToArray();
        var selectedBranch=branchId.HasValue?nodes.Single(b=>b.Id==branchId):null;
        var selectedDepartment=departmentId.HasValue?selectedBranch!.Departments.SingleOrDefault(d=>d.Id==departmentId):null;
        if(departmentId.HasValue&&selectedDepartment==null)throw new KeyNotFoundException();
        if(branchId.HasValue){query=query.Where(d=>d.Folder.BranchId==branchId);folders=folders.Where(f=>f.BranchId==branchId);}
        if(departmentId.HasValue){query=query.Where(d=>d.Folder.DepartmentId==departmentId);folders=folders.Where(f=>f.DepartmentId==departmentId);}
        if(folderId.HasValue)
        {
            if(!await folders.AnyAsync(f=>f.Id==folderId,ct))throw new KeyNotFoundException();
            query=query.Where(d=>d.FolderId==folderId);
        }
        if(!archived)folders=folders.Where(f=>!f.IsArchived||f.Id==folderId);
        var paging=await PageInfo.CreateAsync(query,page,pageSize,ct);
        var rows=await query.OrderByDescending(d=>d.UpdatedAt).ThenByDescending(d=>d.Id).Skip(paging.Offset).Take(paging.PageSize)
            .Select(d=>new CompanyDocumentListRow(d.Id,d.FolderId,d.Folder.Name,d.Title,d.DocumentCode,d.IsArchived,d.UpdatedAt,
                d.Versions.Select(v=>(int?)v.Number).Max()??0,
                d.Versions.OrderByDescending(v=>v.Number).Select(v=>v.FileName).FirstOrDefault()??"",
                d.Versions.OrderByDescending(v=>v.Number).Select(v=>(long?)v.Length).FirstOrDefault()??0)).ToListAsync(ct);
        return new(rows,await Choices(folders,ct),paging,keyword,folderId,archived,await Can(user,"Create",ct),await Can(user,"ManageFolders",ct))
        {BranchId=branchId,DepartmentId=departmentId,Branches=nodes,NavigationTotal=counts.Sum(c=>c.Count),
            SelectionName=selectedBranch==null?"Toàn bộ":selectedBranch.Name+(selectedDepartment==null?"":" / "+selectedDepartment.Name)};
    }
    public async Task<CompanyDocumentDetails> Details(string user,int id,CancellationToken ct)
    {
        var document=await (await Documents(user,"View",ct)).AsNoTracking().Include(d=>d.Folder).ThenInclude(f=>f.Branch)
            .Include(d=>d.Folder).ThenInclude(f=>f.Department).Include(d=>d.Versions).SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new KeyNotFoundException();
        return new(document,!document.IsArchived&&!document.Folder.IsArchived&&await Can(user,"Edit",ct),
            await Can(user,"Archive",ct),await Can(user,"Download",ct));
    }
    public async Task<CompanyDocumentForm> Editor(string user,int? id,CancellationToken ct)
    {
        var form=new CompanyDocumentForm();
        if(id.HasValue)
        {
            var document=await (await Documents(user,"Edit",ct)).AsNoTracking().SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new KeyNotFoundException();
            if(document.IsArchived)throw new RequestRuleException("Khôi phục tài liệu trước khi chỉnh sửa.");
            form=new(){Id=document.Id,FolderId=document.FolderId,Title=document.Title,DocumentCode=document.DocumentCode,Description=document.Description,
                IssuedOn=document.IssuedOn,RowVersion=Convert.ToBase64String(document.RowVersion)};
        }
        return await FillEditor(user,form,ct);
    }
    public async Task<CompanyDocumentForm> FillEditor(string user,CompanyDocumentForm form,CancellationToken ct)
    {
        form.Folders=await Choices(await Folders(user,form.Id==0?"Create":"Edit",ct),ct);
        return form;
    }
    private static void Version(byte[] current,string? supplied)
    {
        if(string.IsNullOrWhiteSpace(supplied)||supplied!=Convert.ToBase64String(current))throw new DbUpdateConcurrencyException("Tài liệu đã thay đổi. Hãy tải lại.");
    }
    private void Audit(string user,string entity,int id,string action,object? before,object? after) => db.AuditLogs.Add(new()
    {UserID=user,EntityName=entity,EntityID=id.ToString(),Action=action,CreatedAt=DateTime.UtcNow,
        OldValues=before==null?null:JsonSerializer.Serialize(before),NewValues=after==null?null:JsonSerializer.Serialize(after)});
    private static object Metadata(CompanyDocument d)=>new{d.Title,d.DocumentCode,d.Description,d.IssuedOn,d.FolderId,d.IsArchived};
    public async Task<int> Save(string user,CompanyDocumentForm form,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(form.Title)||form.Title.Trim().Length>240||form.DocumentCode?.Length>80||form.Description?.Length>4000||form.VersionNote?.Length>1000)
            throw new RequestRuleException("Kiểm tra tên, số/ký hiệu, mô tả và ghi chú tài liệu.");
        if(form.Id==0&&form.File==null)throw new RequestRuleException("Chọn tệp tài liệu để tải lên.");
        var action=form.Id==0?"Create":"Edit";
        var folder=await (await Folders(user,action,ct)).SingleOrDefaultAsync(f=>f.Id==form.FolderId,ct)??throw new KeyNotFoundException();
        CompanyDocument? existing=null;
        if(form.Id!=0)
        {
            existing=await (await Documents(user,"Edit",ct)).SingleOrDefaultAsync(d=>d.Id==form.Id,ct)??throw new KeyNotFoundException();
            if(existing.IsArchived)throw new RequestRuleException("Khôi phục tài liệu trước khi chỉnh sửa.");
            Version(existing.RowVersion,form.RowVersion);
        }
        StoredCompanyDocument? file=null;var committing=false;
        try
        {
            await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
            // Recheck the target under the same transaction, after validating the source scope.
            if(!await (await Folders(user,action,ct)).AnyAsync(f=>f.Id==folder.Id,ct))throw new KeyNotFoundException();
            if(form.File!=null)file=await storage.Save(form.File,ct);
            var row=existing??new CompanyDocument{CreatedByUserId=user,CreatedAt=DateTimeOffset.UtcNow};
            var before=existing==null?null:Metadata(row);
            row.Title=form.Title.Trim();row.DocumentCode=form.DocumentCode?.Trim();row.Description=form.Description?.Trim();row.IssuedOn=form.IssuedOn;
            row.FolderId=folder.Id;row.UpdatedAt=DateTimeOffset.UtcNow;
            if(existing==null)db.CompanyDocuments.Add(row);
            if(file!=null)
            {
                var number=existing==null?1:checked((await db.CompanyDocumentVersions.Where(v=>v.DocumentId==row.Id).MaxAsync(v=>(int?)v.Number,ct)??0)+1);
                row.Versions.Add(new(){Number=number,FileName=file.FileName,StoredName=file.StoredName,ContentType=file.ContentType,Length=file.Length,
                    Note=form.VersionNote?.Trim(),UploadedByUserId=user,UploadedAt=DateTimeOffset.UtcNow});
            }
            await db.SaveChangesAsync(ct);
            Audit(user,nameof(CompanyDocument),row.Id,existing==null?"Create":file==null?"Edit":"NewVersion",before,
                new{Document=Metadata(row),File=file==null?null:new{file.FileName,file.Length},VersionNote=form.VersionNote?.Trim()});
            await db.SaveChangesAsync(ct);committing=true;if(tx!=null)await tx.CommitAsync(ct);
            return row.Id;
        }
        catch
        {
            // A failed commit acknowledgement may already have committed SQL. Retain its file for reconciliation.
            if(file!=null&&!committing)storage.DeleteUncommitted(file.StoredName);
            throw;
        }
    }
    public async Task Archive(string user,int id,string? rowVersion,bool archived,CancellationToken ct)
    {
        await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var row=await (await Documents(user,"Archive",ct)).Include(d=>d.Folder).SingleOrDefaultAsync(d=>d.Id==id,ct)??throw new KeyNotFoundException();
        Version(row.RowVersion,rowVersion);
        if(!archived&&row.Folder.IsArchived)throw new RequestRuleException("Khôi phục thư mục trước khi khôi phục tài liệu.");
        var before=Metadata(row);row.IsArchived=archived;row.UpdatedAt=DateTimeOffset.UtcNow;
        Audit(user,nameof(CompanyDocument),row.Id,archived?"Archive":"Restore",before,Metadata(row));
        await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);
    }
    public async Task<(CompanyDocumentVersion Version,Stream Stream)> Download(string user,long versionId,CancellationToken ct)
    {
        var documents=await Documents(user,"Download",ct);
        var version=await db.CompanyDocumentVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==versionId&&documents.Any(d=>d.Id==v.DocumentId),ct)??throw new KeyNotFoundException();
        var stream=storage.Open(version.StoredName)??throw new KeyNotFoundException();
        return(version,stream);
    }
    public async Task<CompanyDocumentFolderList> FolderList(string user,CancellationToken ct) => new(
        await (await Folders(user,"View",ct,true)).AsNoTracking().Include(f=>f.Branch).Include(f=>f.Department).OrderBy(f=>f.Name).ToListAsync(ct),await Can(user,"ManageFolders",ct));
    public Task<CompanyDocumentFolderForm> FolderEditor(string user,int? id,CancellationToken ct) => FolderEditor(user,id,null,null,ct);
    public async Task<CompanyDocumentFolderForm> FolderEditor(string user,int? id,int? branchId,int? departmentId,CancellationToken ct)
    {
        var scope=await Scope(user,"ManageFolders",ct);
        var form=new CompanyDocumentFolderForm{BranchId=scope.Kind==DataScopeV2.All?null:scope.BranchId,DepartmentId=scope.Kind is DataScopeV2.OwnDepartment or DataScopeV2.Self?scope.DepartmentId:null};
        if(id.HasValue)
        {
            var folder=await (await Folders(user,"ManageFolders",ct,true)).AsNoTracking().SingleOrDefaultAsync(f=>f.Id==id,ct)??throw new KeyNotFoundException();
            form=new(){Id=folder.Id,Name=folder.Name,Description=folder.Description,BranchId=folder.BranchId,DepartmentId=folder.DepartmentId,RowVersion=Convert.ToBase64String(folder.RowVersion)};
        }
        else if(branchId.HasValue||departmentId.HasValue)
        {
            if(!branchId.HasValue)throw new RequestRuleException("Chọn chi nhánh trước khi chọn phòng ban.");
            form.BranchId=branchId;
            if(departmentId.HasValue)form.DepartmentId=departmentId;
            if(!scope.Allows(new(scope.EmployeeId,form.BranchId,form.DepartmentId))||
                scope.Kind==DataScopeV2.Self&&(form.BranchId!=scope.BranchId||form.DepartmentId!=scope.DepartmentId))throw new UnauthorizedAccessException();
            if(!await db.Branches.AnyAsync(b=>b.BranchId==form.BranchId&&b.isActive,ct)||
                form.DepartmentId.HasValue&&!await db.Departments.AnyAsync(d=>d.DepartmentId==form.DepartmentId&&d.isActive,ct))throw new KeyNotFoundException();
            await ValidateDepartmentBranch(form,ct);
        }
        return await FillFolderEditor(user,form,ct);
    }
    public async Task<CompanyDocumentFolderForm> FillFolderEditor(string user,CompanyDocumentFolderForm form,CancellationToken ct)
    {
        var scope=await Scope(user,"ManageFolders",ct);
        form.CanCompany=scope.Kind==DataScopeV2.All;
        var branches=db.Branches.AsNoTracking().Where(b=>b.isActive||b.BranchId==form.BranchId);
        if(scope.Kind!=DataScopeV2.All)
        {
            var ids=scope.Kind==DataScopeV2.CustomBranches?scope.CustomBranches.ToArray():scope.BranchId.HasValue?new[]{scope.BranchId.Value}:[];
            branches=branches.Where(b=>ids.Contains(b.BranchId));
        }
        form.Branches=await branches.InDisplayOrder().Select(b=>new SelectListItem{Value=b.BranchId.ToString(),Text=b.BranchName}).ToListAsync(ct);
        form.DepartmentBranchIds=await branches.Where(b=>b.WorkScope==BranchWorkScope.Department).Select(b=>b.BranchId).ToArrayAsync(ct);
        var departments=db.Departments.AsNoTracking().Where(d=>d.isActive||d.DepartmentId==form.DepartmentId);
        if(scope.Kind is DataScopeV2.OwnDepartment or DataScopeV2.Self)departments=departments.Where(d=>d.DepartmentId==scope.DepartmentId);
        form.Departments=await departments.OrderBy(d=>d.DepartmentName).Select(d=>new SelectListItem{Value=d.DepartmentId.ToString(),Text=d.DepartmentName}).ToListAsync(ct);
        return form;
    }
    private static object FolderMetadata(CompanyDocumentFolder f)=>new{f.Name,f.Description,f.BranchId,f.DepartmentId,f.OwnerEmployeeId,f.IsArchived};
    private async Task ValidateDepartmentBranch(CompanyDocumentFolderForm form,CancellationToken ct)
    {
        if(form.DepartmentId.HasValue&&!await db.Branches.AnyAsync(b=>b.BranchId==form.BranchId&&b.WorkScope==BranchWorkScope.Department,ct))
            throw new RequestRuleException("Phòng ban chỉ áp dụng cho chi nhánh Văn phòng.");
    }
    public async Task<int> SaveFolder(string user,CompanyDocumentFolderForm form,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(form.Name)||form.Name.Trim().Length>120||form.Description?.Length>1000)throw new RequestRuleException("Kiểm tra tên và mô tả thư mục.");
        var scope=await Scope(user,"ManageFolders",ct);
        var row=form.Id==0?new CompanyDocumentFolder{CreatedAt=DateTimeOffset.UtcNow,CreatedByUserId=user,OwnerEmployeeId=scope.EmployeeId}:
            await (await Folders(user,"ManageFolders",ct,true)).SingleOrDefaultAsync(f=>f.Id==form.Id,ct)??throw new KeyNotFoundException();
        if(form.Id!=0)Version(row.RowVersion,form.RowVersion);
        if(!scope.Allows(new(row.OwnerEmployeeId,form.BranchId,form.DepartmentId)))throw new UnauthorizedAccessException();
        if(scope.Kind==DataScopeV2.Self&&(form.BranchId!=scope.BranchId||form.DepartmentId!=scope.DepartmentId))throw new UnauthorizedAccessException();
        if(form.DepartmentId.HasValue&&!form.BranchId.HasValue)throw new RequestRuleException("Chọn chi nhánh khi giới hạn tài liệu theo phòng ban.");
        await ValidateDepartmentBranch(form,ct);
        if(form.BranchId is int branch&&!await db.Branches.AnyAsync(b=>b.BranchId==branch&&(b.isActive||row.BranchId==branch),ct)||
           form.DepartmentId is int department&&!await db.Departments.AnyAsync(d=>d.DepartmentId==department&&(d.isActive||row.DepartmentId==department),ct))
            throw new RequestRuleException("Chi nhánh hoặc phòng ban không còn hoạt động.");
        await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var before=form.Id==0?null:FolderMetadata(row);
        row.Name=form.Name.Trim();row.Description=form.Description?.Trim();row.BranchId=form.BranchId;row.DepartmentId=form.DepartmentId;row.UpdatedAt=DateTimeOffset.UtcNow;
        if(form.Id==0)db.CompanyDocumentFolders.Add(row);
        await db.SaveChangesAsync(ct);
        Audit(user,nameof(CompanyDocumentFolder),row.Id,form.Id==0?"Create":"Edit",before,FolderMetadata(row));
        await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);return row.Id;
    }
    public async Task ArchiveFolder(string user,int id,string? rowVersion,bool archived,CancellationToken ct)
    {
        await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        var row=await (await Folders(user,"ManageFolders",ct,true)).SingleOrDefaultAsync(f=>f.Id==id,ct)??throw new KeyNotFoundException();
        Version(row.RowVersion,rowVersion);
        if(archived&&await db.CompanyDocuments.AnyAsync(d=>d.FolderId==id&&!d.IsArchived,ct))throw new RequestRuleException("Lưu trữ các tài liệu trong thư mục trước.");
        var before=FolderMetadata(row);row.IsArchived=archived;row.UpdatedAt=DateTimeOffset.UtcNow;
        Audit(user,nameof(CompanyDocumentFolder),row.Id,archived?"Archive":"Restore",before,FolderMetadata(row));
        await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);
    }
}
