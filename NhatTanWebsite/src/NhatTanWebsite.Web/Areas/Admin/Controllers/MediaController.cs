using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"), Route("admin/media"), Authorize]
public sealed class MediaController(WebsiteDbContext db,MediaService media,ContentService content) : Controller
{
    [HttpGet(""),Authorize(Policy="media.view")]
    public async Task<IActionResult> Index(string q="",string folder="",int page=1)
    {
        var query=db.Media.AsNoTracking().AsQueryable();
        if (q!="") query=query.Where(x => x.Name.Contains(q) || x.Alt.Contains(q));
        if (folder!="") query=query.Where(x => x.Folder==folder);
        ViewBag.Folders=await db.Media.Select(x => x.Folder).Distinct().ToListAsync(); ViewBag.Q=q; ViewBag.Folder=folder;
        ViewBag.Page=Math.Max(1,page); ViewBag.Pages=(int)Math.Ceiling(await query.CountAsync()/24d);
        return View(await query.OrderByDescending(x => x.CreatedAt).Skip((Math.Max(1,page)-1)*24).Take(24).ToListAsync());
    }
    [HttpPost("upload"),Authorize(Policy="media.create"),RequestSizeLimit(52*1024*1024)]
    public async Task<IActionResult> Upload(List<IFormFile> files,string folder="Chung",CancellationToken ct=default)
    {
        if (files.Count is 0 or >10) { TempData["Error"]="Mỗi lượt chọn 1–10 ảnh."; return RedirectToAction(nameof(Index)); }
        var errors=new List<string>();
        foreach (var file in files)
            try { var asset=await media.Upload(file,folder,ct); content.Log(User.Identity?.Name??"","Tải ảnh",asset.Id.ToString()); await db.SaveChangesAsync(ct); }
            catch (ArgumentException e) { errors.Add($"{file.FileName}: {e.Message}"); }
        TempData[errors.Count==0?"Success":"Error"]=errors.Count==0?"Đã tải ảnh.":string.Join("; ",errors);
        return RedirectToAction(nameof(Index));
    }
    [HttpPost("edit/{id:guid}"),Authorize(Policy="media.edit")]
    public async Task<IActionResult> Edit(Guid id,string name,string alt,string description,string folder)
    {
        var item=await db.Media.FindAsync(id); if (item==null) return NotFound();
        if (string.IsNullOrWhiteSpace(name) || name.Length>200 || (alt?.Length??0)>300 || (description?.Length??0)>1000 || (folder?.Length??0)>120) return BadRequest();
        item.Name=name; item.Alt=alt??""; item.Description=description??""; item.Folder=folder??"Chung";
        content.Log(User.Identity?.Name??"","Sửa thông tin ảnh",id.ToString()); await db.SaveChangesAsync(); return RedirectToAction(nameof(Index));
    }
    [HttpPost("crop/{id:guid}"),Authorize(Policy="media.edit")]
    public async Task<IActionResult> Crop(Guid id,int width,int height,CancellationToken ct)
    {
        var item=await db.Media.FindAsync(id); if (item==null) return NotFound();
        if (width is <100 or >2200 || height is <100 or >2200) return BadRequest();
        // Derive a new reusable asset; references and the original remain untouched.
        var derived=await media.Crop(item,width,height,ct);
        content.Log(User.Identity?.Name??"","Cắt ảnh thành bản mới",derived.Id.ToString()); await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }
    [HttpPost("delete/{id:guid}"),Authorize(Policy="media.delete")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var item=await db.Media.FindAsync(id); if (item==null) return NotFound();
        if (await media.InUse(id)) { TempData["Error"]="Ảnh đang được nội dung hoặc lịch sử phiên bản sử dụng."; return RedirectToAction(nameof(Index)); }
        db.Media.Remove(item); content.Log(User.Identity?.Name??"","Xóa ảnh",id.ToString()); await db.SaveChangesAsync();
        foreach (var file in new[] { item.OriginalFile,item.WebFile,item.ThumbnailFile }) System.IO.File.Delete(media.PathFor("media",file));
        return RedirectToAction(nameof(Index));
    }
}
