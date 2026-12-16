using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Services;

public static class Initializer
{
    public static async Task Run(IServiceProvider services, IConfiguration config, bool testing)
    {
        var db = services.GetRequiredService<WebsiteDbContext>();
        if (testing) await db.Database.EnsureCreatedAsync();
        else if ((await db.Database.GetPendingMigrationsAsync()).Any()) throw new InvalidOperationException("Áp migration WEBSITE_DB bằng lệnh EF riêng trước khi initialize.");
        var email = config["Bootstrap:Email"] ?? throw new InvalidOperationException("Thiếu Bootstrap:Email.");
        var password = config["Bootstrap:Password"] ?? throw new InvalidOperationException("Thiếu Bootstrap:Password.");
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var name in new[] { "SuperAdmin", "Admin", "Editor" })
            if (!await roles.RoleExistsAsync(name)) Check(await roles.CreateAsync(new(name)));
        var users = services.GetRequiredService<UserManager<WebsiteUser>>();
        var user = await users.FindByEmailAsync(email);
        if (user == null)
        {
            user = new() { Email = email, UserName = email, EmailConfirmed = true };
            Check(await users.CreateAsync(user, password));
            Check(await users.AddToRoleAsync(user, "SuperAdmin"));
        }
        // Explicit initialization creates editable drafts only; no fictional public corporate content.
        if (!await db.Contents.AnyAsync())
        {
            var translationKeys=new Dictionary<string,Guid>();
            Guid Key(string value){if(!translationKeys.TryGetValue(value,out var key)){key=Guid.NewGuid();translationKeys[value]=key;}return key;}
            foreach (var lang in new[] { "vi", "en" })
            {
                var home = new ContentDocument { Title = lang == "vi" ? "Nhật Tân Group" : "Nhat Tan Group", Sections = [
                    new() { Type = "hero", Title = lang == "vi" ? "Kiến tạo giá trị – Nâng tầm trải nghiệm" : "Creating value. Elevating experiences.", Eyebrow = "NHẬT TÂN GROUP", Body = "<p>[Nội dung giới thiệu chính thức đang chờ cập nhật]</p>", ButtonText = lang == "vi" ? "Khám phá Group" : "Discover the Group", ButtonUrl = $"/{lang}/pages/gioi-thieu", Background = "dark" },
                    new() { Type = "split", Title = "Hành trình kiến tạo giá trị", Body = "<p>[Chờ nội dung được Group phê duyệt]</p>", ButtonText = "Tìm hiểu thêm", ButtonUrl = $"/{lang}/pages/gioi-thieu" },
                    new() { Type = "stats", Title = "Nhật Tân qua những con số", Entries = [new() { Value="9", Label="Khách sạn" }, new() { Value="2", Label="Cơ sở ẩm thực" }, new() { Value="11", Label="Cơ sở kinh doanh" }] },
                    new() { Type = "sectors", Title = "Lĩnh vực hoạt động", Background = "white" },
                    new() { Type = "brands", Title = "Dấu ấn thương hiệu" },
                    new() { Type = "news", Title = "Tin tức & hoạt động", Background = "white" },
                    new() { Type = "cta", Title = "Cùng chúng tôi phát triển", ButtonText="Cơ hội nghề nghiệp", ButtonUrl=$"/{lang}/jobs", Background="red" }
                ]};
                db.Contents.Add(new() { Module="home", Language=lang, Slug="home", TranslationKey=Guid.Parse("7ad895e5-d098-4243-aa39-320af5041898"), DraftJson=home.ToJson() });
                foreach (var (slug, title) in new[] { ("gioi-thieu", "Giới thiệu"), ("lien-he", "Liên hệ"), ("chinh-sach-bao-mat", "Chính sách bảo mật") })
                    db.Contents.Add(new() { Module="pages", Language=lang, Slug=slug, TranslationKey=Key("pages/"+slug), DraftJson=new ContentDocument { Title=Ui.T(lang,title), Body="<p>[Chờ cập nhật nội dung chính thức trong CMS]</p>", Sections=slug=="gioi-thieu" ? [
                        new(){Type="text",Title="Tổng quan Group",Body="<p>[Chờ nội dung tổng quan được phê duyệt]</p>"},
                        new(){Type="timeline",Title="Lịch sử hình thành và phát triển",Entries=[new(){Value="[Năm]",Label="[Cột mốc chính thức]",Text="[Chờ thông tin được phê duyệt]"}]},
                        new(){Type="text",Title="Tầm nhìn & sứ mệnh",Body="<p>[Chờ tuyên bố chính thức]</p>"},
                        new(){Type="text",Title="Giá trị cốt lõi",Body="<p>[Chờ giá trị được Group xác nhận]</p>"},
                        new(){Type="split",Title="Ban lãnh đạo",Body="<p>[Chờ hồ sơ và hình ảnh được phép công bố]</p>"},
                        new(){Type="gallery",Title="Thành tựu & hình ảnh hoạt động",Body="<p>[Chờ dữ liệu và hình ảnh chính thức]</p>"}
                    ] : [] }.ToJson() });
                foreach (var title in new[] { "Khách sạn", "Nhà hàng", "Cafe" })
                    db.Contents.Add(new() { Module="sectors", Language=lang, Slug=ContentService.Slug(title), TranslationKey=Key("sectors/"+title), DraftJson=new ContentDocument { Title=Ui.T(lang,title), Summary="[Chờ nội dung và hình ảnh chính thức]" }.ToJson() });
                db.Contents.Add(new() { Module="menus", Language=lang, Slug="header", TranslationKey=Key("menus/header"), DraftJson=new ContentDocument { Title="Menu chính", Links = [
                    new() { Label=lang=="vi"?"Trang chủ":"Home", Url=$"/{lang}" }, new() { Label=Ui.T(lang,"Giới thiệu"), Url=$"/{lang}/pages/gioi-thieu" },
                    new() { Label=Ui.T(lang,"Lĩnh vực hoạt động"), Url=$"/{lang}/sectors" }, new() { Label=Ui.T(lang,"Thương hiệu"), Url=$"/{lang}/brands" },
                    new() { Label=Ui.T(lang,"Tin tức"), Url=$"/{lang}/news" }, new() { Label=Ui.T(lang,"Tuyển dụng"), Url=$"/{lang}/jobs" }, new() { Label=Ui.T(lang,"Liên hệ"), Url=$"/{lang}/contact" }
                ] }.ToJson() });
                db.Contents.Add(new() { Module="settings", Language=lang, Slug="group", TranslationKey=Key("settings/group"), DraftJson=new ContentDocument { Title="Nhật Tân Group", Summary="[Chờ giới thiệu chính thức]", Address="[Chờ địa chỉ chính thức]" }.ToJson() });
                db.Contents.Add(new(){Module="menus",Language=lang,Slug="footer",TranslationKey=Key("menus/footer"),DraftJson=new ContentDocument{Title="Liên kết Footer",Links=[new(){Label=lang=="vi"?"Giới thiệu":"About us",Url=$"/{lang}/pages/gioi-thieu"},new(){Label=lang=="vi"?"Tin tức":"News",Url=$"/{lang}/news"},new(){Label=lang=="vi"?"Tuyển dụng":"Careers",Url=$"/{lang}/jobs"},new(){Label=lang=="vi"?"Liên hệ":"Contact",Url=$"/{lang}/contact"}]}.ToJson()});
                db.Contents.Add(new(){Module="menus",Language=lang,Slug="footer-social",TranslationKey=Key("menus/footer-social"),DraftJson=new ContentDocument{Title="Mạng xã hội Footer"}.ToJson()});
            }
            foreach(var entry in db.ChangeTracker.Entries<ContentItem>().ToList())
            {
                entry.Entity.DraftSlug=entry.Entity.Slug;
                db.Revisions.Add(new(){ContentItemId=entry.Entity.Id,Json=entry.Entity.DraftJson,Slug=entry.Entity.Slug,Actor="Bootstrap"});
            }
            await db.SaveChangesAsync();
        }
    }
    private static void Check(IdentityResult result) { if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description))); }
}
