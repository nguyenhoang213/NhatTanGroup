using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace NhatTanWebsite.Domain;

public sealed class ContentDocument
{
    [Required(ErrorMessage="Vui lòng nhập tiêu đề."), StringLength(180,ErrorMessage="Tiêu đề tối đa 180 ký tự.")] public string Title { get; set; } = "";
    [StringLength(600,ErrorMessage="Mô tả ngắn tối đa 600 ký tự.")] public string Summary { get; set; } = "";
    public string Body { get; set; } = "";
    public Guid? ImageId { get; set; }
    public string Category { get; set; } = "";
    public string Location { get; set; } = "";
    public string Department { get; set; } = "";
    public Guid? SectorId { get; set; }
    public Guid? BrandId { get; set; }
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Website { get; set; } = "";
    public string BookingUrl { get; set; } = "";
    public string MapQuery { get; set; } = "";
    public string Amenities { get; set; } = "";
    public bool Featured { get; set; }
    public DateTimeOffset? ClosingAt { get; set; }
    public string MetaTitle { get; set; } = "";
    public string MetaDescription { get; set; } = "";
    public string AnalyticsId { get; set; } = "";
    public string SearchConsoleCode { get; set; } = "";
    public List<Guid> Gallery { get; set; } = [];
    public List<Section> Sections { get; set; } = [];
    public List<NavigationItem> Links { get; set; } = [];
    public VisualPageDocument? VisualPage { get; set; }
    public GlobalDesignSettings? GlobalDesign { get; set; }
    public static ContentDocument Parse(string json) => JsonSerializer.Deserialize<ContentDocument>(json) ?? new();
    public string ToJson() => JsonSerializer.Serialize(this);
}
public sealed class NavigationItem
{
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
    public List<NavigationItem> Children { get; set; } = [];
}
public sealed class Section
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Type { get; set; } = "text";
    public bool Visible { get; set; } = true;
    public string Title { get; set; } = "";
    public string Eyebrow { get; set; } = "";
    public string Body { get; set; } = "";
    public Guid? ImageId { get; set; }
    public List<Guid> Images { get; set; } = [];
    public string Background { get; set; } = "cream";
    public string Align { get; set; } = "left";
    public string Spacing { get; set; } = "normal";
    public string Layout { get; set; } = "standard";
    public string ButtonText { get; set; } = "";
    public string ButtonUrl { get; set; } = "";
    public string VideoUrl { get; set; } = "";
    public string MapQuery { get; set; } = "";
    public List<SectionEntry> Entries { get; set; } = [];
}
public sealed class SectionEntry
{
    public string Value { get; set; } = "";
    public string Label { get; set; } = "";
    public string Text { get; set; } = "";
}
public static class Catalog
{
    public static readonly Dictionary<string, string> Modules = new()
    {
        ["home"]="Trang chủ", ["pages"]="Trang nội dung", ["sectors"]="Lĩnh vực hoạt động",
        ["brands"]="Thương hiệu thành viên", ["news"]="Tin tức", ["jobs"]="Tuyển dụng",
        ["menus"]="Menu và Footer", ["layouts"]="Thiết kế các trang", ["settings"]="Cài đặt website", ["templates"]="Mẫu bố cục"
    };
    public static readonly Dictionary<string, string> SectionTypes = new()
    {
        ["hero"]="Hero Banner", ["text"]="Văn bản", ["image"]="Hình ảnh", ["split"]="Văn bản và hình ảnh",
        ["video"]="Video", ["stats"]="Số liệu thống kê", ["sectors"]="Danh sách lĩnh vực", ["brands"]="Danh sách thương hiệu",
        ["gallery"]="Bộ sưu tập", ["timeline"]="Timeline", ["news"]="Tin tức", ["jobs"]="Tuyển dụng",
        ["cta"]="Call To Action", ["map"]="Bản đồ", ["spacer"]="Khoảng cách"
    };
    public static readonly string[] Operations = ["view", "create", "edit", "delete", "publish"];
    public static readonly string[] ExtraModules = ["media", "contacts", "applications", "users", "audit", "redirects", "languages"];
    public static bool Language(string value) => value is "vi" or "en";
    public static string? PublicJson(ContentItem item, DateTimeOffset now) => item.PublishAt <= now && item.ScheduledJson != null ? item.ScheduledJson : item.PublishedJson;
}
