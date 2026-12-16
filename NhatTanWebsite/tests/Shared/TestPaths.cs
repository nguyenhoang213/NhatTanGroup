namespace NhatTanWebsite.Tests;

internal static class TestPaths
{
    public static string WorkspaceRoot
    {
        get
        {
            for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder != null; folder = folder.Parent)
                if (File.Exists(Path.Combine(folder.FullName, "NhatTanWebsite.slnx"))) return folder.FullName;
            throw new InvalidOperationException("Run tests from the NhatTanWebsite workspace.");
        }
    }
    public static string WebRoot => Path.Combine(WorkspaceRoot, "src", "NhatTanWebsite.Web");
    public static string WebAssembly => Environment.GetEnvironmentVariable("WEBSITE_TEST_ASSEMBLY")
        ?? Path.Combine(WebRoot, "bin", "Release", "net10.0", "NhatTanWebsite.dll");
}
