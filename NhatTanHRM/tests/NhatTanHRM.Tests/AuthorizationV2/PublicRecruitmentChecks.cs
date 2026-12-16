using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class PublicRecruitmentChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var actions = typeof(CandidateApplicantsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        var publicActions = actions.Where(method => method.IsDefined(typeof(AllowAnonymousAttribute))).ToArray();
        check("Exactly five recruitment declarations are explicitly anonymous", publicActions.Length == 5);
        foreach (var method in publicActions)
        {
            var verb = method.IsDefined(typeof(HttpPostAttribute)) ? "POST" : "GET";
            var entry = EndpointRegistryV2.Find("CandidateApplicants", method.Name, verb);
            var descriptor = new ControllerActionDescriptor { ControllerName = "CandidateApplicants", ActionName = method.Name, MethodInfo = method, ControllerTypeInfo = typeof(CandidateApplicantsController).GetTypeInfo() };
            check("Public recruitment registered: " + method.Name + ":" + verb, AuthorizationPublicEndpointV2.IsPublic(entry, descriptor));
        }
        foreach (var name in new[] { "Index", "Details", "Resume", "Avatar", "Create", "Edit", "Delete", "ExportToExcel" })
        {
            var method = actions.First(action => action.Name == name);
            var descriptor = new ControllerActionDescriptor { ControllerName = "CandidateApplicants", ActionName = name, MethodInfo = method, ControllerTypeInfo = typeof(CandidateApplicantsController).GetTypeInfo() };
            check("Recruitment management remains private: " + name, !AuthorizationPublicEndpointV2.IsPublic(EndpointRegistryV2.Find("CandidateApplicants", name, "GET"), descriptor));
        }
        var submit = publicActions.Single(action => action.Name == "Apply" && action.IsDefined(typeof(HttpPostAttribute)));
        var includes = submit.GetParameters()[0].GetCustomAttribute<BindAttribute>()!.Include;
        check("Public binding excludes administrative fields and stored paths", !includes.Intersect(new[] { "Id", "Status", "Source", "AppliedOn", "RemoveResume", "RemoveAvatar", "AddressSnapshot", "ResumeFileName", "AvatarFileName" }).Any());
        check("Public upload submit keeps CSRF and rate limiting", typeof(CandidateApplicantsController).IsDefined(typeof(AutoValidateAntiforgeryTokenAttribute)) && submit.IsDefined(typeof(EnableRateLimitingAttribute)) && submit.IsDefined(typeof(RequestSizeLimitAttribute)));

        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("public-recruitment-" + Guid.NewGuid())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options;
        var context = new DefaultHttpContext();
        await using var db = new ApplicationDbContext(options, new HttpContextAccessor { HttpContext = context });
        var addresses = new AdministrativeAddressService(Path.Combine(Path.GetTempPath(), "no-recruitment-address-catalog"), NullLogger<AdministrativeAddressService>.Instance);
        var controller = new CandidateApplicantsController(db, new TestEnvironment(), addresses, new(addresses))
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new MemoryTempData()),
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
        };
        db.CandidateApplicants.Add(new() { Id = 99, CandidateCode = "UV000099", FullName = "Existing", AppliedPosition = "Existing", Status = CandidateStatus.Interview });
        await db.SaveChangesAsync();
        var form = new CandidateApplicantForm { Id = 99, FullName = " RAM Applicant ", Email = "applicant@example.test", AppliedPosition = " Reception ", Status = CandidateStatus.Hired,
            Source = "forged", AppliedOn = new(2000, 1, 1), RemoveResume = true, AddressSnapshot = "forged" };
        controller.ModelState.AddModelError(nameof(form.AppliedOn), "MVC required date before server default");
        var result = await controller.Apply(form, default);
        var saved = await db.CandidateApplicants.SingleAsync(candidate => candidate.Id != 99);
        check("Anonymous application saves new candidate instead of overwriting supplied ID", saved.Id != 99 && (await db.CandidateApplicants.FindAsync(99))!.FullName == "Existing");
        check("Server fixes new status, source and Vietnam reception date", saved.Status == CandidateStatus.New && saved.Source == "Ứng tuyển trực tuyến" && saved.AppliedOn == DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)));
        check("Public submission uses existing candidate code and trimmed data", saved.CandidateCode == $"UV{saved.Id:D6}" && saved.FullName == "RAM Applicant" && saved.AppliedPosition == "Reception");
        check("Public submission ignores forged address snapshot", saved.AddressSnapshot is null);
        check("Public success never redirects to private candidate details", result is RedirectToActionResult { ActionName: "ApplicationSubmitted", RouteValues: null });
        controller.ModelState.Clear();
        result = await controller.Apply(new CandidateApplicantForm { FullName = "No contact", AppliedPosition = "Reception" }, default);
        check("Missing contact returns public form without a write", result is ViewResult { ViewName: "Apply" } && !controller.ModelState.IsValid && await db.CandidateApplicants.CountAsync() == 2);
        controller.ModelState.Clear();
        result = await controller.Apply(new CandidateApplicantForm { FullName = "Invalid branch", Email = "other@example.test", AppliedPosition = "Reception", BranchIds = [12345] }, default);
        check("Forged branch is rejected without a write", result is ViewResult { ViewName: "Apply" } && controller.ModelState.ContainsKey("BranchIds") && await db.CandidateApplicants.CountAsync() == 2);
        controller.ModelState.Clear();
        result = await controller.Apply(new CandidateApplicantForm { FullName = "Bad file", Email = "other@example.test", AppliedPosition = "Reception", Resume = new FormFile(new MemoryStream("not a pdf"u8.ToArray()), 0, 9, "Resume", "fake.pdf") }, default);
        check("Public upload rejects incorrect file content without a write", result is ViewResult { ViewName: "Apply" } && controller.ModelState.ContainsKey("Resume") && await db.CandidateApplicants.CountAsync() == 2);
    }

    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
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
