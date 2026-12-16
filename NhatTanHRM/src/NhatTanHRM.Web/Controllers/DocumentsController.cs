using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize, AutoValidateAntiforgeryToken, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class DocumentsController(CompanyDocumentService documents) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet]
    public async Task<IActionResult> Index(string? keyword,int? folderId,bool archived=false,int page=1,int pageSize=25,int? branchId=null,int? departmentId=null,CancellationToken ct=default)
    {
        if(!ModelState.IsValid)return BadRequest("Bộ lọc tài liệu không hợp lệ.");
        try{return View(await documents.List(Actor,keyword,folderId,archived,page,pageSize,branchId,departmentId,ct));}
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){return BadRequest(error.Message);}
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        try{return View(await documents.Details(Actor,id,ct));}
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
    }
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        try{return View("Edit",await documents.Editor(Actor,null,ct));}
        catch(UnauthorizedAccessException){return Forbid();}
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id,CancellationToken ct)
    {
        try{return View(await documents.Editor(Actor,id,ct));}
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){TempData["Error"]=error.Message;return RedirectToAction(nameof(Details),new{id});}
    }
    [HttpPost,RequestSizeLimit(22*1024*1024)]
    public Task<IActionResult> Create(CompanyDocumentForm form,CancellationToken ct)
    {
        if(form.Id!=0)ModelState.AddModelError("","Yêu cầu tạo tài liệu không hợp lệ.");
        return Save(form,ct);
    }
    [HttpPost,RequestSizeLimit(22*1024*1024)]
    public Task<IActionResult> Edit(CompanyDocumentForm form,CancellationToken ct)
    {
        if(form.Id<=0)ModelState.AddModelError("","Chọn tài liệu cần sửa.");
        return Save(form,ct);
    }
    private static bool Conflict(Exception error) => error is DbUpdateConcurrencyException || error is DbUpdateException{InnerException:SqlException{Number:2601 or 2627}} || error is SqlException{Number:1205};
    private async Task<IActionResult> Save(CompanyDocumentForm form,CancellationToken ct)
    {
        try
        {
            if(form.Id==0&&form.File==null)ModelState.AddModelError(nameof(form.File),"Chọn tệp tài liệu để tải lên.");
            if(ModelState.IsValid)
            {
                var id=await documents.Save(Actor,form,ct);
                TempData["Success"]=form.Id==0?"Đã lưu tài liệu.":form.File==null?"Đã cập nhật thông tin tài liệu.":"Đã thêm phiên bản mới; các phiên bản trước được giữ nguyên.";
                return this.RecordSaved(id,RedirectToAction(nameof(Details),new{id}));
            }
        }
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){ModelState.AddModelError("",error.Message);}
        catch(Exception error) when(Conflict(error)){ModelState.AddModelError("","Tài liệu vừa thay đổi. Hãy tải lại trước khi lưu tiếp.");}
        try{return View("Edit",await documents.FillEditor(Actor,form,ct));}catch(UnauthorizedAccessException){return Forbid();}
    }
    [HttpPost]
    public async Task<IActionResult> Archive(int id,string? rowVersion,bool archived,CancellationToken ct)
    {
        try{await documents.Archive(Actor,id,rowVersion,archived,ct);TempData["Success"]=archived?"Đã lưu trữ tài liệu; các tệp và phiên bản được giữ nguyên.":"Đã khôi phục tài liệu.";}
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){TempData["Error"]=error.Message;}
        catch(Exception error) when(Conflict(error)){TempData["Error"]="Tài liệu vừa thay đổi. Hãy tải lại.";}
        return RedirectToAction(nameof(Details),new{id});
    }
    [HttpGet]
    public async Task<IActionResult> Download(long id,CancellationToken ct)
    {
        try
        {
            var file=await documents.Download(Actor,id,ct);
            Response.Headers["X-Content-Type-Options"]="nosniff";
            return File(file.Stream,file.Version.ContentType,file.Version.FileName);
        }
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
    }
    [HttpGet]
    public async Task<IActionResult> Folders(CancellationToken ct)
    {
        try{return View(await documents.FolderList(Actor,ct));}catch(UnauthorizedAccessException){return Forbid();}
    }
    [HttpGet]
    public async Task<IActionResult> Folder(int? id,CancellationToken ct,int? branchId=null,int? departmentId=null)
    {
        if(!ModelState.IsValid)return BadRequest("Bộ lọc thư mục không hợp lệ.");
        try{return View(await documents.FolderEditor(Actor,id,branchId,departmentId,ct));}
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){return BadRequest(error.Message);}
    }
    [HttpPost]
    public async Task<IActionResult> Folder(CompanyDocumentFolderForm form,CancellationToken ct)
    {
        try
        {
            if(ModelState.IsValid){await documents.SaveFolder(Actor,form,ct);TempData["Success"]="Đã lưu thư mục tài liệu.";return RedirectToAction(nameof(Folders));}
        }
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){ModelState.AddModelError("",error.Message);}
        catch(Exception error) when(Conflict(error)){ModelState.AddModelError("","Thư mục vừa thay đổi. Hãy tải lại.");}
        try{return View(await documents.FillFolderEditor(Actor,form,ct));}catch(UnauthorizedAccessException){return Forbid();}
    }
    [HttpPost]
    public async Task<IActionResult> ArchiveFolder(int id,string? rowVersion,bool archived,CancellationToken ct)
    {
        try{await documents.ArchiveFolder(Actor,id,rowVersion,archived,ct);TempData["Success"]=archived?"Đã lưu trữ thư mục.":"Đã khôi phục thư mục.";}
        catch(UnauthorizedAccessException){return Forbid();}catch(KeyNotFoundException){return NotFound();}
        catch(RequestRuleException error){TempData["Error"]=error.Message;}
        catch(Exception error) when(Conflict(error)){TempData["Error"]="Thư mục vừa thay đổi. Hãy tải lại.";}
        return RedirectToAction(nameof(Folders));
    }
}
