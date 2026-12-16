using System.Data;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]

public sealed partial class AttendanceController(ApplicationDbContext db, PermissionService permissions,
    IDataProtectionProvider dataProtection) : Controller
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    private static readonly TimeSpan IsupProbeMaxAge = TimeSpan.FromSeconds(90);
    public static bool IsupCurrentlyOnline(AttendanceDevice device) =>
        device.IsupOnline && device.IsupLastSeenAt is { } lastSeen &&
        lastSeen >= DateTimeOffset.UtcNow - IsupProbeMaxAge;
    public static string LocalTime(DateTimeOffset? time) =>
        time?.ToOffset(Vietnam).ToString("dd/MM/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) ?? "—";
    public static string StatusName(AttendanceEventStatus status) => status switch
    {
        AttendanceEventStatus.Unclassified => "Chưa phân loại",
        AttendanceEventStatus.Unmapped => "Chưa ánh xạ",
        AttendanceEventStatus.Mapped => "Đã ánh xạ",
        AttendanceEventStatus.Rejected => "Lỗi tiếp nhận",
        _ => "Đã ghi nhận"
    };

    public async Task<IActionResult> Index(string tab = "registered", int page = 1, CancellationToken ct = default)
    {
        if (page < 1 || page > 100000) return BadRequest();
        if (tab is not ("registered" or "pending")) tab = "registered";
        var scope = await DeviceScope("AttendanceDevices.View", ct);
        if (scope is null) return Forbid();
        ViewBag.EditScope = await DeviceScope("AttendanceDevices.Edit", ct);
        ViewBag.EventScope = await DeviceScope("AttendanceEvents.View", ct);
        var branches = scope.BranchIds.ToArray();
        var devices = db.AttendanceDevices.AsNoTracking().Where(device =>
            scope.Company || device.BranchId != null && branches.Contains(device.BranchId.Value));
        var registered = await devices.Where(device => device.IsRegistered).OrderBy(device => device.Code)
            .Select(device => new DeviceRow(device, device.Branch == null ? "Chưa gán" : device.Branch.BranchName,
                db.AttendanceEvents.LongCount(record => record.DeviceId == device.Id &&
                    record.Status != AttendanceEventStatus.Rejected)) {
                EmployeeCount = db.AttendanceDeviceEmployeeMappings.Count(m => m.DeviceId == device.Id),
                LastVerifiedSync = db.BiometricDeviceSyncs.Where(s => s.DeviceId == device.Id).Max(s => s.VerifiedAt)
            }).ToListAsync(ct);
        var pending = scope.Company ? await db.AttendanceDevices.AsNoTracking().Where(device => !device.IsRegistered && (device.IsActive || device.IsupDeviceId != null))
            .OrderByDescending(device => device.LastContactAt).Take(100)
            .Select(device => new DeviceRow(device, "Chưa gán",
                db.AttendanceEvents.LongCount(record => record.DeviceId == device.Id))).ToListAsync(ct) : [];
        return View(new Dashboard(registered, pending, tab));
    }

    [HttpGet]
    public async Task<IActionResult> DeviceStatuses(CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceDevices.View", ct);
        if (scope is null) return Forbid();
        var branches = scope.BranchIds.ToArray();
        var devices = await db.AttendanceDevices.AsNoTracking()
            .Where(device => device.IsRegistered && (scope.Company ||
                device.BranchId != null && branches.Contains(device.BranchId.Value)))
            .Select(device => new { device.Id, device.IsActive, device.IsupDeviceId, device.IsupOnline,
                device.IsupLastSeenAt })
            .ToListAsync(ct);
        var cutoff = DateTimeOffset.UtcNow - IsupProbeMaxAge;
        return Json(devices.Select(device => new
        {
            device.Id,
            device.IsActive,
            Configured = device.IsupDeviceId != null,
            Online = device.IsupOnline && device.IsupLastSeenAt >= cutoff,
            Known = device.IsupLastSeenAt != null,
            LastSeen = LocalTime(device.IsupLastSeenAt)
        }));
    }

    public async Task<IActionResult> Device(int? id, CancellationToken ct)
    {
        var form = new AttendanceDeviceForm
        {
            Code = await BusinessCodeGenerator.NextAsync(db.AttendanceDevices.Select(device => device.Code), "TB", ct: ct)
        };
        if (id.HasValue)
        {
            var item = await db.AttendanceDevices.AsNoTracking().SingleOrDefaultAsync(device => device.Id == id, ct);
            if (item is null) return NotFound();
            var viewScope = await DeviceScope("AttendanceDevices.View", ct);
            if (viewScope is null || !item.IsRegistered && !viewScope.Company ||
                item.IsRegistered && !viewScope.Allows(viewScope.EmployeeId, item.BranchId, null)) return Forbid();
            form = new()
            {
                Id = item.Id, Code = item.Code, Name = item.Name, Model = item.Model, SerialNumber = item.SerialNumber,
                MacAddress = item.MacAddress, IpAddress = item.IpAddress, BranchId = item.BranchId ?? 0,
                IsupDeviceId = item.IsupDeviceId,
                HasIsupKey = item.IsupKeyCiphertext is not null,
                IsActive = item.IsRegistered ? item.IsActive : true,
                SilenceMinutes = item.SilenceMinutes, Note = item.Note, Version = item.Version.ToString()
            };
        }
        return await DeviceView(form, ct);
    }

    [HttpPost]
    public async Task<IActionResult> Device(AttendanceDeviceForm form, CancellationToken ct)
    {
        if (form.Id == 0)
        {
            form.Code = await BusinessCodeGenerator.NextAsync(db.AttendanceDevices.Select(device => device.Code), "TB", ct: ct);
            ModelState.Remove(nameof(form.Code));
        }
        var item = form.Id == 0 ? new AttendanceDevice() : await db.AttendanceDevices.FindAsync([form.Id], ct);
        if (item is null) return NotFound();
        form.HasIsupKey = item.IsupKeyCiphertext is not null;
        var editScope = await DeviceScope("AttendanceDevices.Edit", ct);
        if (editScope is null || !editScope.Allows(editScope.EmployeeId, form.BranchId, null) ||
            item.Id != 0 && (!item.IsRegistered && !editScope.Company ||
                item.IsRegistered && !editScope.Allows(editScope.EmployeeId, item.BranchId, null))) return Forbid();
        string? mac = null;
        try { mac = NormalizeMac(form.MacAddress); }
        catch (FormatException) { ModelState.AddModelError(nameof(form.MacAddress), "Địa chỉ MAC không hợp lệ."); }
        var serial = string.IsNullOrWhiteSpace(form.SerialNumber) ? null : form.SerialNumber.Trim().ToUpperInvariant();
        if (form.IpAddress is { } ip && !IPAddress.TryParse(ip, out _))
            ModelState.AddModelError(nameof(form.IpAddress), "Địa chỉ IP không hợp lệ.");
        if (!await db.Branches.AnyAsync(branch => branch.BranchId == form.BranchId &&
            (branch.isActive || branch.BranchId == item.BranchId), ct))
            ModelState.AddModelError(nameof(form.BranchId), "Chọn chi nhánh hợp lệ.");
        if (item.Id != 0 && (!Guid.TryParse(form.Version, out var version) || item.Version != version || item.Code != form.Code))
            ModelState.AddModelError("", "Dữ liệu đã thay đổi hoặc mã thiết bị đã được sửa. Tải lại biểu mẫu.");
        if (await db.AttendanceDevices.AnyAsync(device => device.Code == form.Code && device.Id != form.Id, ct))
            ModelState.AddModelError(nameof(form.Code), "Mã thiết bị đã tồn tại.");
        if (mac is not null && await db.AttendanceDevices.AnyAsync(device => device.Id != form.Id && device.MacAddress == mac, ct))
            ModelState.AddModelError(nameof(form.MacAddress), "MAC đã thuộc thiết bị khác.");
        if (serial is not null && await db.AttendanceDevices.AnyAsync(device => device.Id != form.Id && device.SerialNumber == serial, ct))
            ModelState.AddModelError(nameof(form.SerialNumber), "SerialNumber đã thuộc thiết bị khác.");
        if (!string.IsNullOrWhiteSpace(form.IsupDeviceId) &&
            await db.AttendanceDevices.AnyAsync(device => device.Id != form.Id &&
                device.IsupDeviceId == form.IsupDeviceId.Trim(), ct))
            ModelState.AddModelError(nameof(form.IsupDeviceId), "ISUP Device ID đã thuộc thiết bị khác.");
        if (!string.IsNullOrWhiteSpace(form.IsupKey))
        {
            if (string.IsNullOrWhiteSpace(form.IsupDeviceId))
                ModelState.AddModelError(nameof(form.IsupDeviceId), "Nhập ISUP Device ID trước khi lưu Encryption Password.");
            if (form.IsupKey.Length > 32 || form.IsupKey.Any(c => c is < '!' or > '~'))
                ModelState.AddModelError(nameof(form.IsupKey), "Encryption Password phải có tối đa 32 ký tự ASCII in được.");
            if (!Request.IsHttps && (HttpContext.Connection.RemoteIpAddress is not { } remote ||
                !IPAddress.IsLoopback(remote)))
                ModelState.AddModelError(nameof(form.IsupKey), "Chỉ nhập Encryption Password qua HTTPS hoặc trên localhost.");
        }
        if (item.IsupKeyCiphertext is not null &&
            !string.Equals(item.IsupDeviceId, form.IsupDeviceId?.Trim(), StringComparison.Ordinal) &&
            string.IsNullOrWhiteSpace(form.IsupKey) && !string.IsNullOrWhiteSpace(form.IsupDeviceId))
            ModelState.AddModelError(nameof(form.IsupKey), "Đổi ISUP Device ID cần nhập lại Encryption Password.");
        if (!ModelState.IsValid) return await DeviceView(form, ct);

        item.Code = form.Code;
        item.Name = form.Name.Trim();
        item.Model = form.Model;
        item.IpAddress = form.IpAddress;
        item.IsupDeviceId = string.IsNullOrWhiteSpace(form.IsupDeviceId) ? null : form.IsupDeviceId.Trim();
        if (item.IsupDeviceId is null) item.IsupKeyCiphertext = null;
        else if (!string.IsNullOrWhiteSpace(form.IsupKey))
            item.IsupKeyCiphertext = dataProtection.CreateProtector(IsupSecretProtection.Purpose).Protect(form.IsupKey);
        item.MacAddress = mac;
        item.SerialNumber = serial;
        item.BranchId = form.BranchId;
        item.IsRegistered = true;
        item.IsActive = form.IsActive;
        item.SilenceMinutes = form.SilenceMinutes;
        item.Note = form.Note;
        item.Version = Guid.NewGuid();
        if (item.Id == 0) db.AttendanceDevices.Add(item);
        try { await new AttendanceDeviceActivity(db).SaveAsync(item, User.FindFirstValue(ClaimTypes.NameIdentifier), ct); }
        catch (DbUpdateConcurrencyException) { ModelState.AddModelError("", "Dữ liệu đã thay đổi. Tải lại biểu mẫu."); }
        catch (SqlException error) when (error.Number == 51111)
        { ModelState.AddModelError("", "Máy đang xử lý một lệnh. Chờ lệnh kết thúc rồi thử lại."); }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        { ModelState.AddModelError(nameof(form.Code), "Mã thiết bị đã tồn tại."); }
        if (!ModelState.IsValid) return await DeviceView(form, ct);
        TempData["Success"] = "Đã lưu thiết bị.";
        return this.RecordSaved(item.Id, RedirectToAction(nameof(Index)), detailAction: nameof(DeviceDetails));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteDevice(int id, Guid version, CancellationToken ct)
    {
        var item = await db.AttendanceDevices.FindAsync([id], ct);
        if (item is null) return NotFound();

        var scope = await DeviceScope("AttendanceDevices.Edit", ct);
        if (scope is null || item.IsRegistered && !scope.Allows(scope.EmployeeId, item.BranchId, null) ||
            !item.IsRegistered && !scope.Company) return Forbid();

        var tab = item.IsRegistered ? "registered" : "pending";
        if (version != item.Version)
        {
            TempData["Error"] = "Thông tin thiết bị đã thay đổi. Tải lại danh sách trước khi xóa.";
            return RedirectToAction(nameof(Index), new { tab });
        }
        if (await db.AttendanceEvents.AnyAsync(record => record.DeviceId == id, ct))
        {
            TempData["Error"] = "Không thể xóa thiết bị đã có dữ liệu chấm công.";
            return RedirectToAction(nameof(Index), new { tab });
        }

        db.AttendanceDevices.Remove(item);
        try
        {
            await db.SaveChangesAsync(ct);
            TempData["Success"] = "Đã xóa thiết bị chấm công.";
        }
        catch (DbUpdateConcurrencyException)
        {
            TempData["Error"] = "Thông tin thiết bị đã thay đổi. Tải lại danh sách trước khi xóa.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Không thể xóa thiết bị vì còn dữ liệu liên quan.";
        }
        return RedirectToAction(nameof(Index), new { tab });
    }

    public async Task<IActionResult> Mappings(string? keyword, int? branchId, CancellationToken ct = default)
    {
        var scope = await DeviceScope("AttendanceMappings.View", ct);
        if (scope?.Company != true) return Forbid();
        keyword = keyword?.Trim();
        if (keyword?.Length > 100 || branchId is <= 0) return BadRequest("Bộ lọc ánh xạ không hợp lệ.");
        var employees = db.Employees.AsNoTracking().AsQueryable();
        if (branchId.HasValue) employees = employees.Where(item => item.BranchID == branchId);
        if (!string.IsNullOrWhiteSpace(keyword))
            employees = employees.Where(item => item.LastName.Contains(keyword) || item.FirstName.Contains(keyword) ||
                (item.LastName + " " + item.FirstName).Contains(keyword) || item.EmployeeCode.Contains(keyword));
        var employeeRows = await employees.OrderBy(item => item.Branch == null || item.Branch.SortOrder <= 0 ? int.MaxValue : item.Branch.SortOrder)
            .ThenBy(item => item.BranchID).ThenBy(item => item.LastName).ThenBy(item => item.FirstName).Select(item => new
        {
            Id = item.EmployeeID, item.EmployeeCode, item.LastName, item.FirstName, item.BranchID,
            BranchName = item.BranchID == null ? "Chưa có chi nhánh" : item.Branch.BranchName,
            PositionName = item.PositionID == null ? "Chưa có chức vụ" : item.Position.PositionName
        }).ToListAsync(ct);
        var ids = employeeRows.Select(item => item.Id).ToArray();
        var mappings = await db.AttendanceEmployeeMappings.AsNoTracking()
            .Where(item => ids.Contains(item.EmployeeId) && item.IsActive)
            .OrderByDescending(item => item.EffectiveFrom).ThenByDescending(item => item.Id).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var current = mappings.Where(item => item.EffectiveFrom <= now &&
                (item.EffectiveTo == null || item.EffectiveTo > now))
            .GroupBy(item => item.EmployeeId).ToDictionary(group => group.Key, group => group.First());
        var rows = employeeRows.Select(item =>
        {
            current.TryGetValue(item.Id, out var mapping);
            return new AttendanceMappingEmployeeRow(item.Id, item.EmployeeCode,
                item.LastName + " " + item.FirstName, item.BranchID, item.BranchName, item.PositionName,
                mapping?.Id, mapping?.DeviceEmployeeCode, mapping?.EffectiveFrom, mapping?.EffectiveTo,
                mapping is null ? null : Convert.ToBase64String(mapping.Version));
        }).ToList();
        var suggestedCodes = await db.AttendanceEvents.AsNoTracking()
            .Where(item => item.Status == AttendanceEventStatus.Unmapped && item.DeviceEmployeeCode != null)
            .Select(item => item.DeviceEmployeeCode!).Distinct().OrderBy(code => code).Take(500).ToListAsync(ct);
        return View(new AttendanceMappingsPage(keyword, branchId, rows, await Branches(ct, branchId), suggestedCodes,
            (await DeviceScope("AttendanceMappings.Edit", ct))?.Company == true,
            (await DeviceScope("AttendanceEvents.Reprocess", ct))?.Company == true));
    }

    public async Task<IActionResult> Mapping(int? id, CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceMappings.Edit", ct);
        if (scope?.Company != true) return Forbid();
        var form = new AttendanceMappingForm();
        if (id.HasValue)
        {
            var item = await db.AttendanceEmployeeMappings.AsNoTracking().SingleOrDefaultAsync(mapping => mapping.Id == id, ct);
            if (item is null) return NotFound();
            form = new()
            {
                Id = item.Id, EmployeeId = item.EmployeeId, DeviceEmployeeCode = item.DeviceEmployeeCode,
                EffectiveFrom = item.EffectiveFrom.ToOffset(Vietnam).DateTime, EffectiveTo = item.EffectiveTo?.ToOffset(Vietnam).DateTime,
                IsActive = item.IsActive, Version = Convert.ToBase64String(item.Version)
            };
        }
        return await MappingView(form, ct);
    }

    [HttpPost]
    public async Task<IActionResult> Mapping(AttendanceMappingForm form, CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceMappings.Edit", ct);
        if (scope?.Company != true) return Forbid();
        if (form.EffectiveFrom.Year < 1900 || form.EffectiveFrom.Year > 9998 ||
            form.EffectiveTo is { } end && (end <= form.EffectiveFrom || end.Year > 9998))
            ModelState.AddModelError(nameof(form.EffectiveTo), "Khoảng hiệu lực không hợp lệ.");
        if (!ModelState.IsValid) return await MappingView(form, ct);
        var from = InVietnam(form.EffectiveFrom);
        var to = form.EffectiveTo is { } endTime ? InVietnam(endTime) : (DateTimeOffset?)null;
        var code = form.DeviceEmployeeCode.Trim();
        if (code.Length == 0 || code.Any(character => character is < '0' or > '9'))
            ModelState.AddModelError(nameof(form.DeviceEmployeeCode), "ID nhân viên trên máy không hợp lệ.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var item = form.Id == 0 ? new AttendanceEmployeeMapping() : await db.AttendanceEmployeeMappings.FindAsync([form.Id], ct);
            if (item is null) return NotFound();
            if (item.Id != 0 && !string.Equals(Convert.ToBase64String(item.Version), form.Version, StringComparison.Ordinal))
                ModelState.AddModelError("", "Ánh xạ đã thay đổi. Tải lại biểu mẫu.");
            if (!await db.Employees.AnyAsync(employee => employee.EmployeeID == form.EmployeeId, ct))
                ModelState.AddModelError(nameof(form.EmployeeId), "Chọn nhân viên hợp lệ.");
            if (form.IsActive && await db.AttendanceEmployeeMappings.AnyAsync(mapping =>
                mapping.Id != form.Id && mapping.DeviceEmployeeCode == code &&
                mapping.IsActive && (mapping.EffectiveTo == null || mapping.EffectiveTo > from) &&
                (to == null || mapping.EffectiveFrom < to), ct))
                ModelState.AddModelError(nameof(form.DeviceEmployeeCode), "ID trên máy đã có ánh xạ trùng thời gian hiệu lực.");
            if (ModelState.IsValid)
            {
                item.EmployeeId = form.EmployeeId;
                item.DeviceEmployeeCode = code;
                item.EffectiveFrom = from;
                item.EffectiveTo = to;
                item.IsActive = form.IsActive;
                if (item.Id == 0) db.AttendanceEmployeeMappings.Add(item);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                if (Request.Headers["X-Mapping-Inline"] == "1")
                    return Json(new { success = true, message = "Đã lưu ánh xạ.", id = item.Id,
                        version = Convert.ToBase64String(item.Version), code = item.DeviceEmployeeCode });
                TempData["Success"] = "Đã lưu ánh xạ.";
                return this.RecordSaved(item.Id, RedirectToAction(nameof(Mappings)), detailAction: nameof(MappingDetails));
            }
            await transaction.RollbackAsync(ct);
        }
        catch (Exception error) when (error is DbUpdateConcurrencyException ||
            error is SqlException { Number: 1205 } || error.InnerException is SqlException { Number: 1205 })
        {
            await transaction.DisposeAsync();
            ModelState.AddModelError("", "Ánh xạ đang được cập nhật. Tải lại biểu mẫu và thử lại.");
        }
        return await MappingView(form, ct);
    }

    public async Task<IActionResult> Events([FromQuery] AttendanceFilter filter, CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceEvents.View", ct);
        if (scope is null || filter.BranchId is int requestedBranch && !scope.Allows(scope.EmployeeId, requestedBranch, null)) return Forbid();
        if (!ValidFilter(filter)) return BadRequest("Bộ lọc chấm công không hợp lệ.");
        var query = EventQuery(filter, scope);
        var count = await query.LongCountAsync(ct);
        var rows = await query.Skip((filter.Page - 1) * AttendanceEventsPage.PageSize)
            .Take(AttendanceEventsPage.PageSize).ToListAsync(ct);
        return View(new AttendanceEventsPage(filter, rows, count, await Branches(ct),
            new SelectList(await db.Departments.AsNoTracking().OrderBy(item => item.DepartmentName).ToListAsync(ct),
                "DepartmentId", "DepartmentName"), await Devices(ct)));
    }

    public async Task<IActionResult> Export([FromQuery] AttendanceFilter filter, CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceEvents.Export", ct);
        if (scope is null || filter.BranchId is int requestedBranch && !scope.Allows(scope.EmployeeId, requestedBranch, null)) return Forbid();
        if (!ValidFilter(filter)) return BadRequest("Bộ lọc chấm công không hợp lệ.");
        const int maxRows = 10000;
        var rows = await EventQuery(filter, scope).Take(maxRows + 1).ToListAsync(ct);
        if (rows.Count > maxRows) return BadRequest("Thu hẹp bộ lọc để xuất tối đa 10.000 sự kiện.");
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chấm công");
        sheet.Cell(1, 1).Value = "Dữ liệu chấm công · giờ Việt Nam (UTC+07:00)";
        string[] headers = ["STT", "Mã nhân viên", "Họ tên", "Chi nhánh nhân viên", "Chi nhánh chấm công",
            "Thiết bị", "Thời điểm chấm công", "Thời điểm nhận", "Phương thức", "Trạng thái", "Lỗi tiếp nhận"];
        for (var i = 0; i < headers.Length; i++) sheet.Cell(2, i + 1).Value = headers[i];
        sheet.Row(2).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(2);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var number = index + 3;
            sheet.Cell(number, 1).Value = index + 1;
            string?[] cells = [row.Code, row.Employee, row.HomeBranch, row.Branch, row.Device, LocalTime(row.Occurred),
                LocalTime(row.Received), row.Method, StatusName(row.Status), row.ErrorReason];
            for (var i = 0; i < cells.Length; i++) sheet.Cell(number, i + 2).Value = cells[i] ?? "";
        }
        sheet.Columns(1, headers.Length).Width = 22;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "cham-cong.xlsx");
    }

    public async Task<IActionResult> Resolve(long id, CancellationToken ct)
    {
        if (!await EventAllowed(id, "AttendanceEvents.Resolve", ct)) return Forbid();
        if (!await db.AttendanceEvents.AnyAsync(item => item.Id == id && item.Status == AttendanceEventStatus.Unmapped, ct))
            return NotFound();
        ViewBag.Employees = await Employees(ct);
        return View(id);
    }

    [HttpPost]
    public async Task<IActionResult> Resolve(long id, int employeeId, string? reason, CancellationToken ct)
    {
        if (!await EventAllowed(id, "AttendanceEvents.Resolve", ct)) return Forbid();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(reason) || reason.Length > 500 || actor is null ||
            !await db.Employees.AnyAsync(employee => employee.EmployeeID == employeeId, ct))
            return BadRequest("Chọn nhân viên hợp lệ và nhập lý do (tối đa 500 ký tự).");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var updated = await db.AttendanceEvents.Where(item => item.Id == id && item.Status == AttendanceEventStatus.Unmapped)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.EmployeeId, employeeId)
                .SetProperty(item => item.Status, AttendanceEventStatus.Mapped), ct);
        if (updated == 0) return Conflict("Sự kiện đã được xử lý hoặc không tồn tại.");
        db.AttendanceEventResolutions.Add(new() { EventId = id, EmployeeId = employeeId, ActorId = actor,
            Reason = reason.Trim(), CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Success"] = "Đã gán nhân viên và cập nhật trạng thái sự kiện.";
        return this.RecordSaved(id, RedirectToAction(nameof(Events)), detailAction: nameof(EventDetails));
    }

    [HttpPost]
    public async Task<IActionResult> Reprocess(int id, CancellationToken ct)
    {
        var scope = await DeviceScope("AttendanceEvents.Reprocess", ct);
        if (scope?.Company != true) return Forbid();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Forbid();
        const int batchSize = 25;
        var processed = 0;
        try
        {
            var mapping = await db.AttendanceEmployeeMappings.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == id && item.IsActive, ct);
            if (mapping is null) return NotFound();
            var lastId = await db.AttendanceEvents.AsNoTracking().Where(item =>
                    item.Status == AttendanceEventStatus.Unmapped &&
                    EF.Functions.Collate(item.DeviceEmployeeCode!, "Latin1_General_100_BIN2") == mapping.DeviceEmployeeCode &&
                    item.OccurredAt >= mapping.EffectiveFrom &&
                    (mapping.EffectiveTo == null || item.OccurredAt < mapping.EffectiveTo))
                .OrderByDescending(item => item.Id).Select(item => item.Id).FirstOrDefaultAsync(ct);
            while (lastId > 0)
            {
                mapping = await db.AttendanceEmployeeMappings.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == id && item.IsActive, ct);
                if (mapping is null) break;
                // Select a small candidate set before opening the serializable transaction.
                var candidateIds = await db.AttendanceEvents.AsNoTracking().Where(item =>
                        item.Id <= lastId && item.Status == AttendanceEventStatus.Unmapped &&
                        EF.Functions.Collate(item.DeviceEmployeeCode!, "Latin1_General_100_BIN2") == mapping.DeviceEmployeeCode &&
                        item.OccurredAt >= mapping.EffectiveFrom &&
                        (mapping.EffectiveTo == null || item.OccurredAt < mapping.EffectiveTo))
                    .OrderBy(item => item.Id).Select(item => item.Id).Take(batchSize).ToArrayAsync(ct);
                if (candidateIds.Length == 0) break;
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                mapping = await db.AttendanceEmployeeMappings.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == id && item.IsActive, ct);
                if (mapping is null)
                {
                    TempData["Error"] = $"Ánh xạ đã thay đổi sau khi xử lý {processed} sự kiện. Vui lòng tải lại trang.";
                    return MappingReprocessResult();
                }
                var candidates = await db.AttendanceEvents.Where(item => candidateIds.Contains(item.Id) &&
                        item.Status == AttendanceEventStatus.Unmapped &&
                        EF.Functions.Collate(item.DeviceEmployeeCode!, "Latin1_General_100_BIN2") == mapping.DeviceEmployeeCode &&
                        item.OccurredAt >= mapping.EffectiveFrom &&
                        (mapping.EffectiveTo == null || item.OccurredAt < mapping.EffectiveTo))
                    .OrderBy(item => item.Id).ToListAsync(ct);
                foreach (var item in candidates)
                {
                    item.EmployeeId = mapping.EmployeeId;
                    item.Status = AttendanceEventStatus.Mapped;
                    db.AttendanceEventResolutions.Add(new()
                    {
                        EventId = item.Id, EmployeeId = mapping.EmployeeId, ActorId = actor,
                        Reason = $"Xử lý lại theo ánh xạ #{mapping.Id}.", CreatedAt = DateTimeOffset.UtcNow
                    });
                }
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                processed += candidates.Count;
                db.ChangeTracker.Clear();
            }
            if (mapping is null)
            {
                TempData["Error"] = $"Ánh xạ đã thay đổi sau khi xử lý {processed} sự kiện. Vui lòng tải lại trang.";
                return MappingReprocessResult();
            }
            TempData["Success"] = processed == 0
                ? "Không còn sự kiện chưa ánh xạ phù hợp."
                : $"Đã ánh xạ {processed} sự kiện phù hợp.";
            return MappingReprocessResult();
        }
        catch (Exception error) when (!ct.IsCancellationRequested &&
            (error is SqlException { Number: 1205 or -2 } ||
             error.InnerException is SqlException { Number: 1205 or -2 or 2601 or 2627 } ||
             error is TaskCanceledException))
        {
            TempData["Error"] = $"Đã ánh xạ {processed} sự kiện; phần còn lại chưa hoàn tất. Hãy thử lại.";
            return MappingReprocessResult();
        }
    }

    private IActionResult MappingReprocessResult()
    {
        if (Request.Headers["X-Mapping-Inline"] != "1") return RedirectToAction(nameof(Mappings));
        var error = TempData["Error"] as string;
        var success = TempData["Success"] as string;
        return Json(new { success = error is null, message = error ?? success });
    }

    private IQueryable<AttendanceEventRow> EventQuery(AttendanceFilter filter, PermissionScopeSnapshot scope, long? eventId = null)
    {
        var records = db.AttendanceEvents.AsNoTracking();
        if (eventId.HasValue) records = records.Where(item => item.Id == eventId.Value);
        if (!scope.Company) records = records.Where(item => scope.BranchIds.Contains(item.BranchId));
        if (filter.BranchId is int branch) records = records.Where(item => item.Employee != null && item.Employee.BranchID == branch);
        if (filter.DepartmentId is int department) records = records.Where(item => item.Employee!.DepartmentID == department);
        if (filter.DeviceId is int device) records = records.Where(item => item.DeviceId == device);
        if (filter.Status is { } status) records = records.Where(item => item.Status == status);
        if (filter.Keyword?.Trim() is { Length: > 0 } keyword)
            records = records.Where(item => item.Employee!.EmployeeCode.Contains(keyword) ||
                (item.Employee.LastName + " " + item.Employee.FirstName).Contains(keyword) ||
                item.DeviceEmployeeCode!.Contains(keyword));
        if (filter.From is { } from)
        {
            var start = InVietnam(from.ToDateTime(TimeOnly.MinValue));
            records = records.Where(item => (item.OccurredAt ?? item.ReceivedAt) >= start);
        }
        if (filter.To is { } to)
        {
            var end = InVietnam(to.AddDays(1).ToDateTime(TimeOnly.MinValue));
            records = records.Where(item => (item.OccurredAt ?? item.ReceivedAt) < end);
        }
        return records.OrderByDescending(item => item.ReceivedAt).ThenByDescending(item => item.Id)
            .Select(item => new AttendanceEventRow(item.Id, item.Employee == null ? null : item.Employee.EmployeeCode,
                item.Employee == null ? null : item.Employee.LastName + " " + item.Employee.FirstName,
                item.Employee == null || item.Employee.Branch == null ? null : item.Employee.Branch.BranchName,
                item.Branch.BranchName, item.Device.Name, item.OccurredAt, item.ReceivedAt, item.DeviceEmployeeCode,
                item.Method, item.Kind, item.Status, item.ErrorReason));
    }

    private bool ValidFilter(AttendanceFilter filter) => ModelState.IsValid &&
        (filter.From is null || filter.From.Value.Year >= 1900) &&
        (filter.To is null || filter.To.Value.Year is >= 1900 and <= 9998) &&
        (filter.From is null || filter.To is null || filter.From <= filter.To);

    private async Task<IActionResult> DeviceView(AttendanceDeviceForm form, CancellationToken ct)
    {
        var keyErrors = ModelState.TryGetValue(nameof(form.IsupKey), out var entry)
            ? entry.Errors.Select(error => error.ErrorMessage).ToArray() : [];
        form.IsupKey = null;
        ModelState.Remove(nameof(form.IsupKey));
        foreach (var error in keyErrors) ModelState.AddModelError(nameof(form.IsupKey), error);
        ViewBag.Branches = await Branches(ct);
        return View("Device", form);
    }

    private async Task<IActionResult> MappingView(AttendanceMappingForm form, CancellationToken ct)
    {
        if (Request.Method == "POST" && Request.Headers["X-Mapping-Inline"] == "1")
            return BadRequest(new { success = false, message = string.Join(" ", ModelState.Values
                .SelectMany(value => value.Errors).Select(error => string.IsNullOrEmpty(error.ErrorMessage)
                    ? "Dữ liệu nhập không hợp lệ." : error.ErrorMessage).Distinct()) });
        ViewBag.Employees = await Employees(ct);
        return View("Mapping", form);
    }

    private async Task<SelectList> Branches(CancellationToken ct, int? selected = null) => new(
        await db.Branches.AsNoTracking().InDisplayOrder()
            .Select(item => new { item.BranchId, item.BranchName }).ToListAsync(ct), "BranchId", "BranchName", selected);

    private async Task<SelectList> Devices(CancellationToken ct) => new(
        await db.AttendanceDevices.AsNoTracking().OrderBy(item => item.Code)
            .Select(item => new { item.Id, Name = item.Code + " · " + item.Name }).ToListAsync(ct), "Id", "Name");

    private async Task<SelectList> Employees(CancellationToken ct) => new(
        await db.Employees.AsNoTracking().OrderBy(item => item.EmployeeCode).Select(item => new
        { item.EmployeeID, Name = item.EmployeeID + " · " + item.EmployeeCode + " · " + item.LastName + " " + item.FirstName }).ToListAsync(ct),
        "EmployeeID", "Name");

    private static DateTimeOffset InVietnam(DateTime time) =>
        new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Unspecified), Vietnam).ToUniversalTime();

    public sealed record DeviceRow(AttendanceDevice Device, string Branch, long ReceivedCount) { public int EmployeeCount { get; init; } public DateTimeOffset? LastVerifiedSync { get; init; } }
    public sealed record Dashboard(IReadOnlyList<DeviceRow> Registered, IReadOnlyList<DeviceRow> Pending, string Tab);

    private static string? NormalizeMac(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = new string(value.Trim().Where(c => c is not (':' or '-' or '.')).ToArray())
            .ToUpperInvariant();
        if (normalized.Length != 12 || normalized.Any(c => !Uri.IsHexDigit(c)))
            throw new FormatException("Địa chỉ MAC không hợp lệ.");
        return normalized;
    }

    private Task<PermissionScopeSnapshot?> DeviceScope(string code, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId is null ? Task.FromResult<PermissionScopeSnapshot?>(null) : permissions.GetScopeAsync(userId, code, ct);
    }

    private async Task<bool> DeviceAllowed(int id, PermissionScopeSnapshot scope, CancellationToken ct)
    {
        var branch = await db.AttendanceDevices.AsNoTracking().Where(item => item.Id == id && item.IsRegistered)
            .Select(item => item.BranchId).SingleOrDefaultAsync(ct);
        return branch.HasValue && scope.Allows(scope.EmployeeId, branch, null);
    }

    private async Task<bool> EventAllowed(long id, string code, CancellationToken ct)
    {
        var scope = await DeviceScope(code, ct);
        var branch = await db.AttendanceEvents.AsNoTracking().Where(item => item.Id == id)
            .Select(item => (int?)item.BranchId).SingleOrDefaultAsync(ct);
        return scope is not null && branch.HasValue && scope.Allows(scope.EmployeeId, branch, null);
    }
}
