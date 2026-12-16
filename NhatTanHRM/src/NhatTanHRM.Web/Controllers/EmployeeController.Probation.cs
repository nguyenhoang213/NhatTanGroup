using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public partial class EmployeeController
{
    [HttpGet]
    public async Task<IActionResult> Probation(string? branchId = null, bool? active = null, string? keyword = null, int page = 1, int pageSize = 25)
    {
        var ct = HttpContext.RequestAborted;
        var query = FilterEmployees(_context.Employees.AsNoTracking().Where(e => e.EmploymentStage == EmploymentStage.Probation), keyword, branchId, active);
        ViewBag.Pagination = await PageInfo.CreateAsync(query, page, pageSize, ct);
        var paging = (PageInfo)ViewBag.Pagination;
        ViewBag.Branches = await _context.Branches.AsNoTracking().InDisplayOrder().ToListAsync(ct);
        ViewBag.Keyword = keyword; ViewBag.BranchFilter = branchId; ViewBag.ActiveFilter = active;
        var rows = await query.Include(e => e.Branch).Include(e => e.Department).Include(e => e.Position)
            .OrderBy(e => e.ProbationEndDate == null).ThenBy(e => e.ProbationEndDate).ThenBy(e => e.EmployeeCode)
            .Skip(paging.Offset).Take(paging.PageSize).ToListAsync(ct);
        return View("Probation", rows);
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmOfficial(int id, CancellationToken ct)
    {
        var employee = await _context.Employees.AsNoTracking().Include(e => e.Branch).SingleOrDefaultAsync(e => e.EmployeeID == id, ct);
        if (employee == null) return NotFound();
        if (employee.EmploymentStage != EmploymentStage.Probation || !employee.isActive)
            return BadRequest("Nhân viên không còn trong giai đoạn thử việc đang hoạt động.");
        return View(new ConfirmOfficialForm { Id = id, Employee = employee, RowVersion = Convert.ToBase64String(employee.EmploymentStageVersion), OfficialFrom = CandidateProbationService.Today });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmOfficial(int id, ConfirmOfficialForm form,
        [FromServices] CandidateProbationService service, CancellationToken ct)
    {
        if (id != form.Id) return BadRequest();
        if (ModelState.IsValid) try {
            await service.ConfirmOfficial(User.FindFirstValue(ClaimTypes.NameIdentifier)!, form, ct);
            TempData["Success"] = "Đã xác nhận nhân viên chính thức. Mã nhân viên, hồ sơ và lịch làm việc được giữ nguyên.";
            return this.RecordSaved(id, RedirectToAction(nameof(Details), new { id }));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException error) { ModelState.AddModelError("", error.Message); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ModelState.AddModelError("", "Hồ sơ vừa thay đổi. Hãy tải lại trước khi xác nhận."); }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number == 1205) { Response.StatusCode = 409; ModelState.AddModelError("", "Có thao tác khác đang cập nhật hồ sơ. Hãy tải lại và thử lại."); }
        form.Employee = await _context.Employees.AsNoTracking().Include(e => e.Branch).SingleOrDefaultAsync(e => e.EmployeeID == id, ct);
        return form.Employee == null ? NotFound() : View(form);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RecruitmentFile(string id, string kind = "document", CancellationToken ct = default)
    {
        if (Path.GetFileName(id) != id || kind is not ("document" or "avatar")) return NotFound();
        var route = "/Employee/RecruitmentFile/" + id;
        var exists = kind == "avatar" ? await _context.EmployeeProfiles.AsNoTracking().AnyAsync(p => p.AvatarPath == route + "?kind=avatar", ct) :
            await _context.EmployeeDocuments.AsNoTracking().AnyAsync(d => d.FileName == id && d.FilePath == route, ct);
        if (!exists) return NotFound();
        var environment = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var path = Path.Combine(environment.ContentRootPath, "PrivateUploads", "Recruitment", id);
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return kind == "avatar" ? PhysicalFile(path, CandidateProbationService.ContentType(id)) :
            PhysicalFile(path, CandidateProbationService.ContentType(id), "CV-tuyen-dung" + Path.GetExtension(id));
    }
}
