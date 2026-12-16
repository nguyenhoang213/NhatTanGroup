using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public partial class EmployeeController
{
    [HttpGet]
    public async Task<IActionResult> ReturnToWork(int id, [FromServices] EmployeeSeparationService service, CancellationToken ct)
    {
        try { return View(await service.PrepareReturnAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (RequestRuleException error) { TempData["Error"] = error.Message; return RedirectToAction(nameof(Index)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnToWork(int id, EmployeeReturnToWorkForm form,
        [FromServices] EmployeeSeparationService service, CancellationToken ct)
    {
        if (id != form.Id) return BadRequest("Mã nhân viên không khớp với yêu cầu.");
        if (ModelState.IsValid) try
        {
            await service.ReturnToWorkAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, form, ct);
            TempData["Success"] = "Đã chuyển nhân viên sang trạng thái Đang làm việc.";
            return this.RecordSaved(id, RedirectToAction(nameof(Index)));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (RequestRuleException error) { Response.StatusCode = 400; ModelState.AddModelError("", error.Message); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ModelState.AddModelError("", "Hồ sơ vừa thay đổi. Hãy tải lại trước khi xác nhận quay lại làm việc."); }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number == 1205)
        { Response.StatusCode = 409; ModelState.AddModelError("", "Có thao tác khác đang cập nhật hồ sơ. Hãy tải lại và thử lại."); }
        form.Employee = await _context.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.EmployeeID == id, ct);
        return form.Employee is null ? NotFound() : View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Resign(int id, [FromServices] EmployeeSeparationService service, CancellationToken ct)
    {
        try { return View(await service.PrepareAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (RequestRuleException error) { TempData["Error"] = error.Message; return RedirectToAction(nameof(Index)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resign(int id, EmployeeResignationForm form,
        [FromServices] EmployeeSeparationService service, CancellationToken ct)
    {
        if (id != form.Id) return BadRequest("Mã nhân viên không khớp với yêu cầu.");
        if (ModelState.IsValid) try
        {
            await service.ResignAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, form, ct);
            TempData["Success"] = "Đã chuyển nhân viên sang trạng thái Đã nghỉ việc và ngừng hoạt động tài khoản liên kết (nếu có).";
            return this.RecordSaved(id, RedirectToAction(nameof(Index)));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (RequestRuleException error) { Response.StatusCode = 400; ModelState.AddModelError("", error.Message); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ModelState.AddModelError("", "Hồ sơ hoặc tài khoản vừa thay đổi. Hãy tải lại trước khi xác nhận nghỉ việc."); }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number == 1205)
        { Response.StatusCode = 409; ModelState.AddModelError("", "Có thao tác khác đang cập nhật hồ sơ. Hãy tải lại và thử lại."); }
        form.Employee = await _context.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.EmployeeID == id, ct);
        return form.Employee is null ? NotFound() : View(form);
    }
}
