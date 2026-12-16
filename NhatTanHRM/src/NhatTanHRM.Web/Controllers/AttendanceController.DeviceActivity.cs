using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class AttendanceController
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDeviceActive(int id, bool active, Guid version, CancellationToken ct)
    {
        if (!ModelState.IsValid || id <= 0 || version == Guid.Empty) return BadRequest();
        var item = await db.AttendanceDevices.FindAsync([id], ct);
        if (item is null) return NotFound();
        var scope = await DeviceScope("AttendanceDevices.Edit", ct);
        if (scope is null || !item.IsRegistered || !scope.Allows(scope.EmployeeId, item.BranchId, null)) return Forbid();
        if (item.Version != version)
        {
            TempData["Error"] = "Thông tin thiết bị đã thay đổi. Tải lại danh sách rồi thử lại.";
            return RedirectToAction(nameof(Index));
        }
        item.IsActive = active;
        item.Version = Guid.NewGuid();
        try
        {
            var cancelled = await new AttendanceDeviceActivity(db).SaveAsync(item, User.FindFirstValue(ClaimTypes.NameIdentifier), ct);
            TempData["Success"] = active ? "Đã cho thiết bị hoạt động trở lại. Các lệnh đã hủy không tự chạy lại."
                : $"Đã dừng hoạt động thiết bị và hủy {cancelled} lệnh đang chờ.";
        }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "Thông tin thiết bị đã thay đổi. Tải lại danh sách rồi thử lại."; }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number == 51111)
        { TempData["Error"] = "Máy đang xử lý một lệnh. Chờ lệnh kết thúc rồi thử lại."; }
        return RedirectToAction(nameof(Index));
    }
}
