using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;

namespace NhatTanWebsite.Services;

public sealed class PageModelService(WebsiteDbContext db, ContentService contents)
{
    public async Task<PublicPageModel> Build(string language, string module)
    {
        var menus = await contents.Public("menus", language);
        var header = menus.FirstOrDefault(x => x.Item.Slug == "header");
        var footer = menus.FirstOrDefault(x => x.Item.Slug == "footer");
        var settings = (await contents.Public("settings", language)).FirstOrDefault(x => x.Item.Slug == "group");
        var model = new PublicPageModel
        {
            Language = language, Module = module, Menu = header?.Document.Links ?? [],
            HeaderContent = header, FooterContent = footer,
            Footer = footer?.Document ?? new(),
            Settings = settings?.Document ?? new() { Title = "Nhật Tân Group" },
            SocialLinks = menus.FirstOrDefault(x => x.Item.Slug == "footer-social")?.Document.Links ?? [],
            Media = await db.Media.AsNoTracking().ToDictionaryAsync(x => x.Id)
        };
        foreach (var source in new[] { "sectors", "brands", "news", "jobs" }) model.Collections[source] = await contents.Public(source, language);
        return model;
    }

    public async Task Alternate(PublicPageModel model,ContentItem? item)
    {
        var other=model.Language=="vi"?"en":"vi";
        if(item==null){model.AlternateUrl=model.Module=="home"?$"/{other}":$"/{other}/{model.Module}";return;}
        var pair=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.TranslationKey==item.TranslationKey&&x.Language==other);
        var slug=pair?.PublishAt<=DateTimeOffset.UtcNow&&pair?.ScheduledJson!=null?pair.ScheduledSlug:pair?.Slug;
        model.AlternateUrl=pair!=null&&Catalog.PublicJson(pair,DateTimeOffset.UtcNow)!=null?pair.Module=="home"?$"/{other}":$"/{other}/{pair.Module}/{slug}":null;
    }

    public async Task ApplyLayout(PublicPageModel model)
    {
        model.LayoutContent=(await contents.Public("layouts",model.Language)).FirstOrDefault(x=>x.Item.Slug==model.Module&&x.Document.VisualPage!=null);
    }

    public async Task<PublicPageModel> System(string language,string slug)
    {
        if(!SystemPageLayouts.Supports(slug))throw new ArgumentException("Trang hệ thống không hợp lệ.");
        var model=await Build(language,slug);
        if(slug=="contact")model.Content=(await contents.Public("pages",language)).FirstOrDefault(x=>x.Item.Slug=="lien-he");
        else SystemPageLayouts.Populate(model);
        model.AlternateUrl=$"/{(language=="vi"?"en":"vi")}/{slug}";
        return model;
    }
}
