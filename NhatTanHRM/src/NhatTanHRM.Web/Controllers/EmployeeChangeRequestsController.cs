using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace NhatTanHRM.Controllers
{

    public partial class EmployeeChangeRequestsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EmployeeChangeRequestFinalApprovalService finalApproval;
        private readonly IConfiguration configuration;
        private readonly ApprovalWorkflowService workflow;
        private readonly PermissionService permissions;

        public EmployeeChangeRequestsController(
            ApplicationDbContext context,
            EmployeeChangeRequestFinalApprovalService finalApproval,
            IConfiguration configuration,
            ApprovalWorkflowService workflow,
            PermissionService permissions)
        {
            _context = context;
            this.finalApproval = finalApproval;
            this.configuration = configuration;
            this.workflow = workflow;
            this.permissions = permissions;
        }


        // Danh sách yêu cầu thay đổi hồ sơ
        [HttpGet]
        public async Task<IActionResult> Index(string? status, int? branchId = null)
        {
            status = string.IsNullOrWhiteSpace(status) ? null : status.Trim();

            var query = _context.EmployeeChangeRequests
                .AsNoTracking()
                .Include(x => x.Employee)
                    .ThenInclude(e => e.Department)
                .AsQueryable();

            if (status != null)
            {
                query = query.Where(x => x.Status == status);
            }
            if (branchId.HasValue)
                query = query.Where(x => x.Employee.BranchID == branchId.Value);

            var requests = await query
                .OrderByDescending(x => x.RequestDate)
                .ToListAsync();

            ViewBag.CurrentStatus = status;
            ViewBag.BranchId = branchId;

            return View(requests);
        }

        // Xem chi tiết yêu cầu
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var request = await _context.EmployeeChangeRequests
                .Include(x => x.Employee)
                .Include(x => x.Details)
                .FirstOrDefaultAsync(x => x.RequestID == id);

            if (request == null)
                return NotFound();

            ViewBag.ApprovalTimeline = await workflow.TimelineForEmployeeChangeRequestAsync(id, CancellationToken.None);
            var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var instance = ViewBag.ApprovalTimeline as ApprovalInstance;
            var assigned = instance is not null && actor is not null &&
                await workflow.IsAssignedAsync(instance.Id, actor, CancellationToken.None);
            var resource = new PermissionResource(request.EmployeeID, request.Employee.BranchID,
                request.Employee.DepartmentID);
            ViewBag.CanApprove = request.Status == "Pending" && actor is not null &&
                (instance is null
                    ? await permissions.AllowsAsync("ProfileChanges.Approve", resource)
                    : assigned && await permissions.GetScopeAsync(actor, "ProfileChanges.Approve") is not null);
            ViewBag.CanReject = request.Status == "Pending" && actor is not null &&
                (instance is null
                    ? await permissions.AllowsAsync("ProfileChanges.Reject", resource)
                    : assigned && await permissions.GetScopeAsync(actor, "ProfileChanges.Reject") is not null);

            return View(request);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? reviewNote)
        {
            var workflowResult = await DecideWorkflow(id, false, reviewNote);
            if (workflowResult is not null) return workflowResult;
            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            try { await LockRequestAsync(id); }
            catch (Exception error) when (IsLockConflict(error)) { return Conflict("Yêu cầu đang được xử lý. Vui lòng tải lại và thử lại."); }
            var request = await _context.EmployeeChangeRequests
                .FirstOrDefaultAsync(x => x.RequestID == id);

            if (request == null)
                return NotFound();

            if (request.Status != "Pending")
            {
                TempData["Error"] = "Yêu cầu này đã được xử lý trước đó.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (string.IsNullOrWhiteSpace(reviewNote))
            {
                TempData["Error"] = "Vui lòng nhập lý do từ chối.";
                return RedirectToAction(nameof(Details), new { id });
            }

            request.Status = "Rejected";
            request.ReviewedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            request.ReviewDate = DateTime.Now;
            request.ReviewNote = reviewNote.Trim();

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["Success"] = "Đã từ chối yêu cầu thay đổi hồ sơ.";

            return RedirectToAction(nameof(Details), new { id });
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string? reviewNote)
        {
            var workflowResult = await DecideWorkflow(id, true, reviewNote);
            if (workflowResult is not null) return workflowResult;
            using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            try { await LockRequestAsync(id); }
            catch (Exception error) when (IsLockConflict(error)) { return Conflict("Yêu cầu đang được xử lý. Vui lòng tải lại và thử lại."); }
            var request = await _context.EmployeeChangeRequests
                .Include(x => x.Employee)
                    .ThenInclude(e => e.Profile)
                .Include(x => x.Employee)
                    .ThenInclude(e => e.Educations)
                .Include(x => x.Employee)
                    .ThenInclude(e => e.EmergencyContacts)
                .Include(x => x.Employee)
                    .ThenInclude(e => e.BankAccounts)
                .Include(x => x.Employee)
                    .ThenInclude(e => e.Documents)
                .Include(x => x.Details)
                .FirstOrDefaultAsync(x => x.RequestID == id);

            if (request == null)
                return NotFound();

            if (request.Status != "Pending")
            {
                TempData["Error"] = "Yêu cầu này đã được xử lý trước đó.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var employee = request.Employee;

            if (employee == null)
                return NotFound("Không tìm thấy nhân viên.");

            // Chuẩn bị file cần chuyển
            var movedFiles = new List<(string Source, string Destination)>();

            try
            {
                await finalApproval.ApplyAsync(request, movedFiles);

                // Ghi nhận kết quả duyệt
                request.Status = "Approved";
                request.ReviewedByUserId =
                    User.FindFirstValue(ClaimTypes.NameIdentifier);
                request.ReviewDate = DateTime.Now;
                request.ReviewNote = reviewNote?.Trim();

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Đã duyệt yêu cầu và cập nhật hồ sơ nhân viên.";

                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                // Nếu database lỗi, đưa các file đã chuyển về thư mục chờ
                foreach (var file in movedFiles.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (System.IO.File.Exists(file.Destination))
                        {
                            Directory.CreateDirectory(
                                Path.GetDirectoryName(file.Source)!);

                            System.IO.File.Move(
                                file.Destination, file.Source);
                        }
                    }
                    catch
                    {
                        // Không ghi đè lỗi gốc nếu việc hoàn tác file thất bại
                    }
                }

                TempData["Error"] = "Không thể duyệt yêu cầu: " + ex.Message;

                return RedirectToAction(nameof(Details), new { id });
            }
        }

        // DTO dùng để đọc JSON người thân
        private async Task LockRequestAsync(int id)
        {
            await using var command = _context.Database.GetDbConnection().CreateCommand();
            command.Transaction = _context.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock " +
                "@Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', " +
                "@LockTimeout = 10000; SELECT @result;";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@resource";
            parameter.Value = $"profile-change:{id}";
            command.Parameters.Add(parameter);
            if ((int)(await command.ExecuteScalarAsync() ?? -1) < 0)
                throw new RequestRuleException("Yêu cầu đang được xử lý. Vui lòng thử lại.");
        }

        private static bool IsLockConflict(Exception error) => error is RequestRuleException or
            Microsoft.Data.SqlClient.SqlException { Number: 1205 or 51030 };

        private async Task<IActionResult?> DecideWorkflow(int id, bool approve, string? note)
        {

            await using var transaction = await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            try { await LockRequestAsync(id); }
            catch (Exception error) when (IsLockConflict(error)) { return Conflict("Yêu cầu đang được xử lý. Vui lòng tải lại và thử lại."); }
            var instance = await workflow.ForEmployeeChangeRequestAsync(id, CancellationToken.None);
            if (instance is null) return null;
            var request = await _context.EmployeeChangeRequests
                .Include(row => row.Employee).ThenInclude(row => row.Profile)
                .Include(row => row.Employee).ThenInclude(row => row.Educations)
                .Include(row => row.Employee).ThenInclude(row => row.EmergencyContacts)
                .Include(row => row.Employee).ThenInclude(row => row.BankAccounts)
                .Include(row => row.Employee).ThenInclude(row => row.Documents)
                .Include(row => row.Details)
                .SingleOrDefaultAsync(row => row.RequestID == id);
            if (request is null) return NotFound();
            var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (actor is null) return Forbid();
            var movedFiles = new List<(string Source, string Destination)>();
            var committed = false;
            var commitStarted = false;
            try
            {
                var currentStep = instance.CurrentStep;
                await workflow.AdvanceAsync(instance, actor, approve, note,
                    async () =>
                    {
                        await finalApproval.ApplyAsync(request, movedFiles);
                        request.Status = "Approved";
                        request.ReviewedByUserId = actor;
                        request.ReviewDate = DateTime.Now;
                        request.ReviewNote = note?.Trim();
                    },
                    () =>
                    {
                        request.Status = "Rejected";
                        request.ReviewedByUserId = actor;
                        request.ReviewDate = DateTime.Now;
                        request.ReviewNote = note?.Trim();
                        return Task.CompletedTask;
                    }, CancellationToken.None);
                await _context.Notifications.Where(row => row.Target == NotificationTarget.ProfileReview &&
                        row.ReferenceId == id && row.EventKey == $"profile-change:{id}:step:{currentStep}")
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(row => row.ReadAtUtc, row => row.ReadAtUtc ?? DateTime.UtcNow)
                        .SetProperty(row => row.PushEligible, false));
                if (instance.Status == ApprovalInstanceStatus.Pending)
                {
                    foreach (var approver in instance.Steps.Single(step => step.StepOrder == instance.CurrentStep).Approvers)
                        _context.Notifications.Add(new Notification
                        {
                            UserId = approver.UserId, Category = NotificationCategory.Profile,
                            Target = NotificationTarget.ProfileReview, ReferenceId = id,
                            EventKey = $"profile-change:{id}:step:{instance.CurrentStep}",
                            Title = $"Yêu cầu thay đổi hồ sơ chờ duyệt cấp {instance.CurrentStep}",
                            Message = $"Yêu cầu #{id} đang chờ bạn xử lý.", SentAtUtc = DateTime.UtcNow
                        });
                }
                else
                {
                    var ownerId = await _context.Users.AsNoTracking().Where(row => row.EmployeeID == request.EmployeeID && row.isActive)
                        .Select(row => row.Id).SingleOrDefaultAsync();
                    if (ownerId is not null) _context.Notifications.Add(new Notification
                    {
                        UserId = ownerId, Category = NotificationCategory.Profile,
                        Target = NotificationTarget.PersonalProfileRequest, ReferenceId = id,
                        EventKey = $"profile-change:{id}:result",
                        Title = approve ? "Yêu cầu thay đổi hồ sơ đã được duyệt" : "Yêu cầu thay đổi hồ sơ bị từ chối",
                        Message = $"Yêu cầu #{id} đã được xử lý.", SentAtUtc = DateTime.UtcNow
                    });
                }
                await _context.SaveChangesAsync();
                commitStarted = true;
                await transaction.CommitAsync();
                committed = true;
                TempData["Success"] = instance.Status == ApprovalInstanceStatus.Pending
                    ? "Đã duyệt cấp hiện tại." : "Đã xử lý yêu cầu thay đổi hồ sơ.";
            }
            catch (Exception error)
            {
                if (commitStarted && !committed)
                {
                    TempData["Error"] = "Trạng thái lưu chưa xác định; giữ file để đối chiếu trước khi thử lại.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                if (!committed)
                {
                    await transaction.RollbackAsync();
                    foreach (var file in movedFiles.AsEnumerable().Reverse())
                    {
                        try
                        {
                            if (!System.IO.File.Exists(file.Destination)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(file.Source)!);
                            System.IO.File.Move(file.Destination, file.Source);
                        }
                        catch (IOException)
                        {
                            TempData["Error"] = "Không thể hoàn tác file; cần kiểm tra thủ công trước khi duyệt lại.";
                            return RedirectToAction(nameof(Details), new { id });
                        }
                    }
                }
                TempData["Error"] = error.Message;
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        private class EmergencyContactApprovalData
        {
            public int? EmergencyContactID { get; set; }
            public string? FullName { get; set; }
            public string? Relationship { get; set; }
            public string? PhoneNumber { get; set; }
            public string? DateOfBirth { get; set; }
            public string? Address { get; set; }
            public string? Note { get; set; }
        }

        // DTO dùng để đọc JSON tài khoản ngân hàng
        private class BankAccountApprovalData
        {
            public int? BankAccountID { get; set; }
            public string? BankName { get; set; }
            public string? AccountNumber { get; set; }
            public string? AccountHolder { get; set; }
            public string? BranchName { get; set; }
            public bool IsPrimary { get; set; }
            public bool IsActive { get; set; }
            public string? Note { get; set; }
        }

        // DTO dùng để đọc JSON tài liệu
        private class DocumentApprovalData
        {
            public string? DocumentName { get; set; }
            public string? DocumentType { get; set; }
            public string? FileName { get; set; }
            public string? StoredFileName { get; set; }
            public string? FilePath { get; set; }
            public string? ContentType { get; set; }
            public long FileSize { get; set; }
            public string? Description { get; set; }
        }
    }
}
