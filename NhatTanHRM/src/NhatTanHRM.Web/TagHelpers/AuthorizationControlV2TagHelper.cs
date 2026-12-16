using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.TagHelpers;

[HtmlTargetElement(Attributes = "asp-v2-permission")]
public sealed class AuthorizationControlV2TagHelper(AuthorizationEngineV2 engine) : TagHelper
{
    [HtmlAttributeName("asp-v2-permission")] public string Permission { get; set; } = "";
    [HtmlAttributeName("asp-v2-company")] public bool Company { get; set; }
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("asp-v2-permission"); output.Attributes.RemoveAll("asp-v2-company");
        var user = ViewContext.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var allowed = false;
        if (user is not null)
        {
            var decision = await engine.CheckAsync(user, Permission, ViewContext.HttpContext.RequestAborted);
            allowed = decision.Allowed && (!Company || decision.Scope?.Kind == DataScopeV2.All);
        }
        if (!allowed)
        {
            // Retain DOM anchors used by existing scripts; a missing element must not break the rest of the feature.
            output.Attributes.SetAttribute("hidden", "hidden"); output.Attributes.SetAttribute("disabled", "disabled");
            output.Attributes.SetAttribute("aria-hidden", "true"); output.Attributes.SetAttribute("style", "display:none!important");
        }
    }
}
