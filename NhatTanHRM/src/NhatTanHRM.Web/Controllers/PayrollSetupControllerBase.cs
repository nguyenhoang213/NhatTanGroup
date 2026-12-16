using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

public abstract class PayrollSetupControllerBase : Controller
{
    protected string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    protected async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Dữ liệu nhập không hợp lệ.", errors = ModelState.Where(p => p.Value?.Errors.Count > 0).ToDictionary(p => p.Key, p => p.Value!.Errors.Select(e => e.ErrorMessage)) });
        try { return await action(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (PayrollFormulaException e) { return BadRequest(new { message = e.Message }); }
        catch (NhatTanHRM.Services.RequestRuleException e) { return BadRequest(new { message = e.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "Dữ liệu vừa thay đổi. Mở lại biểu mẫu trước khi lưu." }); }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 or 1205 })
        { return Conflict(new { message = "Mã hoặc phiên bản bị trùng, hoặc dữ liệu đang được người khác xử lý. Làm mới và thử lại." }); }
        catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number is 1205 or 51030)
        { return Conflict(new { message = "Dữ liệu đang được người khác xử lý. Làm mới và thử lại." }); }
    }
}
