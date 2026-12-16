using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Services;

public static class HospitalityIntroductionPublisher
{
    public static async Task Run(IServiceProvider services, IConfiguration configuration)
    {
        var connection=WebsiteConnection.Validate(configuration.GetConnectionString("Website"));
        var server=new SqlConnectionStringBuilder(connection).DataSource;
        if(!new[]{"localhost",".","(local)","127.0.0.1","tcp:127.0.0.1,1433","tcp:localhost,1433",Environment.MachineName}.Contains(server,StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Introduction publication is restricted to local WEBSITE_DB.");
        var db=services.GetRequiredService<WebsiteDbContext>();
        if(!db.Database.IsSqlServer())throw new InvalidOperationException("Local SQL Server WEBSITE_DB is required.");
        if((await db.Database.GetPendingMigrationsAsync()).Any())throw new InvalidOperationException("Pending migrations must be handled separately by an explicit migration command.");
        await using var transaction=await db.Database.BeginTransactionAsync();
        await Apply(db,services.GetRequiredService<ContentService>(),"Local introduction update: "+Environment.UserName);
        await transaction.CommitAsync();
        Console.WriteLine("Published introduction VI/EN in local WEBSITE_DB. Prior content is retained in revision history.");
    }

    public static async Task Apply(WebsiteDbContext db, ContentService contents, string actor)
    {
        var existing=await db.Contents.Where(x=>x.Module=="pages"&&(x.Slug=="gioi-thieu"||x.DraftSlug=="gioi-thieu")).ToListAsync();
        if(existing.GroupBy(x=>x.Language).Any(x=>x.Count()>1))throw new InvalidOperationException("Conflicting introduction documents require manual review.");
        if(existing.Any(x=>x.Slug!="gioi-thieu"||(x.DraftSlug.Length>0&&x.DraftSlug!="gioi-thieu")))throw new InvalidOperationException("An introduction slug change is pending; resolve it before publishing.");
        var translationKey=existing.FirstOrDefault()?.TranslationKey??Guid.NewGuid();
        if(existing.Any(x=>x.TranslationKey!=translationKey))throw new InvalidOperationException("Introduction translations do not belong to the same translation group.");
        foreach(var language in new[]{"vi","en"})
        {
            var item=existing.SingleOrDefault(x=>x.Language==language);
            if(item==null)
            {
                item=new(){Module="pages",Language=language,Slug="gioi-thieu",DraftSlug="gioi-thieu",TranslationKey=translationKey};
                db.Contents.Add(item);
            }
            else if(!await db.Revisions.AnyAsync(x=>x.ContentItemId==item.Id&&x.Json==item.DraftJson))
                db.Revisions.Add(new(){ContentItemId=item.Id,Json=item.DraftJson,Slug=item.Slug,Actor=actor});
            var vi=language=="vi";
            var summary=vi?"Khám phá 11 cơ sở lưu trú, Café Nhật Tân và Nhà hàng Nhật Tân. Phương Đông tạm dừng giới thiệu trong thời gian sửa chữa.":"Discover 11 accommodation properties, Café Nhật Tân and Nhật Tân Restaurant. Phương Đông is temporarily excluded during renovation.";
            await contents.Save(item,new()
            {
                Title=vi?"Giới thiệu Nhật Tân":"About Nhật Tân",
                Summary=summary,MetaTitle=vi?"Giới thiệu hệ thống Nhật Tân":"The Nhật Tân hospitality collection",MetaDescription=summary,
                Body=vi?"<p>Nhật Tân — hệ thống lưu trú, café và nhà hàng tại Hà Nội và Sa Pa.</p>":"<p>Nhật Tân — accommodation, café and dining in Hanoi and Sa Pa.</p>"
            },item.Version,actor);
            await contents.Publish(item,item.Version,null,actor);
        }
    }
}
