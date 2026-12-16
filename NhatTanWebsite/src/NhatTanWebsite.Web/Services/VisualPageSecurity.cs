using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AngleSharp.Css.Dom;
using AngleSharp.Css.Parser;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Services;

public static partial class VisualPageSecurity
{
    public const int MaxPayload = 2 * 1024 * 1024;
    private static readonly HashSet<string> Tags = new(("div section article aside header footer main nav p span small time mark code pre dl dt dd address sup sub strong em b i u s br h1 h2 h3 h4 h5 h6 a img picture source video button ul ol li table thead tbody tfoot tr th td caption blockquote figure figcaption hr details summary").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Attributes = new(("id class title datetime role href target rel src srcset sizes alt width height loading fetchpriority type controls muted autoplay loop playsinline preload poster colspan rowspan scope open tabindex aria-label aria-expanded aria-controls aria-hidden aria-selected aria-labelledby data-section data-carousel data-nt-widget data-nt-menu data-nt-source data-nt-category data-nt-count data-nt-order data-nt-layout data-nt-map data-nt-tab data-nt-panel data-nt-icon data-nt-name data-nt-effect").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Properties = new(("color background background-color background-image background-size background-position background-repeat font-family font-size font-weight font-style line-height letter-spacing text-align text-decoration text-transform white-space word-break overflow-wrap display flex flex-direction flex-wrap justify-content align-items align-content align-self flex-basis flex-grow flex-shrink gap row-gap column-gap grid-template-columns grid-template-rows grid-column grid-row width min-width max-width height min-height max-height margin margin-top margin-right margin-bottom margin-left padding padding-top padding-right padding-bottom padding-left border border-width border-style border-color border-radius border-top border-right border-bottom border-left box-shadow opacity object-fit object-position overflow overflow-x overflow-y position top right bottom left z-index list-style list-style-type vertical-align aspect-ratio transform transform-origin transition cursor visibility").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ComponentProperties = new(("type tagName name attributes components content classes style src alt title href target rel void removable draggable droppable editable selectable hoverable copyable layerable highlightable badgable resizable stylable unstylable propagate dmode controls autoplay loop muted poster preload textName custom-name ntSource ntCategory ntCount ntOrder ntLayout ntMap ntEffect").Split(' '), StringComparer.Ordinal);
    private static readonly HashSet<string> Types = new(("default wrapper text textnode image video link link-block label table thead tbody tfoot row cell cell-top map comment nt-heading nt-language nt-navigation nt-dynamic nt-map nt-contact nt-icon nt-section nt-container nt-columns nt-slideshow nt-tabs nt-listing nt-detail-extras nt-brand-links").Split(' '), StringComparer.Ordinal);

    public static VisualPageDocument Clean(VisualPageDocument value)
    {
        if (value.FormatVersion != 1) throw new ArgumentException("Định dạng thiết kế không được hỗ trợ.");
        if (value.Html == null || value.Css == null || value.ProjectJson == null || value.Html.Length + value.Css.Length + value.ProjectJson.Length > MaxPayload)
            throw new ArgumentException("Thiết kế vượt giới hạn 2 MB.");
        value.Html = CleanHtml(value.Html);
        value.Css = CleanCss(value.Css);
        value.ProjectJson = CleanProject(value.ProjectJson);
        return value;
    }

    public static string CleanHtml(string html)
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        sanitizer.AllowedTags.UnionWith(Tags);
        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedAttributes.UnionWith(Attributes);
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.UnionWith(["https", "http", "mailto", "tel"]);
        var clean = sanitizer.Sanitize(html);
        var dom = new HtmlParser().ParseDocument("<!doctype html><html><body>" + clean + "</body></html>");
        if (dom.All.Length > 6000) throw new ArgumentException("Trang có quá nhiều thành phần.");
        foreach (var element in dom.Body!.QuerySelectorAll("*"))
        {
            foreach (var attribute in element.Attributes.ToArray())
                if (!SafeAttribute(attribute.Name, attribute.Value)) element.RemoveAttribute(attribute.Name);
            if (element.LocalName == "button") element.SetAttribute("type", "button");
            if (element.LocalName == "a" && element.GetAttribute("target") == "_blank") element.SetAttribute("rel", "noopener noreferrer");
            if (element.LocalName == "img" && !element.HasAttribute("loading")) element.SetAttribute("loading", "lazy");
            if (element.HasAttribute("data-nt-source"))
            {
                if (!new[] { "sectors", "brands", "hotels", "restaurants", "cafes", "news", "jobs", "contact", "contact-details" }.Contains(element.GetAttribute("data-nt-source")))
                    throw new ArgumentException("Nguồn dữ liệu không hợp lệ.");
                element.InnerHtml = ""; // Dynamic content is always generated from published CMS data.
            }
            if (element.GetAttribute("data-nt-widget") is "contact" or "map" or "navigation" or "language" or "listing" or "detail-extras" or "brand-links") element.InnerHtml = "";
        }
        return dom.Body.InnerHtml;
    }

    private static bool SafeAttribute(string name, string value)
    {
        name = name.ToLowerInvariant();
        if (!Attributes.Contains(name) || value.Length > 4000 || value.Any(c => char.IsControl(c) && !char.IsWhiteSpace(c))) return false;
        if (name is "id" or "class") return Regex.IsMatch(value, @"^[a-zA-Z0-9_\-\s:]*$");
        if (name is "href") return SafeLink(value);
        if (name is "src" or "poster") return SafeResource(value);
        if (name == "srcset") return value.Split(',').All(part => SafeResource(part.Trim().Split(' ')[0]));
        if (name == "target") return value is "_blank" or "_self";
        if (name == "type") return value == "button";
        if (name == "preload") return value is "none" or "metadata" or "auto";
        return true;
    }

    public static bool SafeLink(string value) => value.StartsWith('#') || ContentService.SafeUrl(value) ||
        (Uri.TryCreate(value, UriKind.Absolute, out var url) && url.Scheme is "mailto" or "tel" && !value.Any(char.IsControl));
    public static bool SafeResource(string value) => !string.IsNullOrWhiteSpace(value) && ContentService.SafeUrl(value) && !value.StartsWith('#');

    public static string CleanCss(string css, string? scope = null)
    {
        if (css.Length > 250000) throw new ArgumentException("CSS vượt giới hạn.");
        // Reject obfuscated escape sequences before parsing. No imports, executable functions, or external CSS resources.
        css = Regex.Replace(css, @"/\*[\s\S]*?\*/", "");
        if (css.Contains('\\') || css.Contains('<') || css.Contains('>') && css.Contains("</", StringComparison.Ordinal))
            throw new ArgumentException("CSS chứa ký tự không hợp lệ.");
        var sheet = new CssParser(new CssParserOptions { IsIncludingUnknownDeclarations = true, IsIncludingUnknownRules = true }).ParseStyleSheet(css);
        var output = new StringBuilder();
        void Rules(IEnumerable<ICssRule> rules, int depth)
        {
            if (depth > 4) throw new ArgumentException("CSS lồng quá sâu.");
            foreach (var rule in rules)
            {
                if (rule is ICssStyleRule style)
                {
                    var declarations = CleanDeclarations(style.Style);
                    var selectors = style.SelectorText.Split(',').Select(x => x.Trim()).Where(SafeSelector).ToArray();
                    if (declarations.Length == 0 || selectors.Length == 0) continue;
                    if (scope != null) selectors = selectors.Select(x => ScopeSelector(x, scope)).ToArray();
                    output.Append(string.Join(',', selectors)).Append('{').Append(declarations).Append('}');
                }
                else if (rule is ICssMediaRule media)
                {
                    var condition = media.Media.MediaText;
                    if (!Regex.IsMatch(condition, @"^[a-zA-Z0-9\s:().,\-]+$") || !condition.Contains("width", StringComparison.OrdinalIgnoreCase) && !condition.Contains("reduced-motion", StringComparison.OrdinalIgnoreCase)) continue;
                    output.Append("@media ").Append(condition).Append('{');
                    Rules(media.Rules, depth + 1);
                    output.Append('}');
                }
                // All other at-rules, including imports, keyframes and font-face, are excluded.
            }
        }
        Rules(sheet.Rules, 0);
        return output.ToString();
    }

    private static bool SafeSelector(string selector) => selector.Length is > 0 and < 700 &&
        Regex.IsMatch(selector, @"^[a-zA-Z0-9_\-\s.#:*+>~()\[\]='""|^$]+$") &&
        !selector.Contains(":has", StringComparison.OrdinalIgnoreCase) && !selector.Contains(":host", StringComparison.OrdinalIgnoreCase);

    private static string ScopeSelector(string selector, string scope)
    {
        selector = Regex.Replace(selector, @"^(?:(?:html|body|:root)(?:\s+|$))+", "").Trim();
        return selector.Length == 0 ? scope : scope + " " + selector;
    }

    private static string CleanDeclarations(ICssStyleDeclaration declaration)
    {
        var output = new StringBuilder();
        foreach (var property in declaration)
        {
            var name = property.Name.ToLowerInvariant();
            var value = property.Value.Trim();
            if (!Properties.Contains(name) || !SafeCssValue(value)) continue;
            if (name == "position" && value is not ("relative" or "absolute" or "static")) continue;
            if (name == "z-index" && (!int.TryParse(value, out var layer) || layer is < 0 or > 100)) continue;
            output.Append(name).Append(':').Append(value).Append(';');
        }
        return output.ToString();
    }

    private static bool SafeCssValue(string value)
    {
        if (value.Length > 1500 || value.Contains('\\') || value.Contains('<') || value.Contains('>') || value.Contains('@') || value.Contains('{') || value.Contains('}')) return false;
        if (Regex.IsMatch(value, @"expression|javascript|vbscript|behavior|binding|attr\s*\(|image-set|paint\s*\(", RegexOptions.IgnoreCase)) return false;
        foreach (Match url in Regex.Matches(value, @"url\s*\(([^)]*)\)", RegexOptions.IgnoreCase))
        {
            var resource = url.Groups[1].Value.Trim().Trim('\'', '"');
            if (!Regex.IsMatch(resource, @"^/media/[0-9a-fA-F-]{36}(/thumb)?$|^/images/[a-zA-Z0-9_.-]+$")) return false;
        }
        return true;
    }

    public static string CleanProject(string json)
    {
        JsonNode? node;
        try { node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = 64 }); }
        catch (JsonException) { throw new ArgumentException("Project Data không hợp lệ."); }
        if (node is not JsonObject project) throw new ArgumentException("Project Data phải là JSON object.");
        var count = 0;
        JsonNode? Walk(JsonNode? value, int depth, string context = "")
        {
            if (++count > 40000 || depth > 48) throw new ArgumentException("Project Data quá phức tạp.");
            if (value is JsonArray array)
            {
                var items = new JsonArray();
                foreach (var child in array) items.Add(Walk(child, depth + 1, context));
                return items;
            }
            if (value is not JsonObject obj) return value?.DeepClone();
            var result = new JsonObject();
            foreach (var pair in obj)
            {
                var key = pair.Key;
                if (key is "__proto__" or "constructor" or "prototype" || key.StartsWith("script", StringComparison.OrdinalIgnoreCase) || key.StartsWith("on", StringComparison.OrdinalIgnoreCase)) continue;
                if (context == "attributes")
                {
                    var text = pair.Value?.ToString() ?? "";
                    if (SafeAttribute(key, text)) result[key.ToLowerInvariant()] = text;
                    continue;
                }
                if (context == "style")
                {
                    var propertyName = key.ToLowerInvariant();
                    var text = pair.Value?.ToString() ?? "";
                    if (Properties.Contains(propertyName) && SafeCssValue(text) && (propertyName != "position" || text is "relative" or "absolute" or "static") && (propertyName != "z-index" || int.TryParse(text, out var zIndex) && zIndex is >= 0 and <= 100)) result[propertyName] = text;
                    continue;
                }
                if (context == "component" && !ComponentProperties.Contains(key)) continue;
                if (context == "component" && key is "components" or "content" && obj["attributes"] is JsonObject widgetAttributes
                    && (widgetAttributes.ContainsKey("data-nt-source") || widgetAttributes["data-nt-widget"]?.ToString() is "contact" or "map" or "navigation" or "language" or "listing" or "detail-extras" or "brand-links"))
                {
                    if(key=="components")result[key]=new JsonArray();
                    continue;
                }
                if (key == "classes" && pair.Value is JsonArray classes)
                {
                    var allowed = new JsonArray();
                    foreach (var entry in classes)
                    {
                        var className = entry is JsonObject cl ? cl["name"]?.ToString() ?? cl["id"]?.ToString() : entry?.ToString();
                        if (className != null && Regex.IsMatch(className, @"^[a-zA-Z0-9_-]+$")) allowed.Add(className);
                    }
                    result[key] = allowed;
                    continue;
                }
                if (key == "type" && context == "component" && !Types.Contains(pair.Value?.ToString() ?? "default")) throw new ArgumentException("Loại component không được hỗ trợ.");
                if(key is "name" or "custom-name" or "textName") {result[key]=CleanLabel(pair.Value?.ToString()??"");continue;}
                if (key == "tagName" && pair.Value != null && !Tags.Contains(pair.Value.ToString()) && pair.Value.ToString() != "body"
                    && !(pair.Value.ToString().Length == 0 && obj["type"]?.ToString() is "textnode" or "comment"))
                    throw new ArgumentException("Thẻ component không được hỗ trợ: " + pair.Value.ToString());
                if (key is "src" or "poster" && pair.Value != null && !SafeResource(pair.Value.ToString())) continue;
                if (key == "href" && pair.Value != null && !SafeLink(pair.Value.ToString())) continue;
                if (key == "content" || key == "components" && pair.Value is JsonValue)
                {
                    // GrapesJS textnode renders via a text node, not innerHTML. Encoding here would double-encode
                    // ampersands/comparison symbols on every reopen and eventually change existing page content.
                    result[key] = key=="content"&&obj["type"]?.ToString()=="textnode"
                        ? pair.Value?.ToString()??""
                        : CleanHtml(pair.Value?.ToString() ?? "");
                    continue;
                }
                var next = key is "component" or "components" ? "component" : key is "attributes" or "style" ? key : "";
                result[key] = Walk(pair.Value, depth + 1, next);
            }
            return result;
        }
        var clean = new JsonObject();
        if (project["pages"] is JsonArray pages)
        {
            if (pages.Count > 1) throw new ArgumentException("Mỗi nội dung chỉ lưu một trang thiết kế.");
            var safePages = new JsonArray();
            foreach (var page in pages.OfType<JsonObject>())
            {
                // Frame URLs, canvas scripts and arbitrary page configuration are never restored from persisted JSON.
                var component = page["component"];
                if (component == null && page["frames"] is JsonArray frames && frames.FirstOrDefault() is JsonObject frame) component = frame["component"];
                if (component == null) continue;
                var pageId=page["id"]?.ToString()??"main";
                safePages.Add(new JsonObject { ["id"] = Regex.IsMatch(pageId,@"^[a-zA-Z0-9_-]{1,120}$")?pageId:"main", ["name"] = CleanLabel(page["name"]?.ToString() ?? ""), ["component"] = Walk(component, 0, "component") });
            }
            clean["pages"] = safePages;
        }
        if (project["styles"] is JsonArray styles)
        {
            var safeStyles = new JsonArray();
            foreach (var rule in styles.OfType<JsonObject>())
            {
                var atRule = rule["atRuleType"]?.ToString() ?? "";
                var media = rule["mediaText"]?.ToString() ?? "";
                if (atRule is not ("" or "media") || media.Length > 0 && (!Regex.IsMatch(media, @"^[a-zA-Z0-9\s:().,\-]+$") || !media.Contains("width", StringComparison.OrdinalIgnoreCase) && !media.Contains("reduced-motion", StringComparison.OrdinalIgnoreCase))) continue;
                var selectors = new JsonArray();
                if (rule["selectors"] is JsonArray rawSelectors)
                    foreach (var selector in rawSelectors)
                    {
                        var name = selector is JsonObject selected ? selected["name"]?.ToString() : selector?.ToString();
                        if (name == null || !SafeSelector(name)) continue;
                        if (selector is JsonObject selectorObject) selectors.Add(new JsonObject { ["name"] = name, ["type"] = selectorObject["type"]?.DeepClone() ?? JsonValue.Create(1) });
                        else selectors.Add(name);
                    }
                var safeRule = new JsonObject { ["selectors"] = selectors, ["style"] = Walk(rule["style"], 0, "style") ?? new JsonObject() };
                if (rule["selectorsAdd"] is JsonValue extra && SafeSelector(extra.ToString())) safeRule["selectorsAdd"] = extra.ToString();
                if (media.Length > 0) { safeRule["atRuleType"] = "media"; safeRule["mediaText"] = media; }
                safeStyles.Add(safeRule);
            }
            clean["styles"] = safeStyles;
        }
        if (project["assets"] is JsonArray assets)
        {
            var safeAssets = new JsonArray();
            foreach (var asset in assets.OfType<JsonObject>())
                if (asset["src"] is {} src && SafeResource(src.ToString()))
                    safeAssets.Add(new JsonObject { ["type"] = "image", ["src"] = src.ToString(), ["name"] = CleanLabel(asset["name"]?.ToString() ?? "") });
            clean["assets"] = safeAssets;
        }
        return clean.ToJsonString();
    }

    private static string CleanLabel(string text)
    {
        text=System.Net.WebUtility.HtmlDecode(text);
        return new string(text.Where(c=>!char.IsControl(c)&&c is not ('<' or '>' or '\'' or '"' or '`')).Take(200).ToArray());
    }

    public static GlobalDesignSettings CleanGlobal(GlobalDesignSettings value)
    {
        foreach (var color in new[] { value.BrandColor, value.AccentColor, value.TextColor, value.BackgroundColor })
            if (color == null || !Regex.IsMatch(color, @"^#[0-9a-fA-F]{6}$")) throw new ArgumentException("Màu thiết kế phải ở dạng #RRGGBB.");
        if (!new[] { "Be Vietnam Pro", "Arial", "Georgia", "Tahoma", "Verdana" }.Contains(value.FontFamily)) throw new ArgumentException("Font chữ không được hỗ trợ.");
        if (value.ContainerWidth is < 800 or > 1800 || value.SectionSpacing is < 16 or > 180 || value.ButtonRadius is < 0 or > 40 || value.HeadingSizes == null || value.HeadingSizes.Length != 6 || value.HeadingSizes.Any(x => x is < 12 or > 120)) throw new ArgumentException("Kích thước thiết kế không hợp lệ.");
        return value;
    }
}


