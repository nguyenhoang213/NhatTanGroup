namespace NhatTanWebsite.Domain;

// Stored inside the existing draft/published/revision JSON; no database schema change.
public sealed class VisualPageDocument
{
    public int FormatVersion { get; set; } = 1;
    public string ProjectJson { get; set; } = "{}";
    public string Html { get; set; } = "";
    public string Css { get; set; } = "";
    public bool ShowPageHeading { get; set; } = true;
    public bool ShowFeaturedImage { get; set; } = true;
    public bool UseSiteLayout { get; set; } = true;
}

public sealed class GlobalDesignSettings
{
    public string BrandColor { get; set; } = "#b91c1c";
    public string AccentColor { get; set; } = "#c4a574";
    public string TextColor { get; set; } = "#171717";
    public string BackgroundColor { get; set; } = "#f7f5f0";
    public string FontFamily { get; set; } = "Be Vietnam Pro";
    public int ContainerWidth { get; set; } = 1320;
    public int SectionSpacing { get; set; } = 100;
    public int ButtonRadius { get; set; }
    public int[] HeadingSizes { get; set; } = [72, 48, 32, 26, 22, 18];
}
