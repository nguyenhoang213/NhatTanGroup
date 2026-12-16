using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers
{
    [Authorize]

    public class HomeController(DashboardService dashboard, PermissionService permissions) : Controller
    {
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Index(int? branchId, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return BadRequest("Chi nhánh không hợp lệ.");

            var model = await dashboard.GetAsync(User, branchId, cancellationToken);
            return model is null ? NotFound("Chi nhánh không tồn tại.") : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Management(CancellationToken ct)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var scope = userId is null ? null : await permissions.GetScopeAsync(userId, "Dashboard.Manage", ct);
            if (scope is null || (!scope.Company && scope.BranchIds.Count == 0 && scope.DepartmentIds.Count == 0)) return Forbid();
            var model = await dashboard.GetAsync(User, null, ct, includeManagement: true);
            return model is null ? Forbid() : View(model);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
