using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers.AuthorizationV2;

public sealed partial class AuthorizationV2Controller
{
    [HttpGet]
    public async Task<IActionResult> Sidebar(string? id, [FromServices] SidebarServiceV2 sidebar, CancellationToken ct)
    {
        id ??= Actor;
        if (id.Length > 450) return BadRequest();
        var model = await sidebar.BuildAsync(id, ct);
        return model is null ? NotFound() : View("Sidebar", model);
    }
    [HttpGet]
    public async Task<IActionResult> CreateRole(CancellationToken ct) => View("RoleDefinition", await administration.RoleDefinitionAsync(null, ct));
    [HttpGet]
    public async Task<IActionResult> EditRole(string? id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 450) return BadRequest();
        var model = await administration.RoleDefinitionAsync(id, ct);
        return model is null ? NotFound() : View("RoleDefinition", model);
    }
    [HttpGet]
    public async Task<IActionResult> RoleDetails(string? id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 450) return BadRequest();
        var model = await administration.RoleDefinitionAsync(id, ct);
        return model is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết nhóm vai trò", "AuthorizationV2", id,
            [new("Tên nhóm", model.Name), new("Mô tả", model.Description), new("Trạng thái", model.Active ? "Hoạt động" : "Ngừng sử dụng"),
             new("Tài khoản thuộc nhóm", model.Members.ToString()), new("Nhóm được bảo vệ", model.Protected ? "Có" : "Không")], EditAction: "EditRole", CanEdit: model.CanWrite, BackAction: "Roles"));
    }
    [HttpPost]
    public Task<IActionResult> CreateRole(AuthorizationRoleDefinitionFormV2 form, CancellationToken ct) => SaveRoleDefinition(null, form, false, ct);
    [HttpPost]
    public Task<IActionResult> EditRole(string? id, AuthorizationRoleDefinitionFormV2 form, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(id) ? Task.FromResult<IActionResult>(BadRequest()) : SaveRoleDefinition(id, form, false, ct);
    [HttpPost]
    public Task<IActionResult> DeleteRole(string? id, AuthorizationSelectionFormV2 form, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(id) ? Task.FromResult<IActionResult>(BadRequest()) :
            SaveRoleDefinition(id, new() { PolicyVersion = form.PolicyVersion, Reason = form.Reason }, true, ct);

    private async Task<IActionResult> SaveRoleDefinition(string? id, AuthorizationRoleDefinitionFormV2 form, bool delete, CancellationToken ct)
    {
        if (id?.Length > 450) return BadRequest();
        if (ModelState.IsValid)
        {
            try
            {
                var targetId = id ?? Guid.NewGuid().ToString();
                if (delete) await administration.DeleteRoleDefinitionAsync(Actor, targetId, form, ct);
                else await administration.SaveRoleDefinitionAsync(Actor, targetId, id is null, form, ct);
                TempData["Success"] = delete ? "Đã xóa nhóm vai trò và ghi nhật ký." : "Đã lưu nhóm vai trò và ghi nhật ký.";
                return delete ? RedirectToAction(nameof(Roles)) : this.RecordSaved(targetId, RedirectToAction(nameof(EditRole), new { id = targetId }), detailAction: nameof(RoleDetails));
            }
            catch (AuthorizationConfigurationConflictV2 error) { ModelState.AddModelError("", error.Message); Response.StatusCode = 409; }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (InvalidOperationException error) { ModelState.AddModelError("", error.Message); Response.StatusCode = 400; }
            catch (DbUpdateException) { ModelState.AddModelError("", "Không thể lưu nhóm. Tải lại trang và thử lại."); Response.StatusCode = 409; }
        }
        else Response.StatusCode = 400;
        var model = await administration.RoleDefinitionAsync(id, ct);
        if (model is null) return NotFound();
        if (!delete) { model.Name = form.Name; model.Description = form.Description; model.Active = form.Active; }
        model.Reason = form.Reason;
        return View("RoleDefinition", model);
    }
}
