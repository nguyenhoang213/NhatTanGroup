using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Controllers;

public sealed partial class AttendanceController
{
    [HttpGet]
    public async Task<IActionResult> EventDetails(long id, CancellationToken ct)
    {
        if (!await EventAllowed(id, "AttendanceEvents.View", ct)) return Forbid();
        var scope = await DeviceScope("AttendanceEvents.View", ct);
        if (scope is null) return Forbid();
        var row = await EventQuery(new AttendanceFilter(), scope, id).SingleOrDefaultAsync(ct);
        if (row is null) return NotFound();
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết sự kiện chấm công", "Attendance", id,
            [new("Nhân viên", row.Employee), new("Mã nhân viên", row.Code), new("Chi nhánh nhân viên", row.HomeBranch),
             new("Chi nhánh chấm công", row.Branch), new("Thiết bị", row.Device), new("ID trên thiết bị", row.DeviceCode),
             new("Thời điểm chấm công", LocalTime(row.Occurred)), new("Thời điểm nhận", LocalTime(row.Received)),
             new("Phương thức", row.Method), new("Trạng thái", StatusName(row.Status)), new("Lỗi tiếp nhận", row.ErrorReason)],
            EditAction: "Resolve", CanEdit: row.Status == NhatTanHRM.Models.AttendanceEventStatus.Unmapped,
            BackAction: "Events"));
    }
    [HttpGet]
    public async Task<IActionResult> DeviceDetails(int id, CancellationToken ct)
    {
        if (id <= 0) return NotFound();
        var original = await Device(id, ct);
        if (original is not ViewResult { Model: AttendanceDeviceForm form }) return original;
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết thiết bị chấm công", "Attendance", id,
            [new("Mã thiết bị", form.Code), new("Tên thiết bị", form.Name), new("Model", form.Model), new("Serial", form.SerialNumber),
             new("MAC", form.MacAddress), new("Địa chỉ IP", form.IpAddress), new("ISUP Device ID", form.IsupDeviceId),
             new("Khóa kết nối", form.HasIsupKey ? "Đã cấu hình" : "Chưa cấu hình"), new("Ngưỡng mất kết nối (phút)", form.SilenceMinutes.ToString()),
             new("Trạng thái", form.IsActive ? "Đang sử dụng" : "Ngừng sử dụng"), new("Ghi chú", form.Note)], EditAction: "Device"));
    }
    [HttpGet]
    public async Task<IActionResult> MappingDetails(int id, CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceMappings.View", ct);
        if (scope?.Company != true) return Forbid();
        var row = await db.AttendanceEmployeeMappings.AsNoTracking().Include(item => item.Employee).SingleOrDefaultAsync(item => item.Id == id, ct);
        if (row is null) return NotFound();
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết ánh xạ chấm công", "Attendance", id,
            [new("Nhân viên", row.Employee.LastName + " " + row.Employee.FirstName), new("Mã nhân viên", row.Employee.EmployeeCode), new("ID trên thiết bị", row.DeviceEmployeeCode),
             new("Hiệu lực từ", row.EffectiveFrom.ToOffset(Vietnam).ToString("dd/MM/yyyy HH:mm")), new("Hiệu lực đến", row.EffectiveTo?.ToOffset(Vietnam).ToString("dd/MM/yyyy HH:mm")),
             new("Trạng thái", row.IsActive ? "Hoạt động" : "Ngừng hoạt động")], EditAction: "Mapping"));
    }
}
public sealed partial class LeaveManagementController
{
    [HttpGet]
    public async Task<IActionResult> TypeDetails(int id, CancellationToken ct)
    {
        var row = await db.LeaveTypes.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        return row is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết loại nghỉ phép", "LeaveManagement", id,
            [new("Mã loại nghỉ", row.Code), new("Tên loại nghỉ", row.Name), new("Đơn vị", row.Unit switch { NhatTanHRM.Models.RequestUnit.Day => "Ngày", NhatTanHRM.Models.RequestUnit.Hour => "Giờ", _ => "Công" }), new("Hưởng lương", row.IsPaid ? "Có" : "Không"),
             new("Trừ phép năm", row.DeductAnnualLeave ? "Có" : "Không"), new("Yêu cầu minh chứng", row.RequiresEvidence ? "Có" : "Không"),
             new("Trạng thái", row.IsActive ? "Đang sử dụng" : "Ngừng sử dụng")], EditAction: "Type"));
    }
}
