using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using System.Security.Claims;

namespace NhatTanHRM.Controllers
{

    public partial class BranchController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ApprovalWorkflowService workflow;
        private readonly PermissionService permissions;
        private readonly IConfiguration configuration;

        public BranchController(ApplicationDbContext context, ApprovalWorkflowService workflow, PermissionService permissions,
            IConfiguration configuration)
        {
            _context = context;
            this.workflow = workflow;
            this.permissions = permissions;
            this.configuration = configuration;
        }

        // Danh sách chi nhánh
        public async Task<IActionResult> Index(string? keyword = null)
        {
            keyword = keyword?.Trim();
            if (keyword?.Length > 100) return BadRequest();
            ViewBag.Keyword = keyword;
            var branches = await _context.Branches
                .AsNoTracking()
                .Where(d => keyword == null || keyword == "" || d.BranchCode.Contains(keyword) || d.BranchName.Contains(keyword) || (d.Address != null && d.Address.Contains(keyword)) || (d.PhoneNumber != null && d.PhoneNumber.Contains(keyword)))
                .InDisplayOrder()
                .ToListAsync();

            return View(branches);
        }

        // Hiển thị form thêm chi nhánh
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var branch = new Branch
            {
                BranchCode = await GenerateBranchCode(),
                SortOrder = await NextSortOrder()
            };

            return View(branch);
        }

        // Xử lý khi nhấn nút Lưu
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Branch branch, int? suggestedSortOrder)
        {
            if (!Enum.IsDefined(branch.WorkScope)) ModelState.AddModelError(nameof(Branch.WorkScope), "Phạm vi công việc không hợp lệ.");
            using var metadata = _context.SuspendAuthorizationScopeV2();
            await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            await _context.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource='branches-create-order', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51030, 'Branches are being updated.', 1;");
            if (branch.SortOrder == suggestedSortOrder || !ModelState.ContainsKey(nameof(Branch.SortOrder)))
            {
                branch.SortOrder = await NextSortOrder();
                ModelState.Remove(nameof(Branch.SortOrder));
            }
            // Tự động sinh mã chi nhánh ở phía máy chủ
            branch.BranchCode = await GenerateBranchCode();

            // Loại bỏ lỗi validation cũ của mã được gửi từ form
            ModelState.Remove(nameof(Branch.BranchCode));
            if (!string.IsNullOrWhiteSpace(branch.BranchName) && await _context.Branches.AnyAsync(x => x.BranchName == branch.BranchName.Trim()))
                ModelState.AddModelError(nameof(Branch.BranchName), "Tên danh mục đã tồn tại. Chọn danh mục hiện có hoặc dùng tên khác.");

            if (!TryValidateModel(branch))
            {
                return View(branch);
            }

            _context.Branches.Add(branch);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = "Thêm chi nhánh thành công!";

            return this.RecordSaved(branch.BranchId, RedirectToAction(nameof(Index)));
        }


        // Hiển thị thông tin chi nhánh cần sửa
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var branch = await _context.Branches.FindAsync(id);

            if (branch == null)
            {
                return NotFound();
            }

            ViewBag.RequestTypes = ApprovalRequestTypes.All;
            ViewBag.CanViewWorkflow = await permissions.AllowsAsync("ApprovalWorkflows.View",
                new PermissionResource(BranchId: branch.BranchId));
            return View(branch);
        }

        [HttpGet]
        public async Task<IActionResult> Workflows(int? id, string? requestType, CancellationToken ct)
        {
            var selectedType = requestType ?? ApprovalRequestTypes.All.First().Code;
            if (ApprovalRequestTypes.Find(selectedType) is null) return BadRequest("Loại đơn không hợp lệ.");
            if (!await permissions.AllowsAsync("ApprovalWorkflows.View", ct: ct)) return Forbid();
            var candidates = await _context.Branches.AsNoTracking().InDisplayOrder()
                .Select(branch => new ApprovalWorkflowBranch(branch.BranchId, branch.BranchName)).ToListAsync(ct);
            var branches = new List<ApprovalWorkflowBranch>();
            foreach (var branch in candidates)
                if (await permissions.AllowsAsync("ApprovalWorkflows.View", new PermissionResource(BranchId: branch.Id), ct))
                    branches.Add(branch);
            if (id.HasValue && !branches.Any(branch => branch.Id == id)) return Forbid();
            return View(new ApprovalWorkflowPage(branches, id ?? branches.FirstOrDefault()?.Id, selectedType));
        }

        [HttpGet]
        public async Task<IActionResult> WorkflowPanel(int id, string requestType, CancellationToken ct, bool allRequestTypes = false)
        {

            if (ApprovalRequestTypes.Find(requestType) is null) return BadRequest();
            if (!await permissions.AllowsAsync("ApprovalWorkflows.View", new PermissionResource(BranchId: id), ct))
                return Forbid();
            if (!await _context.Branches.AnyAsync(row => row.BranchId == id, ct)) return NotFound();
            var employees = await _context.Employees.AsNoTracking().Where(row => row.BranchID == id)
                .OrderBy(row => row.EmployeeCode)
                .Select(row => new BranchEmployeeRow(row.EmployeeID, row.EmployeeCode,
                    row.LastName + " " + row.FirstName,
                    row.Department == null ? null : row.Department.DepartmentName,
                    row.Position == null ? null : row.Position.PositionName,
                    row.PhoneNumber, row.isActive,
                    row.Profile == null ? null : row.Profile.AvatarPath)).ToListAsync(ct);
            var allConfigs = await _context.ApprovalWorkflows.AsNoTracking()
                .Where(row => row.BranchId == id && row.IsActive)
                .Include(row => row.Steps).ThenInclude(row => row.Approvers).ToListAsync(ct);
            var configs = allConfigs.Where(row => row.RequestTypeCode == requestType).ToList();
            var ids = (allRequestTypes ? allConfigs : configs).SelectMany(row => row.Steps).SelectMany(row => row.Approvers)
                .Select(row => row.EmployeeId).Distinct().ToArray();
            var names = await _context.Employees.AsNoTracking().Where(row => ids.Contains(row.EmployeeID))
                .ToDictionaryAsync(row => row.EmployeeID, row => row.LastName + " " + row.FirstName, ct);
            static int[] People(ApprovalWorkflow? config, byte level) => config?.Steps
                .SingleOrDefault(row => row.StepOrder == level)?.Approvers.Select(row => row.EmployeeId).ToArray() ?? [];
            string[] MatchingTypes(ApprovalWorkflow? current)
            {
                if (current is null) return [requestType];
                return ApprovalRequestTypes.All.Where(type => allConfigs.Any(other => other.RequestTypeCode == type.Code &&
                    other.EmployeeId == current.EmployeeId && other.DepartmentId == current.DepartmentId &&
                    People(other, 1).Order().SequenceEqual(People(current, 1).Order()) &&
                    People(other, 2).Order().SequenceEqual(People(current, 2).Order())))
                    .Select(type => type.Code).ToArray();
            }
            var branchDefault = configs.SingleOrDefault(row => row.EmployeeId == null && row.DepartmentId == null);
            var departmentDefaults = configs.Where(row => row.DepartmentId.HasValue).ToDictionary(row => row.DepartmentId!.Value,
                row => (People(row, 1), People(row, 2)));
            var employeeDepartments = await _context.Employees.AsNoTracking().Where(row => row.BranchID == id)
                .ToDictionaryAsync(row => row.EmployeeID, row => row.DepartmentID, ct);
            var departments = await _context.Departments.AsNoTracking().OrderBy(row => row.DepartmentName)
                .ToDictionaryAsync(row => row.DepartmentId, row => row.DepartmentName, ct);
            var overrides = configs.Where(row => row.EmployeeId.HasValue).ToDictionary(row => row.EmployeeId!.Value,
                row => (People(row, 1), People(row, 2)));
            var accounts = await _context.Users.AsNoTracking().Where(row => row.EmployeeID.HasValue &&
                    ids.Contains(row.EmployeeID.Value) && row.isActive &&
                    (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow) &&
                    row.Employee != null && row.Employee.isActive)
                .Select(row => new { row.Id, row.EmployeeID }).ToListAsync(ct);
            var definition = ApprovalRequestTypes.Find(requestType)!;
            var eligible = new HashSet<int>();
            foreach (var account in accounts)
                if (accounts.Count(row => row.EmployeeID == account.EmployeeID) == 1 &&
                    await workflow.CanReviewAsync(account.Id, definition, ct, id))
                    eligible.Add(account.EmployeeID!.Value);
            var invalid = new HashSet<int>();
            foreach (var employee in employees)
            {
                var own = overrides.TryGetValue(employee.Id, out var selection);
                var department = employeeDepartments.GetValueOrDefault(employee.Id);
                var inherited = department.HasValue && departmentDefaults.TryGetValue(department.Value, out var departmentSelection)
                    ? departmentSelection : (People(branchDefault, 1), People(branchDefault, 2));
                var first = own ? selection.Item1 : inherited.Item1;
                var second = own ? selection.Item2 : inherited.Item2;
                if (first.Length > 0 && !first.Any(eligible.Contains) ||
                    !second.Any(person => person != employee.Id && eligible.Contains(person)))
                    invalid.Add(employee.Id);
            }
            var employeeWorkflows = new Dictionary<int, IReadOnlyList<BranchEmployeeWorkflow>>();
            if (allRequestTypes)
            {
                var eligibility = new Dictionary<string, HashSet<int>> { [requestType] = eligible };
                foreach (var type in ApprovalRequestTypes.All.Where(type => type.Code != requestType))
                {
                    var allowed = new HashSet<int>();
                    foreach (var account in accounts)
                        if (accounts.Count(row => row.EmployeeID == account.EmployeeID) == 1 &&
                            await workflow.CanReviewAsync(account.Id, type, ct, id))
                            allowed.Add(account.EmployeeID!.Value);
                    eligibility[type.Code] = allowed;
                }
                invalid.Clear();
                foreach (var employee in employees)
                {
                    var rows = new List<BranchEmployeeWorkflow>();
                    var departmentId = employeeDepartments.GetValueOrDefault(employee.Id);
                    foreach (var type in ApprovalRequestTypes.All)
                    {
                        var branchOnly = type.Code is ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule;
                        var candidates = allConfigs.Where(row => row.RequestTypeCode == type.Code).ToArray();
                        var selected = !branchOnly ? candidates.SingleOrDefault(row => row.EmployeeId == employee.Id) : null;
                        var source = selected is null ? "default" : "override";
                        if (selected is null && !branchOnly && departmentId.HasValue)
                        {
                            selected = candidates.SingleOrDefault(row => row.EmployeeId == null && row.DepartmentId == departmentId);
                            if (selected is not null) source = "department";
                        }
                        selected ??= candidates.SingleOrDefault(row => row.EmployeeId == null && row.DepartmentId == null);
                        var first = People(selected, 1);
                        var second = People(selected, 2);
                        var allowed = eligibility[type.Code];
                        var valid = (first.Length == 0 ? type.Code != ApprovalRequestTypes.Payroll :
                            first.Any(person => allowed.Contains(person) && (type.Code != ApprovalRequestTypes.Payroll || person != employee.Id))) &&
                            second.Any(person => person != employee.Id && allowed.Contains(person));
                        rows.Add(new(employee.Id, type.Code, first, second, source, valid, branchOnly));
                    }
                    employeeWorkflows[employee.Id] = rows;
                    if (rows.Any(row => !row.Valid)) invalid.Add(employee.Id);
                }
            }
            return PartialView("_WorkflowPanel", new BranchWorkflowPanel
            {
                BranchId = id, RequestTypeCode = requestType, Employees = employees,
                DefaultLevel1 = People(branchDefault, 1), DefaultLevel2 = People(branchDefault, 2),
                ApproverNames = names, Overrides = overrides, InvalidEmployeeIds = invalid,
                Departments = departments, EmployeeDepartments = employeeDepartments, DepartmentDefaults = departmentDefaults,
                DefaultRequestTypes = MatchingTypes(branchDefault),
                DepartmentRequestTypes = configs.Where(row => row.DepartmentId.HasValue)
                    .ToDictionary(row => row.DepartmentId!.Value, MatchingTypes),
                EmployeeRequestTypes = employees.ToDictionary(row => row.Id,
                    row => MatchingTypes(configs.SingleOrDefault(config => config.EmployeeId == row.Id))),
                EmployeeConfiguredRequestTypes = employees.ToDictionary(row => row.Id,
                    row => ApprovalRequestTypes.All.Where(type => allConfigs.Any(config => config.EmployeeId == row.Id && config.RequestTypeCode == type.Code))
                        .Select(type => type.Code).ToArray()),
                CanEdit = await permissions.AllowsAsync("ApprovalWorkflows.Edit", new PermissionResource(BranchId: id), ct),
                AllRequestTypes = allRequestTypes, EmployeeWorkflows = employeeWorkflows
            });
        }

        [HttpGet]
        public async Task<IActionResult> EmployeesPanel(int id, CancellationToken ct)
        {
            if (!await permissions.AllowsAsync("Employees.View", new PermissionResource(BranchId: id), ct))
                return Forbid();
            if (!await _context.Branches.AnyAsync(row => row.BranchId == id, ct)) return NotFound();
            var employees = await _context.Employees.AsNoTracking().Where(row => row.BranchID == id)
                .OrderBy(row => row.EmployeeCode).Select(row => new BranchEmployeeRow(row.EmployeeID,
                    row.EmployeeCode, row.LastName + " " + row.FirstName,
                    row.Department == null ? null : row.Department.DepartmentName,
                    row.Position == null ? null : row.Position.PositionName,
                    row.PhoneNumber, row.isActive, row.Profile == null ? null : row.Profile.AvatarPath))
                .ToListAsync(ct);
            return PartialView("_EmployeesPanel", employees);
        }

        [HttpGet]
        public async Task<IActionResult> SearchWorkflowApprovers(int id, string requestType, string? term, CancellationToken ct)
        {

            var definition = ApprovalRequestTypes.Find(requestType);
            if (definition is null || term?.Length > 80) return BadRequest();
            if (!await permissions.AllowsAsync("ApprovalWorkflows.View", new PermissionResource(BranchId: id), ct))
                return Forbid();
            term = term?.Trim();
            var employees = await _context.Employees.AsNoTracking()
                .Where(row => row.isActive && (term == null || row.EmployeeCode.Contains(term) ||
                    (row.LastName + " " + row.FirstName).Contains(term)))
                .OrderBy(row => row.LastName).ThenBy(row => row.FirstName).Take(30)
                .Select(row => new { row.EmployeeID, Name = row.LastName + " " + row.FirstName,
                    row.EmployeeCode, Branch = row.Branch.BranchName,
                    Department = row.Department == null ? null : row.Department.DepartmentName,
                    Position = row.Position == null ? null : row.Position.PositionName }).ToListAsync(ct);
            var ids = employees.Select(row => row.EmployeeID).ToArray();
            var accounts = await _context.Users.AsNoTracking().Where(row => row.EmployeeID.HasValue &&
                    ids.Contains(row.EmployeeID.Value) && row.isActive &&
                    (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow))
                .Select(row => new { row.EmployeeID, row.Id }).ToListAsync(ct);
            var eligible = new HashSet<int>();
            var grantsOnSave = new HashSet<int>();
            var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var canProvision = actorId is not null && await permissions.CanConfigureAuthorizationV2Async(actorId, ct);
            foreach (var employee in employees)
            {
                var matches = accounts.Where(row => row.EmployeeID == employee.EmployeeID).ToArray();
                if (matches.Length != 1) continue;
                if (await workflow.CanReviewAsync(matches[0].Id, definition, ct, id)) eligible.Add(employee.EmployeeID);
                else if (canProvision && await workflow.CanProvisionReviewerAsync(matches[0].Id, requestType, id, ct))
                { eligible.Add(employee.EmployeeID); grantsOnSave.Add(employee.EmployeeID); }
            }
            return Json(employees.Where(row => eligible.Contains(row.EmployeeID)).Select(row => new
            {
                row.EmployeeID, row.Name, row.EmployeeCode, row.Branch, row.Department, row.Position,
                WillGrantPermissions = grantsOnSave.Contains(row.EmployeeID)
            }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveWorkflow(int id, string requestType, int? employeeId,
            int[] level1, int[] level2, bool reset, CancellationToken ct, int? departmentId = null, string[]? requestTypes = null,
            bool returnToWorkflows = false)
        {

            if (ApprovalRequestTypes.Find(requestType) is null || level1.Length > 30 || level2.Length > 30)
                return BadRequest();
            if (!await permissions.AllowsAsync("ApprovalWorkflows.Edit", new PermissionResource(BranchId: id), ct))
                return Forbid();
            var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (actor is null) return Forbid();
            var types = (requestTypes?.Length > 0 ? requestTypes : [requestType]).Distinct().ToArray();
            if (types.Length > ApprovalRequestTypes.All.Count || types.Any(type => ApprovalRequestTypes.Find(type) is null) ||
                employeeId.HasValue && departmentId.HasValue || departmentId is <= 0) return BadRequest();
            var currentType = requestType;
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
                foreach (var type in types)
                {
                    currentType = type;
                    if (reset && (employeeId.HasValue || departmentId.HasValue))
                        await workflow.ResetAsync(id, employeeId ?? 0, type, actor, ct, departmentId);
                    else if (!reset) await workflow.SaveAsync(id, employeeId, type,
                        new ApprovalWorkflowSelection(level1, level2), actor, ct, departmentId);
                    else return BadRequest();
                }
                await transaction.CommitAsync(ct);
                TempData["Success"] = "Đã lưu cấu hình quy trình duyệt.";
            }
            catch (RequestRuleException error)
            {
                TempData["Error"] = $"Chưa lưu cấu hình. {ApprovalRequestTypes.Find(currentType)!.Name}: {error.Message} Không loại yêu cầu nào trong lần lưu này được cập nhật.";
            }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = "Cấu hình vừa thay đổi. Tải lại trước khi lưu."; }
            catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number is 1205 or 51030 or 51081)
            { TempData["Error"] = "Cấu hình đang được xử lý. Tải lại và thử lại."; }
            return RedirectToAction(returnToWorkflows ? nameof(Workflows) : nameof(Edit), new { id, tab = "workflow", requestType });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveWorkflowBulk(int id, string requestType,
            int[] employeeIds, int[] level1, int[] level2, CancellationToken ct, string[]? requestTypes = null,
            bool returnToWorkflows = false)
        {

            if (ApprovalRequestTypes.Find(requestType) is null || employeeIds.Length is < 1 or > 200 ||
                employeeIds.Distinct().Count() != employeeIds.Length || level1.Length > 30 || level2.Length > 30)
                return BadRequest();
            if (!await permissions.AllowsAsync("ApprovalWorkflows.Edit", new PermissionResource(BranchId: id), ct))
                return Forbid();
            var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (actor is null) return Forbid();
            var types = (requestTypes?.Length > 0 ? requestTypes : [requestType]).Distinct().ToArray();
            if (types.Length > ApprovalRequestTypes.All.Count || types.Any(type => ApprovalRequestTypes.Find(type) is null)) return BadRequest();
            var validCount = await _context.Employees.AsNoTracking()
                .CountAsync(row => row.BranchID == id && employeeIds.Contains(row.EmployeeID), ct);
            if (validCount != employeeIds.Length) return BadRequest();
            var currentType = requestType;
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable, ct);
                foreach (var employeeId in employeeIds)
                foreach (var type in types)
                {
                    currentType = type;
                    await workflow.SaveAsync(id, employeeId, type,
                        new ApprovalWorkflowSelection(level1, level2), actor, ct);
                }
                await transaction.CommitAsync(ct);
                TempData["Success"] = $"Đã lưu cấu hình riêng cho {employeeIds.Length} nhân viên.";
            }
            catch (RequestRuleException error)
            {
                TempData["Error"] = $"Chưa lưu cấu hình. {ApprovalRequestTypes.Find(currentType)!.Name}: {error.Message} Không loại yêu cầu nào trong lần lưu này được cập nhật.";
            }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = "Cấu hình vừa thay đổi. Tải lại trước khi lưu."; }
            catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number is 1205 or 51030 or 51081)
            { TempData["Error"] = "Cấu hình đang được xử lý. Tải lại và thử lại."; }
            return RedirectToAction(returnToWorkflows ? nameof(Workflows) : nameof(Edit), new { id, tab = "workflow", requestType });
        }

        // Xử lý cập nhật chi nhánh
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Branch branch)
        {
            if (!Enum.IsDefined(branch.WorkScope)) ModelState.AddModelError(nameof(Branch.WorkScope), "Phạm vi công việc không hợp lệ.");
            if (id != branch.BranchId)
            {
                return NotFound();
            }

            // Kiểm tra mã chi nhánh có bị trùng với chi nhánh khác không
            bool isDuplicate = await _context.Branches
                .AnyAsync(b => b.BranchCode == branch.BranchCode
                            && b.BranchId != branch.BranchId);

            if (isDuplicate)
            {
                ModelState.AddModelError(
                    "BranchCode",
                    "Mã chi nhánh đã được sử dụng bởi chi nhánh khác."
                );
            }

            if (!ModelState.IsValid)
            {
                ViewBag.RequestTypes = ApprovalRequestTypes.All;
                ViewBag.CanViewWorkflow = await permissions.AllowsAsync("ApprovalWorkflows.View",
                    new PermissionResource(BranchId: id));
                return View(branch);
            }

            var current = await _context.Branches.SingleOrDefaultAsync(b => b.BranchId == id);
            if (current is null) return NotFound();
            current.BranchCode = branch.BranchCode;
            current.BranchName = branch.BranchName;
            current.Address = branch.Address;
            current.PhoneNumber = branch.PhoneNumber;
            current.isActive = branch.isActive;
            current.WorkScope = branch.WorkScope;
            current.SortOrder = branch.SortOrder;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật chi nhánh thành công!";

            return this.RecordSaved(branch.BranchId, RedirectToAction(nameof(Index)));
        }


        // Hiển thị trang xác nhận xóa
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var branch = await _context.Branches
                .FirstOrDefaultAsync(b => b.BranchId == id);

            if (branch == null)
            {
                return NotFound();
            }

            return View(branch);
        }

        // Xử lý xóa chi nhánh
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var branch = await _context.Branches.FindAsync(id);

            if (branch == null)
            {
                return NotFound();
            }

            // Kiểm tra chi nhánh có nhân viên hay không
            bool hasEmployees = await _context.Employees
                .AnyAsync(e => e.BranchID == id);

            if (hasEmployees)
            {
                TempData["Error"] =
                    "Không thể xóa chi nhánh vì vẫn còn nhân viên trực thuộc.";

                return RedirectToAction(nameof(Index));
            }

            if (await _context.WorkSchedules.AnyAsync(s => s.BranchId == id) ||
                await _context.ScheduleReviews.AnyAsync(r => r.BranchId == id) ||
                await _context.Set<Models.WorkShiftBranch>().AnyAsync(link => link.BranchId == id))
            {
                TempData["Error"] = "Không thể xóa chi nhánh đang được sử dụng trong ca hoặc lịch làm việc.";
                return RedirectToAction(nameof(Index));
            }

            _context.Branches.Remove(branch);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa chi nhánh thành công!";

            return RedirectToAction(nameof(Index));
        }
        private async Task<string> GenerateBranchCode()
        {
            return await BusinessCodeGenerator.NextAsync(_context.Branches.Select(b => b.BranchCode), "CN");
        }
        private async Task<int> NextSortOrder()
        {
            using var metadata = _context.SuspendAuthorizationScopeV2();
            var last = await _context.Branches.MaxAsync(b => (int?)b.SortOrder) ?? 0;
            return last < int.MaxValue ? last + 1 : throw new RequestRuleException("Số thứ tự đã đạt giới hạn. Điều chỉnh số thứ tự lớn nhất trước khi thêm chi nhánh.");
        }
    }
}
