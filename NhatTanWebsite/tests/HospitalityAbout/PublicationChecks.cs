using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.HospitalityAbout;

internal static class PublicationChecks
{
    public static async Task Run()
    {
        var cache=new PublicContentCache(new MemoryCache(new MemoryCacheOptions()));
        var options=new DbContextOptionsBuilder<WebsiteDbContext>().UseInMemoryDatabase("about-publication-"+Guid.NewGuid()).Options;
        await using var db=new WebsiteDbContext(options,cache);
        var service=new ContentService(db,cache);
        var oldDoc=new ContentDocument{Title="Previous introduction",Body="<p>Keep this revision.</p>",VisualPage=new(){Html="<h1>Previous design</h1>"}}.ToJson();
        var about=new ContentItem{Module="pages",Language="vi",Slug="gioi-thieu",DraftSlug="gioi-thieu",DraftJson=oldDoc,PublishedJson=oldDoc,PublishedAt=DateTimeOffset.UtcNow};
        var other=new ContentItem{Module="pages",Language="vi",Slug="other",DraftJson=new ContentDocument{Title="Unrelated draft"}.ToJson()};
        db.Contents.AddRange(about,other);await db.SaveChangesAsync();
        var untouched=other.DraftJson;
        await HospitalityIntroductionPublisher.Apply(db,service,"test actor");
        void Check(bool result,string name){if(!result)throw new InvalidOperationException(name);Console.WriteLine("PASS: "+name);}
        foreach(var language in new[]{"vi","en"})
        {
            var published=(await service.Public("pages",language)).Single(x=>x.Item.Slug=="gioi-thieu");
            Check(published.Document.VisualPage==null,"Published introduction uses the new Razor design "+language);
            Check(!published.Document.Summary.Contains("12")&&published.Document.Summary.Contains("11"),"Published introduction reflects temporarily excluded property "+language);
            Check(published.Item.TranslationKey==about.TranslationKey,"Language switch translation group retained "+language);
        }
        Check(await db.Revisions.AnyAsync(x=>x.ContentItemId==about.Id&&x.Json==oldDoc),"Prior published/draft design retained in revisions");
        Check(other.DraftJson==untouched&&other.PublishedJson==null,"Unrelated page remains unchanged and unpublished");
        await HospitalityIntroductionPublisher.Apply(db,service,"test repeat");
        Check(await db.Contents.CountAsync(x=>x.Module=="pages"&&x.Slug=="gioi-thieu")==2,"Repeated update creates no duplicate introductions");
        about.DraftSlug="pending-new-slug";await db.SaveChangesAsync();
        var version=about.Version;
        var rejected=false;
        try {await HospitalityIntroductionPublisher.Apply(db,service,"must reject");}
        catch(InvalidOperationException){rejected=true;}
        Check(rejected&&about.Version==version,"Pending slug change rejects update before writes");
        Console.WriteLine("Completed 10 introduction publication checks without SQL Server.");
    }
}
