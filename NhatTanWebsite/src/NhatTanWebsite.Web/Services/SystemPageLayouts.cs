using NhatTanWebsite.Models;

namespace NhatTanWebsite.Services;

public static class SystemPageLayouts
{
    public static readonly Dictionary<string,(string Vi,string En)> Pages=new()
    {
        ["sectors"]=("Trang lĩnh vực","Hospitality listing"),["brands"]=("Trang hệ thống cơ sở","Property listing"),
        ["news"]=("Trang tin tức","Journal listing"),["jobs"]=("Trang tuyển dụng","Career listing"),["contact"]=("Trang liên hệ","Contact page")
    };
    public static bool Supports(string slug)=>Pages.ContainsKey(slug);
    public static string Title(string slug,string language)=>language=="vi"?Pages[slug].Vi:Pages[slug].En;
    public static string Url(string language,string slug)=>$"/{language}/{slug}";
    public static void Populate(PublicPageModel model,string q="",string category="",string location="",string department="",Guid? sector=null,Guid? brand=null,int page=1)
    {
        if(model.Module=="contact")return;
        IEnumerable<PublicContent> query=model.Collections[model.Module];
        if(model.Module=="news")query=query.OrderByDescending(x=>x.Document.Featured).ThenByDescending(x=>x.Item.UpdatedAt);
        if(!string.IsNullOrWhiteSpace(q))query=query.Where(x=>x.Document.Title.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Document.Summary.Contains(q,StringComparison.OrdinalIgnoreCase));
        if(category.Length>0)query=query.Where(x=>x.Document.Category==category);
        if(location.Length>0)query=query.Where(x=>x.Document.Location==location);
        if(department.Length>0)query=query.Where(x=>x.Document.Department==department);
        if(sector.HasValue)query=query.Where(x=>x.Document.SectorId==sector);
        if(brand.HasValue)query=query.Where(x=>x.Document.BrandId==brand);
        if(model.Module=="jobs")query=query.Where(x=>!x.Document.ClosingAt.HasValue||x.Document.ClosingAt>DateTimeOffset.UtcNow);
        var rows=query.ToList();model.TotalItems=rows.Count;model.TotalPages=(int)Math.Ceiling(rows.Count/9d);model.Page=Math.Clamp(page,1,Math.Max(1,model.TotalPages));
        model.Items=rows.Skip((model.Page-1)*9).Take(9).ToList();
        model.Search=q;model.Category=category;model.Location=location;model.Department=department;model.Sector=sector;model.Brand=brand;
    }
}
