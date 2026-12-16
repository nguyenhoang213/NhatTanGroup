using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class CandidateApplicantsController
{
    // Keep the public binding contract separate from recruitment management fields.
    private const string ApplicationFields = "FullName,Email,PhoneNumber,DateOfBirth,AppliedPosition,IdentityNumber,IdentityIssueDate,IdentityIssuePlace,Address,AddressInput,ProvinceCode,WardCode,EducationLevel,SchoolName,Major,Degree,BranchIds,Notes,Educations,Resume,Avatar";

    [AllowAnonymous, HttpGet("/tuyen-dung")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Apply(CancellationToken ct)
    {
        await LoadBranches([], ct);
        return View("Apply", new CandidateApplicantForm());
    }

    [AllowAnonymous, HttpPost("/tuyen-dung"), RequestSizeLimit(16 * 1024 * 1024)]
    [EnableRateLimiting("recruitment-submit")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Apply([Bind(ApplicationFields)] CandidateApplicantForm model, CancellationToken ct)
    {
        model.Id = 0;
        model.Status = CandidateStatus.New;
        model.AppliedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        model.Source = "Ứng tuyển trực tuyến";
        model.RemoveResume = model.RemoveAvatar = false;
        model.AddressSnapshot = null;
        ModelState.Remove(nameof(model.AppliedOn));
        if (string.IsNullOrWhiteSpace(model.Email) && string.IsNullOrWhiteSpace(model.PhoneNumber))
            ModelState.AddModelError(nameof(model.PhoneNumber), "Nhập số điện thoại hoặc email để chúng tôi liên hệ.");
        if (model.Educations.Count > 30)
            ModelState.AddModelError(nameof(model.Educations), "Chỉ nhập tối đa 30 mục học vấn.");

        // Reuse the existing validated upload, transaction, candidate-code and address-audit pipeline.
        // No private candidate lookup is performed by this public action.
        var result = await Create(model, ct);
        if (result is RedirectToActionResult { ActionName: nameof(Details) })
        {
            TempData.Remove("Success");
            return RedirectToAction(nameof(ApplicationSubmitted));
        }
        if (result is ViewResult)
        {
            await LoadBranches([], ct); // Never disclose inactive branches supplied in a forged submission.
            return View("Apply", model);
        }
        return result;
    }

    [AllowAnonymous, HttpGet("/tuyen-dung/da-gui")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ApplicationSubmitted() => View("ApplicationSubmitted");

    // These endpoints only expose the existing public geographic catalog, never HR records.
    [AllowAnonymous, HttpGet("/tuyen-dung/dia-chi")]
    public IActionResult ApplicationUnits(string level, string? parent, string? q) =>
        string.IsNullOrWhiteSpace(level) || level.Length > 20 ? BadRequest() :
        new AdministrativeAddressController(addresses) { ControllerContext = ControllerContext }.Units(level, parent, q);

    [AllowAnonymous, HttpGet("/tuyen-dung/chuyen-dia-chi")]
    public IActionResult ApplicationConvert(string? province, string? district, string? ward, string? village = null) =>
        new AdministrativeAddressController(addresses) { ControllerContext = ControllerContext }.Convert(province, district, ward, village);
}
