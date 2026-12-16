using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Mvc;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;

namespace NhatTanWebsite.Services;

public sealed class VisualPageRenderer(RazorViewRenderer views)
{
    public static readonly string[] Modules = ["home", "pages", "sectors", "brands", "news", "jobs", "layouts", "menus", "templates"];
    public static string Scope(Guid id) => $".nt-page[data-nt-page=\"{id:N}\"]";
    public static string Fingerprint(VisualPageDocument page) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(page.Css)))[..16].ToLowerInvariant();
    public static string Css(VisualPageDocument page, Guid id) => VisualPageSecurity.CleanCss(page.Css, Scope(id));

    public async Task<string> Render(ActionContext context, VisualPageDocument page, PublicPageModel model)
    {
        var dom = new HtmlParser().ParseDocument("<html><body>" + VisualPageSecurity.CleanHtml(page.Html) + "</body></html>");
        foreach (var dynamic in dom.Body!.QuerySelectorAll("[data-nt-source]"))
        {
            var source = dynamic.GetAttribute("data-nt-source") ?? "news";
            var count = int.TryParse(dynamic.GetAttribute("data-nt-count"), out var limit) ? Math.Clamp(limit, 1, 24) : 3;
            var category = dynamic.GetAttribute("data-nt-category") ?? "";
            var order = dynamic.GetAttribute("data-nt-order") ?? "featured";
            dynamic.InnerHtml = await Dynamic(context, model, source, category, count, order);
            var layout = dynamic.GetAttribute("data-nt-layout");
            dynamic.ClassList.Add(layout == "list" ? "nt-data-list" : layout == "carousel" ? "nt-data-carousel" : "nt-data-grid");
        }
        foreach (var widget in dom.Body.QuerySelectorAll("[data-nt-widget=contact]"))
            widget.InnerHtml = await views.Render(context, "/Views/Shared/_SubmissionForm.cshtml", (model.Language, (Guid?)null, model.Submission));
        foreach(var widget in dom.Body.QuerySelectorAll("[data-nt-widget=listing]"))
            widget.InnerHtml=model.Module is "sectors" or "brands" or "news" or "jobs"?await views.Render(context,"/Views/Shared/_ListingBody.cshtml",model):"";
        foreach(var widget in dom.Body.QuerySelectorAll("[data-nt-widget=detail-extras]"))
            widget.InnerHtml=model.Content!=null&&model.Content.Item.Module==model.Module&&model.Module is "sectors" or "brands" or "news" or "jobs"?await views.Render(context,"/Views/Shared/_DetailAfterContent.cshtml",model):"";
        foreach(var widget in dom.Body.QuerySelectorAll("[data-nt-widget=brand-links]"))widget.InnerHtml=await views.Render(context,"/Views/Shared/_FooterBrandLinks.cshtml",model);
        foreach (var widget in dom.Body.QuerySelectorAll("[data-nt-widget=map]"))
        {
            var query = widget.GetAttribute("data-nt-map");if(string.IsNullOrWhiteSpace(query))query=model.Settings.Address;
            try
            {
                var src=MapEmbed.Url(query);
                widget.InnerHtml=src==null?"<div class=\"empty-state\">"+(model.Language=="vi"?"Chưa thiết lập vị trí bản đồ.":"Map location is not configured.")+"</div>":"<iframe class=\"map-frame\" title=\""+(model.Language=="vi"?"Bản đồ":"Map")+"\" src=\""+System.Net.WebUtility.HtmlEncode(src)+"\" loading=\"lazy\" referrerpolicy=\"strict-origin-when-cross-origin\"></iframe>";
            }
            catch(ArgumentException){widget.InnerHtml="<div class=\"empty-state\">"+(model.Language=="vi"?"Vị trí bản đồ chưa hợp lệ. Vui lòng cập nhật liên kết trong CMS.":"Map location is unavailable.")+"</div>";}
        }
        foreach(var widget in dom.Body.QuerySelectorAll("[data-nt-widget=navigation]"))
        {
            var links=widget.GetAttribute("data-nt-menu") switch { "footer"=>model.Footer.Links,"footer-social"=>model.SocialLinks,_=>model.Menu };
            widget.InnerHtml=await views.Render(context,"/Views/Shared/_Navigation.cshtml",links);
        }
        foreach(var widget in dom.Body.QuerySelectorAll("[data-nt-widget=language]"))
            widget.InnerHtml=await views.Render(context,"/Views/Shared/_LanguageSwitch.cshtml",model);
        return dom.Body.InnerHtml;
    }

    public async Task<string> Dynamic(ActionContext context, PublicPageModel model, string source, string category, int limit, string order)
    {
        if (source == "contact") return await views.Render(context, "/Views/Shared/_DesignContactInfo.cshtml", model);
        if(source=="contact-details")return await views.Render(context,"/Views/Shared/_ContactDetails.cshtml",model);
        var module = source is "hotels" or "restaurants" or "cafes" ? "brands" : source;
        IEnumerable<PublicContent> rows = model.Collections.GetValueOrDefault(module, []);
        if (source is "hotels" or "restaurants" or "cafes")
        {
            var words = source == "hotels" ? new[] { "khach-san", "hotel" } : source == "restaurants" ? ["nha-hang", "restaurant"] : new[] { "cafe", "ca-phe" };
            var sectors = model.Collections.GetValueOrDefault("sectors", []).Where(x => words.Any(word => x.Item.Slug.Contains(word, StringComparison.OrdinalIgnoreCase))).Select(x => x.Item.Id).ToHashSet();
            rows = rows.Where(x => x.Document.SectorId.HasValue && sectors.Contains(x.Document.SectorId.Value) || words.Any(word => ContentService.Slug(x.Document.Category).Contains(word, StringComparison.OrdinalIgnoreCase)));
        }
        if (!string.IsNullOrEmpty(category)) rows = rows.Where(x => x.Document.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
        if (module == "jobs") rows = rows.Where(x => x.Document.ClosingAt == null || x.Document.ClosingAt > DateTimeOffset.UtcNow);
        rows = order switch
        {
            "title" => rows.OrderBy(x => x.Document.Title),
            "oldest" => rows.OrderBy(x => x.Item.UpdatedAt),
            "latest" => rows.OrderByDescending(x => x.Item.UpdatedAt),
            _ => rows.OrderByDescending(x => x.Document.Featured).ThenByDescending(x => x.Item.UpdatedAt)
        };
        var selected = rows.Take(Math.Clamp(limit, 1, 24)).ToList();
        if (selected.Count == 0) return "<p class=\"empty-state\">" + (model.Language == "vi" ? "Nội dung đang được cập nhật." : "Content is being updated.") + "</p>";
        return await views.Render(context, "/Views/Shared/_Cards.cshtml", (selected, model));
    }

    public static string GlobalCss(GlobalDesignSettings? settings)
    {
        if (settings == null) return "";
        var s = VisualPageSecurity.CleanGlobal(settings);
        var css = $":root{{--red:{s.BrandColor};--gold:{s.AccentColor};--ink:{s.TextColor};--cream:{s.BackgroundColor};--nt-container:{s.ContainerWidth}px;--nt-spacing:{s.SectionSpacing}px}}" +
            $"body{{font-family:'{s.FontFamily}',Arial,sans-serif}}.container-wide{{max-width:var(--nt-container)}}.section{{padding-top:var(--nt-spacing);padding-bottom:var(--nt-spacing)}}.button{{border-radius:{s.ButtonRadius}px}}";
        for (var i = 0; i < 6; i++) css += $"h{i + 1}{{font-size:clamp({Math.Max(16, s.HeadingSizes[i] / 2)}px,{(s.HeadingSizes[i] / 14d).ToString("0.##", CultureInfo.InvariantCulture)}vw,{s.HeadingSizes[i]}px)}}";
        return css + "@media(max-width:768px){.section{padding-top:calc(var(--nt-spacing)*.65);padding-bottom:calc(var(--nt-spacing)*.65)}}";
    }
}
