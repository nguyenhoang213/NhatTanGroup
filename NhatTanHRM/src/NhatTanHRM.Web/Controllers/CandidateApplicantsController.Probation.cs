using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class CandidateApplicantsController
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ConvertToProbation(int id, [FromServices] CandidateProbationService conversion, CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var source = await conversion.Source(actor, id, ct);
        if (source == null) return NotFound();
        if (source.ConvertedEmployeeId != null) { TempData["Success"] = "Ứng viên đã được chuyển sang hồ sơ nhân viên."; return RedirectToAction(nameof(Details), new { id }); }
        if (source.Status != CandidateStatus.Hired) return BadRequest("Đánh dấu ứng viên đã tuyển dụng trước khi chuyển thử việc.");
        var parts = source.FullName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var form = new CandidateProbationForm { Id = id, RowVersion = Convert.ToBase64String(source.RowVersion),
            FirstName = parts.LastOrDefault() ?? "", LastName = string.Join(' ', parts.SkipLast(1)), StartsOn = CandidateProbationService.Today };
        await conversion.Populate(actor, form, source, ct);
        if (source.Branches.Count == 1 && form.Branches.Any(b => b.Value == source.Branches.Single().BranchId.ToString())) form.BranchId = source.Branches.Single().BranchId;
        return View(form);
    }

    [HttpPost, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ConvertToProbation(int id, CandidateProbationForm form,
        [FromServices] CandidateProbationService conversion, CancellationToken ct)
    {
        if (id != form.Id) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (ModelState.IsValid) try {
            await conversion.Convert(actor, form, ct);
            TempData["Success"] = "Đã chuyển ứng viên thành nhân viên thử việc. Hồ sơ nằm trong mục Nhân viên thử việc.";
            return this.RecordSaved(id, RedirectToAction(nameof(Details), new { id }));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException error) { ModelState.AddModelError("", error.Message); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ModelState.AddModelError("", "Hồ sơ vừa thay đổi hoặc đã chuyển thử việc. Hãy tải lại trang."); }
        catch (DbUpdateException) { Response.StatusCode = 409; ModelState.AddModelError("", "Dữ liệu vừa thay đổi. Hãy tải lại và kiểm tra hồ sơ nhân viên trước khi thử lại."); }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number == 1205) { Response.StatusCode = 409; ModelState.AddModelError("", "Có thao tác khác đang xử lý hồ sơ. Hãy tải lại và thử lại."); }
        catch (IOException) { ModelState.AddModelError("", "Không thể sao chép ảnh hoặc CV. Hồ sơ ứng viên được giữ nguyên; hãy kiểm tra tệp rồi thử lại."); }
        var source = await conversion.Source(actor, id, ct);
        if (source == null) return NotFound();
        await conversion.Populate(actor, form, source, ct);
        return View(form);
    }
}
