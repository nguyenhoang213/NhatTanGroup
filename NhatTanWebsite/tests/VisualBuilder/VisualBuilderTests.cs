using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhatTanWebsite.Areas.Admin.Controllers;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.VisualBuilder;

internal static class VisualBuilderTests
{
    public static async Task Run(Action<bool,string> check, Action<Action,string> reject)
    {
        check(ContentDocument.Parse("{\"Title\":\"Legacy\",\"VisualPage\":{}}").VisualPage?.UseSiteLayout==true,"Existing visual pages keep shared header and footer by default");
        var standalone=VisualPageSecurity.Clean(new(){UseSiteLayout=false,Html="<header>Own header</header><footer>Own footer</footer>"});
        check(!standalone.UseSiteLayout && !ContentDocument.Parse(System.Text.Json.JsonSerializer.Serialize(new ContentDocument{Title="Standalone",VisualPage=standalone})).VisualPage!.UseSiteLayout,"Standalone page layout survives sanitization and document roundtrip");
        var html=VisualPageSecurity.CleanHtml("<section id='intro'><h1 onclick='alert(1)'>Hello</h1><img src='javascript:alert(1)' onerror='bad()'><a href='javascript:bad()'>bad</a><script>alert(1)</script><iframe src='https://evil.example'></iframe><form action='/vi/contact'><input name='Name'></form></section>");
        check(html.Contains("<h1>Hello</h1>")&&!html.Contains("onclick")&&!html.Contains("onerror")&&!html.Contains("javascript")&&!html.Contains("<script")&&!html.Contains("<iframe")&&!html.Contains("<form"),"Visual HTML excludes scripts, event handlers, arbitrary frames and forms");
        var links=VisualPageSecurity.CleanHtml("<a href='#contact'>Jump</a><a href='mailto:hello@example.invalid'>Email</a><a href='tel:123'>Call</a><a href='https://example.com' target='_blank'>Open</a>");
        check(links.Contains("#contact")&&links.Contains("mailto:")&&links.Contains("tel:")&&links.Contains("noopener noreferrer"),"Visual navigation keeps safe anchors, contact links and protected external links");
        var dynamic=VisualPageSecurity.CleanHtml("<div data-nt-source='news' data-nt-count='3'><p>Forged unpublished data</p></div>");
        check(dynamic.Contains("data-nt-source=\"news\"")&&!dynamic.Contains("Forged"),"Dynamic widgets discard supplied snapshots and resolve published CMS content at render time");
        reject(()=>VisualPageSecurity.CleanHtml("<div data-nt-source='users'></div>"),"Dynamic widgets reject non-public data sources");
        check(!VisualPageSecurity.CleanHtml("<p style='position:fixed'>Text</p>").Contains("style="),"Visual HTML cannot insert unscoped inline styles");
        var css=VisualPageSecurity.CleanCss("body{color:red}h2,.item{font-size:32px;position:fixed;z-index:9999} @media(max-width:768px){.item{width:100%}} @import url(https://evil.example/x.css); @font-face{font-family:evil;src:url(https://evil.example/f.woff)}", ".page-test");
        check(css.Contains(".page-test{color:")&&css.Contains(".page-test h2,.page-test .item")&&css.Contains("@media")&&css.Contains(".page-test .item{width:100%"),"Exported CSS and responsive rules are scoped to the page wrapper");
        check(!css.Contains("fixed")&&!css.Contains("9999")&&!css.Contains("@import")&&!css.Contains("@font-face")&&!css.Contains("evil"),"Visual CSS excludes overlays, imports and remote font resources");
        check(!VisualPageSecurity.CleanCss(".x{background-image:url(https://evil.example/pixel);color:blue}").Contains("evil"),"Visual CSS rejects arbitrary remote background resources");
        var asset=Guid.NewGuid();
        check(VisualPageSecurity.CleanCss($".x{{background-image:url('/media/{asset}');padding:20px}}").Contains(asset.ToString()),"Visual CSS permits images from the media library");
        reject(()=>VisualPageSecurity.CleanCss(".x{background:u\\72l(javascript:bad)}"),"Visual CSS rejects escaped executable syntax before parsing");
        var project=VisualPageSecurity.CleanProject("{\"pages\":[{\"component\":{\"type\":\"wrapper\",\"script\":\"alert(1)\",\"components\":[{\"type\":\"text\",\"content\":\"<strong>Safe</strong><script>bad()</script>\",\"attributes\":{\"onclick\":\"bad()\"},\"script-export\":\"bad()\",\"__proto__\":{\"polluted\":true}}]}}]}");
        check(project.Contains("Safe")&&!project.Contains("script")&&!project.Contains("onclick")&&!project.Contains("__proto__"),"Stored GrapesJS project data strips executable properties and prototype keys");
        reject(()=>VisualPageSecurity.CleanProject("{\"pages\":[{\"component\":{\"type\":\"script\"}}]}"),"Stored GrapesJS project data rejects executable component types");
        reject(()=>VisualPageSecurity.CleanProject("{\"pages\":[{\"component\":{\"tagName\":\"iframe\"}}]}"),"Stored GrapesJS project data rejects arbitrary frame components");
        reject(()=>VisualPageSecurity.CleanProject("not-json"),"Malformed project JSON is rejected");
        var textProject=VisualPageSecurity.CleanProject("{\"pages\":[{\"component\":{\"type\":\"textnode\",\"content\":\"R&D < 5 > 2\"}}]}");
        using(var textJson=JsonDocument.Parse(textProject))check(textJson.RootElement.GetProperty("pages")[0].GetProperty("component").GetProperty("content").GetString()=="R&D < 5 > 2","Plain text components retain special characters without repeated HTML encoding");
        var frameProject=VisualPageSecurity.CleanProject("{\"pages\":[{\"frames\":[{\"src\":\"https://evil.example\",\"component\":{\"type\":\"wrapper\",\"components\":[]}}]}],\"styles\":[{\"atRuleType\":\"import\",\"selectorsAdd\":\"body\",\"style\":{\"color\":\"red\"}}]}");
        check(!frameProject.Contains("evil")&&!frameProject.Contains("frames")&&!frameProject.Contains("import"),"Stored projects cannot restore external frames or CSS imports");
        var labelProject=VisualPageSecurity.CleanProject("{\"pages\":[{\"component\":{\"type\":\"text\",\"name\":\"&lt;img src=x onerror=bad()&gt;\",\"attributes\":{\"HREF\":\"javascript:bad()\"}}}]}");
        using(var parsed=JsonDocument.Parse(labelProject))
        {
            var component=parsed.RootElement.GetProperty("pages")[0].GetProperty("component");
            check(!component.GetProperty("name").GetString()!.Contains('<')&&!component.GetProperty("attributes").TryGetProperty("href",out _),"Project labels and case variants of URL attributes cannot inject executable editor markup");
        }
        reject(()=>VisualPageSecurity.Clean(new(){Html=new string('x',VisualPageSecurity.MaxPayload+1)}),"Oversized visual documents are rejected");
        reject(()=>VisualPageSecurity.CleanGlobal(new(){BrandColor="red;position:fixed"}),"Global styles reject CSS injection in colors");
        reject(()=>VisualPageSecurity.CleanGlobal(new(){FontFamily="url(https://evil.example)"}),"Global styles restrict font families");
        reject(()=>VisualPageSecurity.CleanGlobal(new(){HeadingSizes=[12]}),"Global styles validate all six heading sizes");
        check(VisualPageRenderer.GlobalCss(new()).Contains("--red:#b91c1c")&&VisualPageRenderer.GlobalCss(new()).Contains("h6"),"Global styles generate brand tokens and H1 to H6 rules");

        using var memory=new MemoryCache(new MemoryCacheOptions());
        var cache=new PublicContentCache(memory);
        await using var db=new WebsiteDbContext(new DbContextOptionsBuilder<WebsiteDbContext>().UseInMemoryDatabase("visual-tests-"+Guid.NewGuid()).Options,cache);
        var service=new ContentService(db,cache);
        var item=new ContentItem{Module="pages",Language="vi",Slug="original-url",DraftSlug="original-url"};db.Contents.Add(item);
        var document=new ContentDocument{Title="Original",MetaTitle="Original SEO",MetaDescription="Description",ImageId=asset,Sections=[new(){Title="Legacy section"}],GlobalDesign=new(){BrandColor="#223344"},VisualPage=new(){Html="<h2>Version one</h2>",Css="h2{color:red}"}};
        await service.Save(item,document,0,"visual-test");
        await service.Publish(item,item.Version,null,"visual-test");
        var active=item.PublishedJson;var previewVersion=item.Version;var previewHash=Hash(item.DraftJson);
        var next=ContentDocument.Parse(item.DraftJson);next.VisualPage!.Html="<h2>Version two</h2>";
        await service.Save(item,next,item.Version,"visual-test");
        check(item.PublishedJson==active&&ContentDocument.Parse(item.DraftJson).MetaTitle=="Original SEO"&&ContentDocument.Parse(item.DraftJson).ImageId==asset&&ContentDocument.Parse(item.DraftJson).Sections.Count==1&&item.Slug=="original-url","Visual draft updates preserve active HTML, SEO, images, legacy sections and URL");
        var controller=Controller(db,service,true);
        var stale=await controller.Apply(item.Id,new(){Version=previewVersion,Fingerprint=previewHash});
        check(stale is ConflictObjectResult&&item.PublishedJson==active,"Applying a preview refuses drafts changed since the preview was opened");
        var wrong=await controller.Apply(item.Id,new(){Version=item.Version,Fingerprint="altered"});
        check(wrong is ConflictObjectResult,"Applying a preview verifies the exact draft fingerprint");
        var viewer=Controller(db,service,false);
        var preview=await viewer.Preview(item.Id,item.Version);
        check(preview is ViewResult&&viewer.Response.Headers.CacheControl=="no-store"&&viewer.Response.Headers["X-Robots-Tag"].ToString().Contains("noindex"),"Editor can preview draft privately without publication permission");
        check(await viewer.Apply(item.Id,new(){Version=item.Version,Fingerprint=Hash(item.DraftJson)}) is ForbidResult,"Preview permission does not grant publication permission");
        var applied=await controller.Apply(item.Id,new(){Version=item.Version,Fingerprint=Hash(item.DraftJson)});
        check(applied is JsonResult&&item.PublishedJson==item.DraftJson&&ContentDocument.Parse(item.PublishedJson!).VisualPage!.Html.Contains("Version two"),"Applying the viewed draft publishes its exact version and invalidates public content cache");
        check(await db.Revisions.AnyAsync(x=>x.ContentItemId==item.Id&&x.Json==active),"Publication retains the prior active version in revision history");
        var prior=await db.Revisions.FirstAsync(x=>x.ContentItemId==item.Id&&x.Json==active);
        var restored=await controller.Restore(item.Id,prior.Id,new(){Version=item.Version});
        check(restored is JsonResult&&ContentDocument.Parse(item.DraftJson).VisualPage!.Html.Contains("Version one")&&ContentDocument.Parse(item.PublishedJson!).VisualPage!.Html.Contains("Version two"),"Restoring a visual revision changes the draft and leaves the active website intact");
        db.Media.Add(new(){Id=asset,Name="InMemory visual fixture"});await db.SaveChangesAsync();
        var http=new DefaultHttpContext();http.Request.Form=new FormCollection(new Dictionary<string,StringValues>());
        var metadata=new ContentController(db,service,new Permissions(true)){ControllerContext=new(){HttpContext=http},TempData=new TempDataDictionary(http,new TemporaryData())};
        var existing=ContentDocument.Parse(item.DraftJson);
        var updated=await metadata.Edit(new EditContentModel{Id=item.Id,Version=item.Version,Module="pages",Language="vi",TranslationKey=item.TranslationKey,Slug=item.DraftSlug,SectionsJson=JsonSerializer.Serialize(existing.Sections),Document=new(){Title="Metadata updated",MetaTitle="Changed SEO",ImageId=asset}});
        var retained=ContentDocument.Parse(item.DraftJson);
        check(updated is RedirectToActionResult&&retained.VisualPage?.Html.Contains("Version one")==true&&retained.GlobalDesign?.BrandColor=="#223344"&&retained.MetaTitle=="Changed SEO", "Editing metadata and SEO retains the visual project and global style settings");
        var empty=new ContentItem{Module="pages",Slug="empty-visual",DraftSlug="empty-visual"};db.Contents.Add(empty);await service.Save(empty,new(){Title="Empty draft",VisualPage=new()},0,"visual-test");
        var rejectedEmpty=false;try{await service.Publish(empty,empty.Version,null,"visual-test");}catch(ArgumentException){rejectedEmpty=true;}
        check(rejectedEmpty&&empty.PublishedJson==null,"Empty visual drafts cannot accidentally replace a published website");
        check(!db.Database.IsSqlServer(),"Visual builder unit tests never connect to SQL Server");
    }

    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static DesignerController Controller(WebsiteDbContext db,ContentService service,bool publish)=>new(db,service,null!,null!,null!,null!,new Permissions(publish))
    {ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext()}};
    private sealed class Permissions(bool publish):IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(System.Security.Claims.ClaimsPrincipal user,object? resource,string policyName)=>Task.FromResult(!policyName.EndsWith(".publish",StringComparison.Ordinal)||publish?AuthorizationResult.Success():AuthorizationResult.Failed());
        public Task<AuthorizationResult> AuthorizeAsync(System.Security.Claims.ClaimsPrincipal user,object? resource,IEnumerable<IAuthorizationRequirement> requirements)=>Task.FromResult(AuthorizationResult.Failed());
    }
    private sealed class TemporaryData:ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();
        public void SaveTempData(HttpContext context,IDictionary<string,object> values){}
    }
}
