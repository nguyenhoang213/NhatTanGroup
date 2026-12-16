using System.Diagnostics;
using System.Reflection;

namespace NhatTanHRM.Tests;

internal static class Program
{
    private sealed record TestSuite(string Name, Func<string[], Task> Run, string? Requirement = null);
    private static readonly TestSuite[] Suites =
    [
        new("authorization", AuthorizationV2.Suite.RunAsync),
        new("attendance", Attendance.Suite.RunAsync),
        new("biometric", Biometric.Suite.RunAsync),
        new("payroll", Payroll.Suite.RunAsync),
        new("scheduling", Scheduling.Suite.RunAsync),
        new("workspace", Workspace.Suite.RunAsync),
        new("notifications", WorkRequestNotification.Suite.RunAsync),
        new("startup", F5Startup.Suite.RunAsync),
        new("login", Login.Suite.RunAsync),
        new("history", IsupHistory.Suite.RunAsync),
        new("address", AdministrativeAddress.Suite.RunAsync),
        new("relatives", EmployeeRelative.Suite.RunAsync),
        new("http", _ => AuthorizationV2.Suite.RunAsync(["--system-http-checks"])),
        new("schedule-http", _ => AuthorizationV2.Suite.RunAsync(["--schedule-modal-http-checks"])),
        new("approval", Approvals.Suite.RunAsync, "Existing isolated SQL fixture; explicit invocation only"),
        new("work-acceptance", WorkAcceptance.Suite.RunAsync, "Existing isolated SQL/browser fixture; explicit invocation only"),
        new("linux", Linux.Suite.RunAsync, "Linux, native SDK and isolated OS fixtures; explicit invocation only"),
        new("portable-keys", PortableKeys.Suite.RunAsync, "Windows synthetic DPAPI transfer fixture; supply a new output directory")
    ];

    public static async Task<int> Main(string[] args)
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (root != null && !File.Exists(Path.Combine(root.FullName, "NhatTanHRM.slnx"))) root = root.Parent;
        if (root != null) Directory.SetCurrentDirectory(root.FullName);
        if (args is ["--list"] or ["--help"])
        {
            Console.WriteLine("dotnet run --project tests/NhatTanHRM.Tests -- [--all | --suite NAME [original suite arguments] | --list]");
            foreach (var suite in Suites) Console.WriteLine($"{suite.Name}: {suite.Requirement ?? "offline / RAM, included in --all"}");
            return 0;
        }
        if (args.Length >= 2 && args[0] == "--suite")
        {
            var suite = Suites.SingleOrDefault(s => s.Name == args[1]);
            if (suite == null) { Console.Error.WriteLine("Unknown suite: " + args[1]); return 2; }
            await suite.Run(args[2..]);
            return Environment.ExitCode;
        }
        if (args.Length != 0 && args is not ["--all"])
        {
            Console.Error.WriteLine("Use --suite NAME before the original suite arguments; see --list.");
            return 2;
        }
        Directory.CreateDirectory("artifacts");
        // Preserve each former executable's static state, environment and fixture lifetime.
        var failed = new List<string>();
        foreach (var suite in Suites)
        {
            if (suite.Requirement != null) { Console.WriteLine($"SKIP {suite.Name}: {suite.Requirement}"); continue; }
            using var child = Process.Start(CreateProcess(suite.Name)) ?? throw new InvalidOperationException("Could not start " + suite.Name);
            await child.WaitForExitAsync();
            Console.WriteLine($"SUITE {suite.Name}: {(child.ExitCode == 0 ? "PASS" : "FAIL (" + child.ExitCode + ")")}");
            if (child.ExitCode != 0) failed.Add(suite.Name);
        }
        Console.WriteLine($"RESULT: {Suites.Count(s => s.Requirement == null) - failed.Count} passed, {failed.Count} failed, {Suites.Count(s => s.Requirement != null)} require explicit fixtures.");
        return failed.Count == 0 ? 0 : 1;
    }

    internal static ProcessStartInfo CreateProcess(string suite)
    {
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Process path unavailable.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add("--suite");
        start.ArgumentList.Add(suite);
        return start;
    }
}
