using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;
using System.Security.Claims;

if(args.Contains("--unified-studio"))
{
    try { await NhatTanWebsite.Tests.UnifiedStudio.BrowserChecks.Run(); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--hospitality-system")||args.Contains("--hospitality-header-import")||args.Contains("--hospitality-system-live"))
{
    try { await NhatTanWebsite.Tests.HospitalitySystem.BrowserChecks.Run(header:args.Contains("--hospitality-header-import"),live:args.Contains("--hospitality-system-live")); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--hospitality-home")||args.Contains("--hospitality-home-import")||args.Contains("--hospitality-home-live"))
{
    try { await NhatTanWebsite.Tests.HospitalityHome.BrowserChecks.Run(import:args.Contains("--hospitality-home-import"),live:args.Contains("--hospitality-home-live")); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--hospitality-cms-import"))
{
    try { await NhatTanWebsite.Tests.HospitalityAbout.BrowserChecks.Run(cmsImport:true); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--hospitality-local-preview"))
{
    try { await NhatTanWebsite.Tests.HospitalityAbout.BrowserChecks.Run(localPreview:true); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--hospitality-publication"))
{
    try { await NhatTanWebsite.Tests.HospitalityAbout.PublicationChecks.Run(); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--hospitality-about"))
{
    try { await NhatTanWebsite.Tests.HospitalityAbout.BrowserChecks.Run(); }
    catch(Exception error){Console.Error.WriteLine(error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--signature-design"))
{
    try{await NhatTanWebsite.Tests.VisualBuilder.BrowserAcceptance.Run(signature:true);}
    catch(Exception error){Console.Error.WriteLine("Signature acceptance failed: "+error.Message);Environment.ExitCode=1;}
    return;
}

if(args.Contains("--website-browser"))
{
    try{await NhatTanWebsite.Tests.VisualBuilder.BrowserAcceptance.Run(website:true);}
    catch(Exception error){Console.Error.WriteLine("Website browser acceptance failed: "+error.Message);Environment.ExitCode=1;}
    return;
}

if (args.Contains("--visual-builder-sql"))
{
    try { await NhatTanWebsite.Tests.CmsLocal.CmsLocalTests.Run(visual:true); }
    catch (Exception error)
    {
        Console.Error.WriteLine("Visual Builder SQL acceptance failed: " + error.Message);
        Environment.ExitCode = 1;
    }
    return;
}

if(args.Contains("--map-live"))
{
    try{await NhatTanWebsite.Tests.VisualBuilder.BrowserAcceptance.Run(liveMap:true);}
    catch(Exception error){Console.Error.WriteLine("Live Google Maps check failed: "+error.Message);Environment.ExitCode=1;}
    return;
}

if (args.Contains("--visual-builder")||args.Contains("--visual-builder-all"))
{
    try { await NhatTanWebsite.Tests.VisualBuilder.BrowserAcceptance.Run(args.Contains("--visual-builder-all")); }
    catch (Exception error)
    {
        Console.Error.WriteLine("Visual Builder acceptance failed: " + error.Message);
        Environment.ExitCode = 1;
    }
    return;
}

if (args.Contains("--cms-local"))
{
    try { await NhatTanWebsite.Tests.CmsLocal.CmsLocalTests.Run(); }
    catch (Exception error)
    {
        Console.Error.WriteLine("CMS local acceptance failed: " + error.Message);
        Environment.ExitCode = 1;
    }
    return;
}
if (args.Contains("--sql-server"))
{
    try { await NhatTanWebsite.Tests.Database.SqlServerTests.Run(); }
    catch (Exception error)
    {
        Console.Error.WriteLine("SQL acceptance failed: " + error.Message);
        Environment.ExitCode = 1;
    }
    return;
}

var passed=0;
void Check(bool result,string name){if(!result)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);passed++;}
void Reject(Action action,string name){try{action();}catch(ArgumentException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}throw new Exception("FAIL: "+name);}
var cache=new PublicContentCache(new MemoryCache(new MemoryCacheOptions()));
var options=new DbContextOptionsBuilder<WebsiteDbContext>().UseInMemoryDatabase("website-tests-"+Guid.NewGuid()).Options;
await using var db=new WebsiteDbContext(options,cache);
await db.Database.EnsureCreatedAsync();
var service=new ContentService(db,cache);
Check(ContentService.Slug("Khách sạn Nhật Tân – Đẳng cấp")=="khach-san-nhat-tan-dang-cap","Vietnamese slug");
Reject(()=>WebsiteConnection.Validate("Server=localhost;Database=HRM_DB;Integrated Security=true"),"Reject HRM database");
Reject(()=>WebsiteConnection.Validate(null),"Reject missing database configuration");
Check(WebsiteConnection.Validate("Server=localhost;Database=WEBSITE_DB;Integrated Security=true").Contains("WEBSITE_DB"),"Accept website database only");
foreach(var url in new[]{"javascript:alert(1)","//evil.example","/\\evil","data:text/html,test","/a\nb"})Check(!ContentService.SafeUrl(url),"Reject unsafe URL "+url.Replace('\n',' '));
Check(ContentService.SafeUrl("/vi/news")&&ContentService.SafeUrl("https://example.com"),"Accept safe URLs");
var clean=ContentService.Clean(new(){Title="Test",Body="<script>alert(1)</script><p onclick='bad()'>Text <strong>safe</strong><a href='javascript:bad()'>link</a><iframe src='https://evil'></iframe></p>"});
Check(!clean.Body.Contains("script")&&!clean.Body.Contains("onclick")&&!clean.Body.Contains("javascript")&&!clean.Body.Contains("iframe")&&clean.Body.Contains("<strong>safe</strong>"),"HTML allowlist strips XSS");
Reject(()=>ContentService.Clean(new(){Title="Test",Sections=[new(){Type="javascript"}]}),"Reject unsupported sections");
Reject(()=>ContentService.Clean(new(){Title="Test",Sections=[new(){Background="red; background:url(evil)"}]}),"Reject arbitrary section styles");
Reject(()=>ContentService.Clean(new(){Title="Test",Links=[new(){Label="bad",Url="javascript:alert(1)"}]}),"Reject unsafe navigation");
var item=new ContentItem{Module="pages",Language="vi",Slug="test",DraftSlug="test"};db.Contents.Add(item);
await service.Save(item,new(){Title="Version 1",Body="<p>One</p>",Sections=[new(){Type="stats",Entries=[new(){Value="9",Label="Hotels"}]}]},0,"tester");
Check((await service.Public("pages","vi")).Count==0,"Draft is private");
await service.Publish(item,item.Version,null,"tester");
Check((await service.Public("pages","vi")).Single().Document.Title=="Version 1","Publish visible immediately and invalidates cache");
var published=item.PublishedJson;var oldVersion=item.Version;
await service.Save(item,new(){Title="Version 2",Sections=[new(){Type="text",Visible=false},new(){Type="cta",Title="B"},new(){Type="text",Title="A"}]},item.Version,"tester");
Check(item.PublishedJson==published&&(await service.Public("pages","vi")).Single().Document.Title=="Version 1","Draft changes preserve live version");
Check(ContentDocument.Parse(item.DraftJson).Sections.Select(x=>x.Type).SequenceEqual(new[]{"text","cta","text"}),"Section order persisted");
Check(!ContentDocument.Parse(item.DraftJson).Sections[0].Visible,"Section visibility persisted");
try{await service.Save(item,new(){Title="Conflict"},oldVersion,"tester");throw new Exception("No concurrency protection");}catch(DbUpdateConcurrencyException){Check(true,"Reject stale editor version");}
await service.Publish(item,item.Version,DateTimeOffset.UtcNow.AddMinutes(10),"tester");
Check((await service.Public("pages","vi")).Single().Document.Title=="Version 1","Scheduled publication preserves current version");
var scheduled=item.ScheduledJson;
await service.Save(item,new(){Title="Version 3"},item.Version,"tester");
Check(item.ScheduledJson==scheduled,"Scheduled snapshot independent of later drafts");
item.PublishAt=DateTimeOffset.UtcNow.AddMinutes(-1);item.Version++;await db.SaveChangesAsync();
Check((await service.Public("pages","vi")).Single().Document.Title=="Version 2","Due scheduled snapshot becomes public");
var revision=await db.Revisions.OrderBy(x=>x.Id).FirstAsync();await service.Save(item,ContentDocument.Parse(revision.Json),item.Version,"tester");
Check(ContentDocument.Parse(item.DraftJson).Title=="Version 1"&&(await service.Public("pages","vi")).Single().Document.Title=="Version 2","Restore affects draft only");
Check(await db.Activity.CountAsync()>0&&await db.Revisions.CountAsync()>=4,"Business audit and version history retained");
Check((await service.Public("pages","en")).Count==0,"No cross-language content leakage");
var en=new ContentItem{Module="pages",Language="en",TranslationKey=item.TranslationKey,Slug="test-en",DraftSlug="test-en"};db.Contents.Add(en);await service.Save(en,new(){Title="English"},0,"tester");await service.Publish(en,en.Version,null,"tester");
Check((await service.Public("pages","en")).Single().Document.Title=="English","Independent English publication");
item.PublishedJson=null;item.ScheduledJson=null;item.PublishAt=null;item.Version++;await db.SaveChangesAsync();
Check((await service.Public("pages","vi")).Count==0,"Hide invalidates public cache");
var slugged=new ContentItem{Module="news",Language="vi",Slug="live-url",DraftSlug="live-url"};db.Contents.Add(slugged);
await service.Save(slugged,new(){Title="Live"},0,"tester");await service.Publish(slugged,slugged.Version,null,"tester");
var publicDate=(await service.Public("news","vi")).Single().Item.UpdatedAt;
slugged.DraftSlug="draft-url";await service.Save(slugged,new(){Title="Future"},slugged.Version,"tester");
Check((await service.Public("news","vi")).Single().Item.Slug=="live-url","Draft slug does not change live URL");
Check((await service.Public("news","vi")).Single().Item.UpdatedAt==publicDate,"Draft save does not change public publication date");
await service.Publish(slugged,slugged.Version,DateTimeOffset.UtcNow.AddMinutes(-1),"tester");
Check((await service.Public("news","vi")).Single().Item.Slug=="draft-url","Immediate publication updates URL");
slugged.DraftSlug="scheduled-url";await service.Save(slugged,new(){Title="Scheduled"},slugged.Version,"tester");await service.Publish(slugged,slugged.Version,DateTimeOffset.UtcNow.AddDays(1),"tester");
slugged.PublishAt=DateTimeOffset.UtcNow.AddSeconds(-1);slugged.Version++;await db.SaveChangesAsync();
Check((await service.Public("news","vi")).Single().Item.Slug=="scheduled-url","Scheduled URL activates with snapshot");
await service.Save(slugged,new(){Title="Next schedule"},slugged.Version,"tester");await service.Publish(slugged,slugged.Version,DateTimeOffset.UtcNow.AddDays(2),"tester");
Check((await service.Public("news","vi")).Single().Document.Title=="Scheduled","Rescheduling preserves latest public snapshot");
Reject(()=>ContentService.Clean(new(){Title="X",AnalyticsId="G-X\"><script>"}),"Reject arbitrary analytics script");
var sectionId=Guid.NewGuid();Reject(()=>ContentService.Clean(new(){Title="X",Sections=[new(){Id=sectionId},new(){Id=sectionId}]}),"Reject duplicate section IDs");

var services=new ServiceCollection();services.AddLogging();services.AddDbContext<WebsiteDbContext>(o=>o.UseInMemoryDatabase("identity-tests-"+Guid.NewGuid()));
services.AddIdentityCore<WebsiteUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<WebsiteDbContext>();
using var provider=services.BuildServiceProvider();using var scope=provider.CreateScope();
var manager=scope.ServiceProvider.GetRequiredService<UserManager<WebsiteUser>>();var user=new WebsiteUser{UserName="editor@example.invalid",Email="editor@example.invalid"};
await manager.CreateAsync(user);var handler=new PermissionHandler(manager);
async Task<bool> Allowed(string role,string? claim,bool active=true)
{
    user.IsActive=active;await manager.UpdateAsync(user);
    var claims=new List<Claim>{new(ClaimTypes.NameIdentifier,user.Id),new(ClaimTypes.Role,role)};if(claim!=null)claims.Add(new("permission",claim));
    var requirement=new OperationAuthorizationRequirement{Name="news.publish"};var context=new AuthorizationHandlerContext([requirement],new ClaimsPrincipal(new ClaimsIdentity(claims,"test")),null);
    await handler.HandleAsync(context);return context.HasSucceeded;
}
Check(!await Allowed("Editor",null),"Editor denied by default");Check(!await Allowed("Editor","news.edit"),"Edit does not grant publication");Check(await Allowed("Editor","news.publish"),"Explicit module operation permission");Check(await Allowed("Admin",null),"Admin content permissions");Check(await Allowed("SuperAdmin",null),"SuperAdmin permissions");Check(!await Allowed("SuperAdmin",null,false),"Inactive account denied even with SuperAdmin role");
await NhatTanWebsite.Tests.Accounts.AccountTests.Run(Check);
await NhatTanWebsite.Tests.VisualBuilder.VisualBuilderTests.Run(Check, Reject);
await NhatTanWebsite.Tests.VisualBuilder.MapEmbedTests.Run(Check, Reject);
await NhatTanWebsite.Tests.Content.ContentValidationTests.Run(Check, Reject);
await NhatTanWebsite.Tests.Database.DatabaseGuardTests.Run(Check, Reject);
Console.WriteLine($"Completed {passed} checks. SQL Server was never accessed.");
