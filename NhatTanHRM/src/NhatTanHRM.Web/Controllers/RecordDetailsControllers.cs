using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Controllers;

public partial class BranchController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var row = await _context.Branches.AsNoTracking().SingleOrDefaultAsync(item => item.BranchId == id, HttpContext.RequestAborted);
        return row is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết chi nhánh", "Branch", id,
            [new("Mã chi nhánh", row.BranchCode), new("Tên chi nhánh", row.BranchName), new("Số thứ tự", row.SortOrder.ToString()),
             new("Địa chỉ", row.Address), new("Điện thoại", row.PhoneNumber), new("Trạng thái", row.isActive ? "Hoạt động" : "Ngừng hoạt động")]));
    }
}
public partial class DepartmentController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var row = await _context.Departments.AsNoTracking().Include(item => item.RequestReviewers).ThenInclude(item => item.Employee)
            .SingleOrDefaultAsync(item => item.DepartmentId == id, HttpContext.RequestAborted);
        return row is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết phòng ban", "Department", id,
            [new("Mã phòng ban", row.DepartmentCode), new("Tên phòng ban", row.DepartmentName), new("Mô tả", row.Description),
             new("Người duyệt đơn", string.Join("\n", row.RequestReviewers.Select(item => item.Employee.LastName + " " + item.Employee.FirstName))),
             new("Trạng thái", row.isActive ? "Hoạt động" : "Ngừng hoạt động")]));
    }
}
public partial class PositionController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var row = await _context.Positions.AsNoTracking().SingleOrDefaultAsync(item => item.PositionId == id, HttpContext.RequestAborted);
        return row is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết chức vụ", "Position", id,
            [new("Mã chức vụ", row.PositionCode), new("Tên chức vụ", row.PositionName), new("Mô tả", row.Description),
             new("Duyệt đơn liên phòng ban", row.CanApproveAllDepartments ? "Có" : "Không"), new("Trạng thái", row.isActive ? "Hoạt động" : "Ngừng hoạt động")]));
    }
}
public partial class ContractTypeController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var row = await _context.ContractTypes.AsNoTracking().SingleOrDefaultAsync(item => item.ContractTypeID == id, HttpContext.RequestAborted);
        return row is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết loại hợp đồng", "ContractType", id,
            [new("Mã loại hợp đồng", row.ContractTypeCode), new("Tên loại hợp đồng", row.ContractTypeName), new("Mô tả", row.Description),
             new("Trạng thái", row.isActive ? "Hoạt động" : "Ngừng hoạt động")]));
    }
}
public partial class AccountManagementController
{
    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var row = await _userManager.Users.AsNoTracking().Include(item => item.Employee).SingleOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (row is null) return NotFound();
        var roles = await _userManager.GetRolesAsync(row);
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết tài khoản", "AccountManagement", id,
            [new("Tên đăng nhập", row.UserName), new("Email", row.Email), new("Nhân viên liên kết", row.Employee is null ? "Chưa liên kết" : row.Employee.LastName + " " + row.Employee.FirstName),
             new("Vai trò", string.Join(", ", roles)), new("Trạng thái", row.isActive ? "Hoạt động" : "Đã khóa")], CanEdit: !roles.Contains("SuperAdmin")));
    }
}
public partial class EmployeeController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var employee = await _context.Employees.AsNoTracking().AsSplitQuery().Include(item => item.Branch).Include(item => item.Department).Include(item => item.Position)
            .Include(item => item.Profile).Include(item => item.Educations).Include(item => item.EmergencyContacts).Include(item => item.BankAccounts).Include(item => item.Documents)
            .SingleOrDefaultAsync(item => item.EmployeeID == id, HttpContext.RequestAborted);
        return employee is null ? NotFound() : View(employee);
    }
}
