using NhatTanHRM.Tests.Shared;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Approvals;

internal static class NotificationCleanupTests
{
    public static async Task RunAsync(string connection)
    {
        await using var fixture = await BusinessFixture.CreateAsync(connection);
        await using var host = await BusinessHost.StartAsync(fixture);
        await using var db = fixture.Db();
        var a = new EmployeeChangeRequest { EmployeeID = fixture.People["owner"] };
        var b = new EmployeeChangeRequest { EmployeeID = fixture.People["outsider"] };
        db.EmployeeChangeRequests.AddRange(a, b);
        db.AuthV2UserOverrides.Add(new() { UserId = "manager", PermissionId = PermissionCatalogV2.Find("PersonalNotifications.View")!.Id,
            Effect = OverrideEffectV2.Deny, ActorUserId = "super", UpdatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new NotificationPublisher(host.App.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<NotificationPublisher>.Instance);
        var publish = typeof(NotificationPublisher).GetMethod("PublishAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
        async Task Run() => await (Task)publish.Invoke(publisher, new object[] { CancellationToken.None })!;
        var checks = 0;
        void Check(string name, bool value) { if (!value) throw new Exception(name); checks++; Console.WriteLine("PASS: " + name); }
        await Run();
        Check("Custom Reviewer role receives V2 management notices", await db.Notifications.CountAsync(n => n.UserId == "second" && n.EventKey.StartsWith("profile:review:")) == 2);
        Check("OwnBranch recipient only receives matching branch", await db.Notifications.AnyAsync(n => n.UserId == "first" && n.EventKey == "profile:review:" + b.RequestID)
            && !await db.Notifications.AnyAsync(n => n.UserId == "first" && n.EventKey == "profile:review:" + a.RequestID));
        Check("Explicit V2 deny overrides Admin role for notices", !await db.Notifications.AnyAsync(n => n.UserId == "manager"));
        Check("Default personal rights do not grant management notices", !await db.Notifications.AnyAsync(n => n.UserId == "owner" && n.EventKey.StartsWith("profile:review:")));
        var count = await db.Notifications.CountAsync();
        await Run();
        Check("Publisher remains idempotent after V2 cleanup", await db.Notifications.CountAsync() == count);
        Console.WriteLine("NOTIFICATION_REGRESSION_PASS=" + checks);
    }
}
