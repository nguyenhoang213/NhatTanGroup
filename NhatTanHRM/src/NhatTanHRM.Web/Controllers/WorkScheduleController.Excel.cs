using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class WorkScheduleController
{
    [HttpPost]
    [RequestSizeLimit(8 * 1024 * 1024)]
    public IActionResult ExportExcel([FromBody] ScheduleExcelView? view)
    {
        if (!ModelState.IsValid || !ScheduleExcel.IsValid(view))
            return BadRequest(new { message = "Bảng lịch xuất không hợp lệ hoặc quá lớn. Hãy chọn ít ngày hoặc nhân viên hơn." });
        return File(ScheduleExcel.Create(view!),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"LichLamViec_{view!.Start:yyyyMMdd}_{view.End:yyyyMMdd}.xlsx");
    }
}
