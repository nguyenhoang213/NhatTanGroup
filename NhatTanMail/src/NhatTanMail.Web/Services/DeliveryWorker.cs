using Microsoft.EntityFrameworkCore;
using NhatTanMail.Data;

namespace NhatTanMail.Services;

public sealed class DeliveryWorker(IServiceScopeFactory scopes, MailOptions options, ILogger<DeliveryWorker> logger) : BackgroundService
{
    public static readonly TimeSpan UnconfirmedAfter = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        var nextReconciliation = DateTimeOffset.MinValue;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var now = DateTimeOffset.UtcNow;
                if (now >= nextReconciliation)
                {
                    await ReconcileInterruptedAsync(now, stoppingToken);
                    nextReconciliation = now.AddMinutes(1);
                }
                await ProcessAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Không thể xử lý hàng đợi gửi thư.");
            }
        }
    }

    private async Task ReconcileInterruptedAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MailDb>();
        var threshold = now - UnconfirmedAfter;
        var interrupted = await db.Deliveries.Where(x => x.Status == "Sending" && x.Updated < threshold)
            .OrderBy(x => x.Updated).Take(100).ToListAsync(ct);
        foreach (var job in interrupted)
        {
            job.Status = "Unknown";
            job.Note = "Tiến trình gửi bị gián đoạn. Cần đối soát trước khi gửi lại.";
            job.Updated = now;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.Entry(job).State = EntityState.Detached;
            }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MailDb>();
        var now = DateTimeOffset.UtcNow;
        var job = await db.Deliveries.Where(x => x.Status == "Queued" && x.Due <= now)
            .OrderBy(x => x.Due).FirstOrDefaultAsync(ct);
        if (job is null)
            return;
        job.Status = "Sending";
        job.Updated = now;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return;
        }
        var mail = await db.Mail.Include(x => x.Files).SingleOrDefaultAsync(x => x.Id == job.DraftId &&
            x.OwnerId == job.OwnerId && x.Folder == "outbox", ct);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == job.OwnerId && !x.Disabled, ct);
        if (mail is null || user is null)
        {
            job.Status = "Failed";
            job.Note = "Không còn bản nháp hoặc tài khoản đã bị khóa.";
            await db.SaveChangesAsync(ct);
            return;
        }
        if (options.Demo && await ReachedLimitAsync(db, user.Id, now, ct))
        {
            job.Status = "Failed";
            job.Note = "Tài khoản đã đạt giới hạn gửi.";
            await db.SaveChangesAsync(ct);
            return;
        }
        try
        {
            job.Note = await scope.ServiceProvider.GetRequiredService<IMailDelivery>().SendAsync(user, mail, ct);
            job.Status = "Sent";
            if (options.Demo)
            {
                mail.Folder = "sent";
                mail.Date = DateTimeOffset.UtcNow;
            }
            else
                db.Mail.Remove(mail);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Lần gửi {Job} cần đối soát.", job.Id);
            job.Status = "Unknown";
            job.Note = "Cần đối soát với máy chủ thư trước khi gửi lại.";
        }
        job.Updated = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private static async Task<bool> ReachedLimitAsync(MailDb db, string owner, DateTimeOffset now, CancellationToken ct)
    {
        var rate = await db.Settings.Where(x => x.OwnerId == owner && x.Kind == "smtp" && x.Key == "rate")
            .Select(x => x.Value).SingleOrDefaultAsync(ct);
        var parts = rate?.Split('/');
        if (parts is not { Length: 2 } || !int.TryParse(parts[0], out var limit) || limit <= 0)
            return false;
        var since = parts[1] switch { "d" => now.AddDays(-1), "h" => now.AddHours(-1), _ => now.AddMinutes(-1) };
        return await db.Deliveries.CountAsync(x => x.OwnerId == owner && x.Updated >= since && x.Status == "Sent", ct) >= limit;
    }
}
