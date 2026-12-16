using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class ScheduleReviewChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        void Actor(string id) => http.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, id)], "RAM"));
        Actor("manager");
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("schedule-review-" + Guid.NewGuid()).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options, http);
        var catalog = PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category, true, true, p.Dependencies));
        var store = new Store(catalog);
        var permissions = new PermissionService(db, http, null!, new AuthorizationEngineV2(store));
        var workflow = new ApprovalWorkflowService(db, permissions);
        var controller = new WorkScheduleController(db, NullLogger<WorkScheduleController>.Instance, permissions, workflow)
        { ControllerContext = new ControllerContext { HttpContext = http.HttpContext } };
        db.Branches.AddRange(new Branch { BranchId = 7, BranchName = "RAM branch", BranchCode = "RAM7", isActive = true },
            new Branch { BranchId = 8, BranchName = "Outside", BranchCode = "RAM8", isActive = true });
        foreach (var (id, name, branch) in new[] { (42,"manager",7), (43,"hr",8), (44,"employee",7), (45,"outside",8) })
        {
            db.Employees.Add(new Employee { EmployeeID = id, EmployeeCode = "RAM" + id, LastName = "RAM", FirstName = name, BranchID = branch, isActive = true });
            db.Users.Add(new ApplicationUser { Id = name, UserName = name, EmployeeID = id, isActive = true });
        }
        db.WorkSchedules.Add(new WorkSchedule { Id = 901, EmployeeId = 44, BranchId = 7, WorkDate = new(2026,12,9), Status = WorkScheduleStatus.Published, IsDayOff = true });
        db.ApprovalWorkflows.Add(new ApprovalWorkflow { Id = 300, BranchId = 7, RequestTypeCode = ApprovalRequestTypes.WorkSchedule,
            Steps = [new() { StepOrder = 1, Approvers = [new() { EmployeeId = 42 }] }, new() { StepOrder = 2, Approvers = [new() { EmployeeId = 43 }] }] });
        await db.SaveChangesAsync();
        var command = new ScheduleCommand { Operation = "assign", BranchId = 7, EmployeeIds = [44], Start = new(2026,12,10), End = new(2026,12,10), Configuration = null };
        // Day-off batch needs no shift catalog and exercises the actual draft-persistence path.
        var result = await controller.SaveBatch([new(44,7,new(2026,12,10),null,null,null,null,true)], default);
        check("Manager saves a branch schedule draft", result is JsonResult);
        check("Saving draft leaves effective schedules unchanged", await db.WorkSchedules.CountAsync() == 1 && !await db.WorkSchedules.AnyAsync(s => s.WorkDate == new DateOnly(2026,12,10)));
        check("Draft save never sends employee schedule notices", !await db.Notifications.AnyAsync());
        var draft = await db.ScheduleReviews.Include(r => r.Items).SingleAsync();
        var overlay = WorkSchedulePlanner.Overlay(await db.WorkSchedules.AsNoTracking().ToListAsync(), draft.Items);
        check("Planning overlay includes official and draft rows", overlay.Count == 2 && overlay.Any(s => s.Id < 0));
        var virtualRow = overlay.Single(s => s.Id < 0);
        var again = await controller.SaveBatch([new(44,7,new(2026,12,10),virtualRow.Id,WorkSchedulePlanner.Version(virtualRow),null,null,true)], default);
        check("Planner can read negative draft IDs for subsequent edits", again is JsonResult);
        check("Manager cannot stage schedules in another branch", await controller.SaveBatch([new(45,8,new(2026,12,10),null,null,null,null,true)], default) is BadRequestObjectResult);
        var submit = await controller.ReviewAction(new() { Id = draft.Id, Action = "submit", RowVersion = Convert.ToBase64String(draft.RowVersion) }, default);
        check("Branch manager submits draft using branch approver configuration", submit is JsonResult && draft.Status == ScheduleReviewStatus.Submitted);
        var instance = await db.ApprovalInstances.Include(i => i.Steps).ThenInclude(s => s.Approvers).SingleAsync();
        check("Configured branch manager skips own level 1 and routes to HCNS level 2", instance.CurrentStep == 2 && instance.Steps.Single(s => s.StepOrder == 2).Approvers.Single().UserId == "hr");
        check("Submitting creates an approver notice, no employee schedule notice", await db.Notifications.AllAsync(n => n.Target == NotificationTarget.ScheduleReview && n.UserId == "hr"));
        check("Submitted draft cannot be edited", await controller.SaveBatch([new(44,7,new(2026,12,11),null,null,null,null,true)], default) is BadRequestObjectResult);
        check("Manager cannot confirm or publish own submitted schedule", await controller.ReviewAction(new() { Id = draft.Id, Action = "approve", RowVersion = "" }, default) is BadRequestObjectResult);
        Actor("hr");
        var approve = await controller.ReviewAction(new() { Id = draft.Id, Action = "approve", RowVersion = "" }, default);
        check("Assigned HCNS approver confirms the schedule", approve is JsonResult && draft.Status == ScheduleReviewStatus.Confirmed);
        check("Confirmation does not publish or notify employees", await db.WorkSchedules.CountAsync() == 1 && !await db.Notifications.AnyAsync(n => n.Target == NotificationTarget.PersonalSchedule));
        check("Stale review version is rejected before publication", await controller.ReviewAction(new() { Id = draft.Id, Action = "publish", RowVersion = "stale" }, default) is ConflictObjectResult);
        Actor("manager");
        check("Manager cannot bypass HCNS publication permission", await controller.ReviewAction(new() { Id = draft.Id, Action = "publish", RowVersion = "" }, default) is ForbidResult);
        Actor("hr");
        check("Separate publication makes approved proposal effective", await controller.ReviewAction(new() { Id = draft.Id, Action = "publish", RowVersion = "" }, default) is JsonResult && draft.Status == ScheduleReviewStatus.Published && await db.WorkSchedules.CountAsync() == 2);
        check("Publication automatically notifies affected employee once", await db.Notifications.CountAsync(n => n.Target == NotificationTarget.PersonalSchedule && n.UserId == "employee") == 1);
        check("Repeated publication is rejected without duplicate notices", await controller.ReviewAction(new() { Id = draft.Id, Action = "publish", RowVersion = "" }, default) is BadRequestObjectResult && await db.Notifications.CountAsync(n => n.Target == NotificationTarget.PersonalSchedule) == 1);
        var metadata = await controller.Reviews(7,default) as JsonResult;
        check("Review list returns serializable comparison metadata", metadata != null && JsonSerializer.Serialize(metadata.Value).Contains("EmployeeName"));
        var cancelled = new ScheduleReview { BranchId = 7, CreatedBy = "manager", Items = [new() {
            EmployeeId = 44, AfterJson = JsonSerializer.Serialize(new WorkSchedule { EmployeeId = 44, BranchId = 7,
                WorkDate = new(2026, 12, 12), IsDayOff = true }, ShiftRules.Json) }] };
        var returned = new ScheduleReview { BranchId = 7, CreatedBy = "manager", Status = ScheduleReviewStatus.Rejected };
        db.ScheduleReviews.AddRange(cancelled, returned); await db.SaveChangesAsync();
        check("Draft can be cancelled through the existing review action", await controller.ReviewAction(new() {
            Id = cancelled.Id, Action = "discard", RowVersion = "" }, default) is JsonResult);
        var withdrawn = new ScheduleReview { BranchId = 7, CreatedBy = "manager", Status = ScheduleReviewStatus.Rejected };
        var superseded = new ScheduleReview { BranchId = 7, CreatedBy = "manager", Status = ScheduleReviewStatus.Rejected };
        db.ScheduleReviews.AddRange(withdrawn, superseded); await db.SaveChangesAsync();
        db.AuditLogs.AddRange(
            new() { EntityName = nameof(ScheduleReview), EntityID = withdrawn.Id.ToString(), Action = "withdraw", UserName = "manager" },
            new() { EntityName = nameof(ScheduleReview), EntityID = superseded.Id.ToString(), Action = "revise", UserName = "manager" });
        await db.SaveChangesAsync();
        var visibleReviews = (JsonResult)await controller.Reviews(7, default);
        using (var reviewJson = JsonDocument.Parse(JsonSerializer.Serialize(visibleReviews.Value)))
        {
            var visibleIds = reviewJson.RootElement.EnumerateArray().Select(row => row.GetProperty("Id").GetInt64()).ToArray();
            check("Cancelled draft is hidden while returned and published reviews remain visible",
                !visibleIds.Contains(cancelled.Id) && visibleIds.Contains(returned.Id) && visibleIds.Contains(draft.Id));
            check("Withdrawn and superseded changes are hidden from the review list",
                !visibleIds.Contains(withdrawn.Id) && !visibleIds.Contains(superseded.Id));
        }
        check("Hiding cancelled drafts preserves their stored proposals and audit history",
            await db.ScheduleReviews.AnyAsync(r => r.Id == cancelled.Id && r.Status == ScheduleReviewStatus.Rejected) &&
            await db.ScheduleReviewItems.AnyAsync(i => i.ReviewId == cancelled.Id) &&
            await db.AuditLogs.AnyAsync(a => a.EntityName == nameof(ScheduleReview) && a.EntityID == cancelled.Id.ToString() && a.Action == "discard"));
        var original = await db.WorkSchedules.SingleAsync(s => s.Id == 901);
        var originalJson = JsonSerializer.Serialize(WorkSchedulePlanner.Clone(original), ShiftRules.Json);
        var conflict = new ScheduleReview { BranchId=7,CreatedBy="manager",Status=ScheduleReviewStatus.Confirmed,
            Items=[new() { EmployeeId=44,OriginalScheduleId=901,BeforeJson=originalJson,AfterJson=originalJson }] };
        db.ScheduleReviews.Add(conflict); original.Note="Another editor changed this official row"; await db.SaveChangesAsync();
        check("Publication refuses to overwrite a newer official schedule", await controller.ReviewAction(new() { Id=conflict.Id, Action="publish", RowVersion="" },default) is BadRequestObjectResult && original.Note.Contains("Another editor"));
        check("Publication conflict does not send employee notices", await db.Notifications.CountAsync(n => n.Target == NotificationTarget.PersonalSchedule) == 1);
        check("Schedule reviewer configuration is branch-wide", ApprovalRequestTypes.Find(ApprovalRequestTypes.WorkSchedule)?.ApprovePermission == "Schedules.Approve");
        var edit = WorkSchedulePlanner.Clone(await db.WorkSchedules.AsNoTracking().SingleAsync(s => s.Id == 901)); edit.Note = "proposed";
        var deletion = new ScheduleReviewItem { Id = 81, OriginalScheduleId = 901, BeforeJson = "{}", AfterJson = null };
        check("Draft deletion only hides source in planning overlay", WorkSchedulePlanner.Overlay([edit], [deletion]).Count == 0 && await db.WorkSchedules.CountAsync() == 2);
        var update = new ScheduleReviewItem { Id = 82, OriginalScheduleId = 901, AfterJson = JsonSerializer.Serialize(edit, ShiftRules.Json) };
        check("Draft replacement has stable original ID", WorkSchedulePlanner.Overlay([edit], [update]).Single().Id == 901);
        var resolver = new EndpointResourceResolverV2(db);
        var rule = await resolver.ResolveAsync(EndpointRegistryV2.Find("WorkSchedule", "Grid", "GET")!, new Dictionary<string,object?> { ["branchId"] = 7 }, store.Account("manager"));
        var evaluation = new EndpointAuthorizationEvaluatorV2(new AuthorizationEngineV2(store));
        check("Branch manager can open branch schedule grid", (await evaluation.EvaluateAsync("manager", rule, 1)).Allowed == true);
        var outside = await resolver.ResolveAsync(EndpointRegistryV2.Find("WorkSchedule", "Grid", "GET")!, new Dictionary<string,object?> { ["branchId"] = 8 }, store.Account("manager"));
        check("Schedule grid rejects another branch", (await evaluation.EvaluateAsync("manager", outside, 1)).Allowed == false);
        var empty = await resolver.ResolveAsync(EndpointRegistryV2.Find("WorkSchedule", "ReviewAction", "POST")!, new Dictionary<string,object?> { ["command"] = new ScheduleReviewCommand { Id = draft.Id } }, store.Account("manager"));
        var runtime = await AuthorizationRuntimePolicyV2.ResolveAsync(db, EndpointRegistryV2.Find("WorkSchedule", "ReviewAction", "POST")!, new Dictionary<string,object?> { ["command"] = new ScheduleReviewCommand { Id = draft.Id } }, (await store.LoadAsync("manager"))!, empty, default);
        check("Review commands do not enter legacy planner POST policy", runtime.Guard == true);
        var scopeRejected = false;
        try { await workflow.ValidateApproversAsync(ApprovalRequestTypes.WorkSchedule,43,new([], [42]),default,8); }
        catch (RequestRuleException) { scopeRejected = true; }
        check("Schedule approver must have permission in the requested branch", scopeRejected);
        check("Schedule approver is eligible within granted branch", (await workflow.ValidateApproversAsync(ApprovalRequestTypes.WorkSchedule,43,new([], [42]),default,7)).ContainsKey(42));
        var direct = new ScheduleReview { BranchId=8,CreatedBy="branch8-manager",Items=[new() { EmployeeId=45,
            AfterJson=JsonSerializer.Serialize(new WorkSchedule { EmployeeId=45,BranchId=8,WorkDate=new(2026,12,11),IsDayOff=true,Status=WorkScheduleStatus.Published },ShiftRules.Json) }] };
        db.ScheduleReviews.Add(direct); await db.SaveChangesAsync(); Actor("hr");
        check("HCNS can confirm a draft without requiring branch manager submission", await controller.ReviewAction(new() { Id=direct.Id,Action="confirmDirect",RowVersion="" },default) is JsonResult && direct.Status==ScheduleReviewStatus.Confirmed);
        using (var sql = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=127.0.0.1,1;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True").Options,http))
        {
            var previewSql = sql.ScheduleReviews.AsNoTracking().Where(r => r.BranchId == 7).SelectMany(r => r.Items.OrderBy(i => i.Id).Take(25)).ToQueryString();
            check("Review preview paging translates to bounded SQL", previewSql.Contains("ROW_NUMBER") || previewSql.Contains("TOP("));
        }
        var closing = new AttendanceClosingService(db, permissions, new PersonalAttendanceReport(db), workflow);
        var period = new AttendanceClosingPeriod { Id = 500, BranchId = 7, Month = new(2026,11,1), Level1EditingLocked = true };
        db.AttendanceClosingPeriods.Add(period);
        db.ApprovalWorkflows.Add(new ApprovalWorkflow { Id = 301, BranchId = 7, RequestTypeCode = ApprovalRequestTypes.AttendanceClosing,
            Steps = [new() { StepOrder = 1, Approvers = [new() { EmployeeId = 42 }] }, new() { StepOrder = 2, Approvers = [new() { EmployeeId = 43 }] }] });
        await db.SaveChangesAsync();
        var editGuard = typeof(AttendanceClosingService).GetMethod("CheckEditLockAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        async Task<bool> GuardAllows(string user)
        {
            try { await (Task)editGuard.Invoke(closing, [user,period,CancellationToken.None])!; return true; }
            catch (RequestRuleException) { return false; }
        }
        check("Level 1 is denied by server editing lock", !await GuardAllows("manager"));
        check("Configured level 2 retains editing authority under lock", await GuardAllows("hr"));
        period.Level1EditingLocked = false;
        check("Unlock permits level 1 editing again", await GuardAllows("manager"));
        period.Level1EditingLocked = true;
        // After submission, authority follows its frozen approver snapshot, even when configuration changes.
        var closingVersion = new AttendanceClosingVersion { Id = 501, Period = period, Number = 1 };
        db.AttendanceClosingVersions.Add(closingVersion);
        db.ApprovalInstances.Add(new ApprovalInstance { Id = 502, WorkflowId = 301, RequesterEmployeeId = 44, BranchId = 7,
            RequestTypeCode = ApprovalRequestTypes.AttendanceClosing, AttendanceClosingVersion = closingVersion,
            Steps = [new() { StepOrder = 2, Approvers = [new() { EmployeeId = 43, UserId = "hr" }] }] });
        await db.SaveChangesAsync();
        check("Level 2 lock authority uses existing approval snapshot", await GuardAllows("hr") && !await GuardAllows("manager"));

        var environment = new TestEnvironment { ContentRootPath = Path.GetFullPath("artifacts/schedule-approval-news/ram-news") };
        var news = new NewsController(db, permissions, environment) { ControllerContext = controller.ControllerContext,
            TempData = new TempDataDictionary(http.HttpContext, new TempProvider()) };
        var article = new NewsArticle { Title = "RAM selected", Body = "<script>text only</script>", CreatedBy = "hr", AllEmployees = false,
            Recipients = [new() { EmployeeId = 44 }] };
        db.NewsArticles.Add(article); await db.SaveChangesAsync();
        Actor("employee");
        check("Employees cannot read unpublished news", await news.Details(article.Id,default) is NotFoundResult);
        check("Employees cannot create news with only notification permission", await news.Edit((int?)null,default) is ForbidResult);
        Actor("hr");
        check("Company editor can read the draft", await news.Details(article.Id,default) is ViewResult);
        check("Company publisher can publish selected news", await news.Publish(article.Id,"",default) is RedirectToActionResult);
        check("Selected announcement only notifies selected employee account", await db.Notifications.Where(n => n.Target == NotificationTarget.News).Select(n => n.UserId).SingleAsync() == "employee");
        check("Publish replay does not send duplicate announcements", await news.Publish(article.Id,"",default) is ConflictObjectResult && await db.Notifications.CountAsync(n => n.Target == NotificationTarget.News) == 1);
        Actor("employee");
        check("Selected recipient can read published news", await news.Details(article.Id,default) is ViewResult);
        Actor("outside");
        check("Unselected employee cannot read article by ID", await news.Details(article.Id,default) is NotFoundResult);
        article.AllEmployees = true; await db.SaveChangesAsync();
        check("All-employee audience is visible to active employees", await news.Details(article.Id,default) is ViewResult);
        article.AllEmployees = false; await db.SaveChangesAsync();
        var visibleNews = await NotificationVisibilityQuery.BuildAsync(db,(await store.LoadAsync("outside"))!,default);
        check("Unselected audience cannot see news notices", !await visibleNews.AnyAsync(n => n.Target == NotificationTarget.News));
        var file = new NewsAttachment { Article = article, FileName="notice.txt",StorageName="ram-notice.txt",ContentType="text/plain",Length=3 };
        db.NewsAttachments.Add(file); await db.SaveChangesAsync();
        var folder = Path.Combine(environment.ContentRootPath,"PrivateUploads","News"); Directory.CreateDirectory(folder);
        var filePath = Path.Combine(folder,file.StorageName); await File.WriteAllTextAsync(filePath,"RAM");
        try
        {
            check("Unselected reader cannot download private news file by ID", await news.Attachment(file.Id,default) is NotFoundResult);
            Actor("employee");
            check("Selected reader can download article attachment", await news.Attachment(file.Id,default) is PhysicalFileResult { FileDownloadName: "notice.txt" });
            var recipient = article.Recipients.Single(); db.NewsRecipients.Remove(recipient); article.Recipients.Clear(); await db.SaveChangesAsync();
            check("Attachment access is rechecked after audience removal", await news.Attachment(file.Id,default) is NotFoundResult);
            var removedNotices = await NotificationVisibilityQuery.BuildAsync(db,(await store.LoadAsync("employee"))!,default);
            check("Old notice is hidden after recipient loses access", !await removedNotices.AnyAsync(n => n.Target == NotificationTarget.News));
            article.Recipients.Add(new() { EmployeeId=44 }); await db.SaveChangesAsync();
        }
        finally { File.Delete(filePath); }
        Actor("hr");
        using var badData = new MemoryStream([1,2,3]);
        var invalidUpload = new NewsArticleForm { Title="RAM bad file",Body="RAM",Files=[new FormFile(badData,0,3,"Files","unsafe.html")] };
        check("News upload rejects executable HTML files before writing", await news.Edit(invalidUpload,default) is ViewResult && !news.ModelState.IsValid);
        news.ModelState.Clear();
        using var attachmentData = new MemoryStream([37,80,68,70]);
        var attachmentOnly = new NewsArticleForm { Title="RAM attachment only",Files=[new FormFile(attachmentData,0,4,"Files","announcement.pdf")] };
        check("Editor can save a file-only announcement", await news.Edit(attachmentOnly,default) is RedirectToActionResult);
        var fileOnlyArticle = await db.NewsArticles.Include(a=>a.Attachments).SingleAsync(a=>a.Title=="RAM attachment only");
        check("File-only announcement stores an attachment without invented body text", fileOnlyArticle.Body=="" && fileOnlyArticle.Attachments.Count==1);
        foreach(var attachment in fileOnlyArticle.Attachments) File.Delete(Path.Combine(folder,attachment.StorageName));
        check("Empty article without text or file is rejected", await news.Edit(new NewsArticleForm { Title="RAM empty" },default) is ViewResult && !news.ModelState.IsValid);
        news.ModelState.Clear();
        var longArticle = new NewsArticle { Title=new string('A',200),Body="RAM",CreatedBy="hr",Recipients=[new() { EmployeeId=44 }] };
        db.NewsArticles.Add(longArticle); await db.SaveChangesAsync();
        check("Long article title can be published", await news.Publish(longArticle.Id,"",default) is RedirectToActionResult);
        check("News notification respects existing SQL title limit", (await db.Notifications.SingleAsync(n => n.Target == NotificationTarget.News && n.ReferenceId == longArticle.Id)).Title.Length <= 180);
        var offlineEmployee = new Employee { EmployeeID = 46, EmployeeCode = "RAM46", FirstName = "Chưa có tài khoản", LastName = "RAM", isActive = true };
        db.Employees.Add(offlineEmployee);
        var offlineArticle = new NewsArticle { Title = "RAM recipient without login", Body = "RAM", CreatedBy = "hr", AllEmployees = false,
            Recipients = [new() { EmployeeId = 46 }] };
        db.NewsArticles.Add(offlineArticle); await db.SaveChangesAsync();
        check("Active recipient without an account does not block news publication", await news.Publish(offlineArticle.Id,"",default) is RedirectToActionResult);
        check("Publishing to a recipient without an account creates no notification", !await db.Notifications.AnyAsync(n => n.Target == NotificationTarget.News && n.ReferenceId == offlineArticle.Id));
        offlineEmployee.isActive = false;
        var inactiveArticle = new NewsArticle { Title = "RAM inactive audience", Body = "RAM", CreatedBy = "hr", AllEmployees = false,
            Recipients = [new() { EmployeeId = 46 }] };
        db.NewsArticles.Add(inactiveArticle); await db.SaveChangesAsync();
        check("Publication still rejects an audience with no active employees", await news.Publish(inactiveArticle.Id,"",default) is BadRequestObjectResult && inactiveArticle.Status == NewsArticleStatus.Draft);
        var activeUser = await db.Users.SingleAsync(u => u.Id == "employee"); activeUser.isActive = false; await db.SaveChangesAsync(); Actor("employee");
        check("Inactive recipient loses article access", await news.Details(article.Id,default) is NotFoundResult);
        check("Existing notification target numbers remain stable", (int)NotificationTarget.WorkRequest == 7 && (int)NotificationTarget.PersonalPayslip == 12);
    }
    private sealed class Store(Dictionary<string,PermissionStateV2> catalog) : IAuthorizationStoreV2
    {
        public AccountStateV2 Account(string id) => new(id,true,null,1,true,false,id switch { "manager"=>42,"hr"=>43,"employee"=>44,_=>45 },true,id is "manager" or "employee" ? 7 : 8,null);
        public Task<AuthorizationStateV2?> LoadAsync(string id, CancellationToken ct = default)
        {
            var management = id is "manager" or "hr";
            var codes = (management ? new[] { "Schedules.View", "Schedules.Plan", "Schedules.Save", "Schedules.Submit", "Schedules.Approve", "AttendanceClosing.View", "AttendanceClosing.Approve" } : [])
                .Concat(id == "hr" ? ["Schedules.Publish", "InternalNews.Edit", "InternalNews.Publish"] : [])
                .Concat(["PersonalNotifications.View", "PersonalNotifications.Edit"]).ToArray();
            // The manager's Approve grant is used to configure level 1; assignment still blocks self-review.
            var account = Account(id);
            return Task.FromResult<AuthorizationStateV2?>(new(account,new(id == "hr" ? DataScopeV2.All : id == "manager" ? DataScopeV2.OwnBranch : DataScopeV2.Self,account.EmployeeId,account.BranchId,null,new HashSet<int>()),catalog,codes.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
    private sealed class TempProvider : ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext context) => new Dictionary<string,object>();
        public void SaveTempData(HttpContext context, IDictionary<string,object> values) { }
    }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "RAM";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
