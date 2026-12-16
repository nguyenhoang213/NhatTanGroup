using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Razor.TagHelpers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.TagHelpers;

[HtmlTargetElement("a", Attributes = "asp-action")]
[HtmlTargetElement("form", Attributes = "asp-action")]
public sealed class AuthorizationV2TagHelper(ApplicationDbContext db,
    IAuthorizationStoreV2 store) : TagHelper
{
    public override int Order => 1000;
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var ct = ViewContext.HttpContext.RequestAborted;
        if (ct.IsCancellationRequested)
        {
            output.SuppressOutput();
            return;
        }
        try
        {
            await AuthorizeOutputAsync(context, output);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The browser has abandoned this response. Never render a control
            // whose authorization could not complete, or continue querying SQL.
            output.SuppressOutput();
        }
    }

    private async Task AuthorizeOutputAsync(TagHelperContext context, TagHelperOutput output)
    {
        string? Attribute(string name) => context.AllAttributes[name]?.Value?.ToString();
        var controller = Attribute("asp-controller") ?? ViewContext.RouteData.Values["controller"]?.ToString() ?? "";
        var action = Attribute("asp-action") ?? "";
        var verb = output.TagName == "form" ? (Attribute("method") ?? "POST").ToUpperInvariant() : "GET";
        var entry = EndpointRegistryV2.Find(controller, action, verb);
        if (entry is not null && EndpointRegistryV2.Template(entry) is { Family: "Account" or "CandidatePublic", Operation: "Public" })
        {
            var descriptors = ViewContext.HttpContext.RequestServices.GetRequiredService<IActionDescriptorCollectionProvider>();
            var targets = descriptors.ActionDescriptors.Items.OfType<ControllerActionDescriptor>().Where(a =>
                a.ControllerName == controller && a.ActionName == action &&
                (a.ActionConstraints?.OfType<HttpMethodActionConstraint>().All(c => c.HttpMethods.Contains(verb, StringComparer.OrdinalIgnoreCase)) ?? true)).ToArray();
            if (targets.Length > 0 && targets.All(a => AuthorizationPublicEndpointV2.IsPublic(entry, a))) return;
        }
        var user = ViewContext.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (controller == "Account" && action == "Logout" && verb == "POST" && ViewContext.HttpContext.User.Identity?.IsAuthenticated == true) return;
        var ct = ViewContext.HttpContext.RequestAborted;
        var state = user is null ? null : await store.LoadAsync(user, ct);
        if (state is null) { output.SuppressOutput(); return; }
        var engine = new AuthorizationEngineV2(new RuntimeSnapshotStoreV2(state));
        if (controller == "AuthorizationV2")
        { if (!await engine.IsSuperAdminAsync(user!, ct)) output.SuppressOutput(); return; }
        if (entry is null) { output.SuppressOutput(); return; }
        var args = ViewContext.RouteData.Values.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        foreach (var item in context.AllAttributes.Where(a => a.Name.StartsWith("asp-route-", StringComparison.Ordinal))) args[item.Name[10..]] = item.Value;
        args["model"] = ViewContext.ViewData.Model;
        string? formHtml = null;
        if (output.TagName == "form")
        {
            var html = (await output.GetChildContentAsync()).GetContent();
            formHtml = html;
            foreach (Match input in Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string? Value(string name) => Regex.Match(input.Value, "\\b" + name + "=\"([^\"]*)\"", RegexOptions.IgnoreCase) is { Success: true } value ? WebUtility.HtmlDecode(value.Groups[1].Value) : null;
                if (Value("type")?.Equals("hidden", StringComparison.OrdinalIgnoreCase) == true && Value("name") is { } name && Value("value") is { } value) args[name] = value;
            }
        }
        if (args.TryGetValue("kind", out var kind) && Enum.TryParse<WorkRequestKind>(kind?.ToString(), out var parsed)) args["kind"] = parsed;
        if (args.TryGetValue("review", out var review) && bool.TryParse(review?.ToString(), out var reviewing)) args["review"] = reviewing;
        using var metadata = db.SuspendAuthorizationScopeV2();
        // A decision form has several named submit buttons; no actionName exists
        // until one is clicked. Authorize each displayed choice with the real POST
        // resolver instead of denying the entire form as UnknownDecisionAction.
        if (formHtml is not null && !args.ContainsKey("actionName") &&
            EndpointRegistryV2.Template(entry) is { Family: "Request" or "Explanation", Operation: "Decide" })
        {
            foreach (Match button in Regex.Matches(formHtml, "<button\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string? Value(string name) => Regex.Match(button.Value, "\\b" + name + "=\"([^\"]*)\"", RegexOptions.IgnoreCase) is { Success: true } value
                    ? WebUtility.HtmlDecode(value.Groups[1].Value) : null;
                if (!string.Equals(Value("name"), "actionName", StringComparison.OrdinalIgnoreCase) ||
                    Value("value") is not { } decision || Regex.IsMatch(button.Value, "\\s(?:hidden|disabled)(?:\\s|=|>)", RegexOptions.IgnoreCase)) continue;
                var choiceArgs = new Dictionary<string, object?>(args, StringComparer.OrdinalIgnoreCase) { ["actionName"] = decision };
                var choice = await new EndpointResourceResolverV2(db).ResolveAsync(entry, choiceArgs, state.Account, ct);
                choice = await AuthorizationRuntimePolicyV2.ResolveAsync(db, entry, choiceArgs, state, choice, ct);
                if ((await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(user!, choice, state.PolicyVersion, ct)).Allowed == true) return;
            }
            output.SuppressOutput();
            return;
        }
        // A create form has no selected employee/branch yet. Authorize displaying it
        // with the GET policy; actual submission still uses the complete POST policy.
        var displayEntry = FormDisplayEntry(entry, output.TagName == "form");
        var rule = await new EndpointResourceResolverV2(db).ResolveAsync(displayEntry, args, state.Account, ct);
        // A displayed device form has no proposed branch until the user selects it.
        // Check the write permission and persisted resource here; the POST resolver
        // still requires and authorizes the submitted target branch before saving.
        if (output.TagName == "form" && controller == "Attendance" && action == "Device" && verb == "POST" &&
            rule.Reason == "DeviceTargetBranchMissing" && ViewContext.ViewData.Model is AttendanceDeviceForm deviceForm)
        {
            var deviceEntry = EndpointRegistryV2.Find(controller, action, "GET")!;
            rule = await new EndpointResourceResolverV2(db).ResolveAsync(deviceEntry, args, state.Account, ct);
            rule = rule with { Permissions = [deviceForm.Id > 0 ? "AttendanceDevices.Edit" : "AttendanceDevices.Create"] };
        }
        rule = await AuthorizationRuntimePolicyV2.ResolveAsync(db, entry, args, state, rule, ct);
        if ((await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(user!, rule, state.PolicyVersion, ct)).Allowed != true) output.SuppressOutput();
    }

    public static EndpointEntryV2 FormDisplayEntry(EndpointEntryV2 entry, bool form) =>
        form && entry.Verb == "POST" && entry.Action == "Create" &&
        entry.Controller is "CandidateApplicants" or "EmployeeContract"
            ? EndpointRegistryV2.Find(entry.Controller, entry.Action, "GET")! : entry;
}
