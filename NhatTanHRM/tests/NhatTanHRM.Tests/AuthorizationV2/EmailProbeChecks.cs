using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class EmailProbeChecks
{
    public static async Task RunAsync(string[] args)
    {
        var index = Array.IndexOf(args, "--recipient");
        if (!args.Contains("--send") || index < 0 || index + 1 >= args.Length || !MailAddress.TryCreate(args[index + 1], out _))
            throw new ArgumentException("Email probe requires an explicit --send and --recipient address.");
        var options = new ConfigurationBuilder().AddEnvironmentVariables().Build()
            .GetSection("Email:Smtp").Get<PasswordRecoveryMailOptions>() ?? new();
        var sender = new PasswordRecoveryEmailSender(Options.Create(options));
        Console.WriteLine("SMTP configuration complete: " + sender.IsConfigured);
        if (!sender.IsConfigured) { Environment.ExitCode = 2; return; }
        try
        {
            await sender.SendTestAsync(args[index + 1], CancellationToken.None);
            Console.WriteLine("SMTP server accepted the test email. No database or application host was started.");
        }
        catch (Exception error) when (error is SmtpException or OperationCanceledException or ArgumentException)
        {
            var message = error.Message;
            foreach (var secret in new[] { options.Password, options.UserName })
                if (!string.IsNullOrEmpty(secret)) message = message.Replace(secret, "[ẩn]");
            Console.Error.WriteLine("Test email failed: " + message);
            if (error is SmtpException smtp) Console.Error.WriteLine("SMTP status: " + smtp.StatusCode);
            Environment.ExitCode = 3;
        }
    }
}
