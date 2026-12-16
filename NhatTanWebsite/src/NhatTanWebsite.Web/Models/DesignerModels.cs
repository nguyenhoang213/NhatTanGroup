using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Models;

public sealed class DesignerSaveModel
{
    public long Version { get; set; }
    public string Title { get; set; } = "";
    public string Slug { get; set; } = "";
    public VisualPageDocument Page { get; set; } = new();
}

public sealed class DesignerApplyModel
{
    public long Version { get; set; }
    public string Fingerprint { get; set; } = "";
}

public sealed class DesignerTemplateModel
{
    public string Name { get; set; } = "";
    public VisualPageDocument Page { get; set; } = new();
}

public sealed record DesignerViewModel(ContentItem Item, string Title, bool CanPublish);
public sealed record DesignerPreviewModel(ContentItem Item, string Title, long Version, string Fingerprint, bool CanPublish);
