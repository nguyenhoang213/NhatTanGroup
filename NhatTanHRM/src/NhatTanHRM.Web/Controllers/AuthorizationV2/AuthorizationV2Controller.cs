using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;

// Separate administration surface; never enters the legacy business permission registry or grants.
namespace NhatTanHRM.Controllers.AuthorizationV2;

[Authorize(Roles = "SuperAdmin")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class AuthorizationV2Controller(AuthorizationAdministrationV2 administration,
    AuthorizationEngineV2 engine) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!await engine.IsSuperAdminAsync(Actor, HttpContext.RequestAborted)) { context.Result = new ForbidResult(); return; }
        await next();
    }
    [HttpGet] public IActionResult Index() => RedirectToAction(nameof(Defaults));
    [HttpGet] public async Task<IActionResult> Defaults(CancellationToken ct) => await Editor("Defaults", null, ct);
    [HttpGet] public async Task<IActionResult> Role(string id, CancellationToken ct) => await Editor("Role", id, ct);
    [HttpGet] public async Task<IActionResult> Account(string id, CancellationToken ct) => await Editor("Account", id, ct);
    [HttpGet] public async Task<IActionResult> Preview(string id, CancellationToken ct) => await Editor("Preview", id, ct);
    [HttpGet] public async Task<IActionResult> Roles(string? keyword, int page = 1, CancellationToken ct = default) => await List("Roles", keyword, page, ct);
    [HttpGet] public async Task<IActionResult> Accounts(string? keyword, int page = 1, CancellationToken ct = default) => await List("Accounts", keyword, page, ct);
    [HttpPost] public Task<IActionResult> Defaults(AuthorizationSelectionFormV2 form, CancellationToken ct) =>
        Save("Defaults", null, form, () => administration.SaveDefaultsAsync(Actor, form, ct), ct);
    [HttpPost] public Task<IActionResult> Role(string id, AuthorizationSelectionFormV2 form, CancellationToken ct) =>
        Save("Role", id, form, () => administration.SaveRoleAsync(Actor, id, form, ct), ct);
    [HttpPost] public Task<IActionResult> Account(string id, AuthorizationAccountFormV2 form, CancellationToken ct) =>
        Save("Account", id, form, () => administration.SaveAccountAsync(Actor, id, form, ct), ct);
    [HttpPost] public Task<IActionResult> Reset(string id, AuthorizationSelectionFormV2 form, CancellationToken ct) =>
        Save("Account", id, form, () => administration.ResetAsync(Actor, id, form, ct), ct);

    private async Task<IActionResult> Editor(string mode, string? id, CancellationToken ct)
    {
        if (id?.Length > 450) return BadRequest("Mã tài khoản hoặc vai trò không hợp lệ.");
        var model = await administration.EditorAsync(mode, id, ct);
        return model is null ? NotFound() : View("Editor", model);
    }
    private async Task<IActionResult> List(string mode, string? keyword, int page, CancellationToken ct)
    {
        if (keyword?.Length > 100 || page is < 1 or > 1_000_000) return BadRequest("Bộ lọc không hợp lệ.");
        return View("List", await administration.ListAsync(mode, keyword, page, ct));
    }
    private async Task<IActionResult> Save(string mode, string? id, AuthorizationSelectionFormV2 form, Func<Task> save, CancellationToken ct)
    {
        if (id?.Length > 450) return BadRequest("Mã tài khoản hoặc vai trò không hợp lệ.");
        if (ModelState.IsValid)
        {
            try
            {
                await save(); TempData["Success"] = "Đã lưu cấu hình phân quyền và lịch sử thay đổi.";
                return RedirectToAction(mode == "Defaults" ? nameof(Defaults) : mode == "Role" ? nameof(Role) : nameof(Account), new { id });
            }
            catch (AuthorizationConfigurationConflictV2 error) { ModelState.AddModelError("", error.Message); Response.StatusCode = 409; }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (InvalidOperationException error) { ModelState.AddModelError("", error.Message); Response.StatusCode = 400; }
            catch (DbUpdateException) { ModelState.AddModelError("", "Không thể lưu cấu hình. Tải lại trang và thử lại."); Response.StatusCode = 409; }
        }
        else Response.StatusCode = 400;
        var model = await administration.EditorAsync(mode, id, ct);
        if (model is null) return NotFound();
        model.Reason = form.Reason;
        if (form is AuthorizationAccountFormV2 account)
        {
            model.RoleId = account.RoleId; model.ScopeKind = account.ScopeKind; model.BranchIds = account.BranchIds;
            foreach (var row in model.Permissions) row.OverrideMode = account.Overrides.FirstOrDefault(o => o.Code == row.Code)?.Mode ?? 0;
        }
        else foreach (var row in model.Permissions) row.Selected = form.Codes.Contains(row.Code, StringComparer.Ordinal);
        return View("Editor", model);
    }
}
