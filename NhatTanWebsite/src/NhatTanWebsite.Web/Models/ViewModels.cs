using System.ComponentModel.DataAnnotations;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;
namespace NhatTanWebsite.Models;

public sealed class EditContentModel
{
    public Guid Id { get; set; }
    public string Module { get; set; } = "pages";
    public string Language { get; set; } = "vi";
    public Guid TranslationKey { get; set; }
    public string Slug { get; set; } = "";
    public long Version { get; set; }
    public ContentDocument Document { get; set; } = new();
    public string SectionsJson { get; set; } = "[]";
    public string LinksJson { get; set; } = "[]";
    public string GalleryIds { get; set; } = "";
    public List<MediaAsset> Media { get; set; } = [];
    public List<ContentRevision> Revisions { get; set; } = [];
    public List<ContentItem> RelatedContents { get; set; } = [];
    public bool HasTranslation { get; set; }
}
public sealed class LoginModel
{
    [Required(ErrorMessage="Vui lòng nhập tài khoản hoặc email.")] public string Email { get; set; } = "";
    [Required(ErrorMessage="Vui lòng nhập mật khẩu."), DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
public sealed class PublicPageModel
{
    public string Language { get; set; } = "vi";
    public string Module { get; set; } = "home";
    public PublicContent? Content { get; set; }
    public List<PublicContent> Items { get; set; } = [];
    public Dictionary<string, List<PublicContent>> Collections { get; set; } = [];
    public Dictionary<Guid, MediaAsset> Media { get; set; } = [];
    public List<NavigationItem> Menu { get; set; } = [];
    public ContentDocument Settings { get; set; } = new() { Title="Nhật Tân Group" };
    public ContentDocument Footer { get; set; } = new();
    public PublicContent? HeaderContent { get; set; }
    public PublicContent? FooterContent { get; set; }
    public PublicContent? LayoutContent { get; set; }
    public SubmissionModel? Submission { get; set; }
    public bool IsolatedDesign { get; set; }
    public bool DesignerCanvas { get; set; }
    public bool SandboxPreview { get; set; }
    public bool PreviewCurrent { get; set; }
    public HashSet<Guid> DraftVisualIds { get; set; } = [];
    public List<NavigationItem> SocialLinks { get; set; } = [];
    public string? AlternateUrl { get; set; }
    public string Search { get; set; } = "";
    public string Category { get; set; } = "";
    public string Location { get; set; } = "";
    public string Department { get; set; } = "";
    public Guid? Sector { get; set; }
    public Guid? Brand { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
    public bool Preview { get; set; }
}
public sealed class SubmissionModel
{
    [Required(ErrorMessage="Vui lòng nhập họ tên."), StringLength(150)] public string Name { get; set; } = "";
    [Required(ErrorMessage="Vui lòng nhập email."), EmailAddress(ErrorMessage="Email không hợp lệ."), StringLength(250)] public string Email { get; set; } = "";
    [StringLength(30)] public string Phone { get; set; } = "";
    [Required(ErrorMessage="Vui lòng nhập nội dung."), StringLength(5000)] public string Message { get; set; } = "";
    public string? Website { get; set; }
    public bool Consent { get; set; }
    public IFormFile? Cv { get; set; }
}
