using ClaimStatusTracker.Api.Data;
using ClaimStatusTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Api.Services;

// Takes Pending notifications from the outbox and sends them. Called by NotificationWorker.
// It does not know about timers or loops; that separation makes it easy to test.
public class NotificationSender
{
    private const int BatchSize = 10;
    private const int MaxAttempts = 5;
    private const double MaxRetryAfterSeconds = 300;
    private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(2);

    private readonly AppDbContext _db;
    private readonly IMessagingVendorClient _vendor;
    private readonly ILogger<NotificationSender> _logger;

    public NotificationSender(AppDbContext db, IMessagingVendorClient vendor, ILogger<NotificationSender> logger)
    {
        _db = db;
        _vendor = vendor;
        _logger = logger;
    }

    public async Task ProcessDueNotificationsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        await RecoverStuckAsync(now, ct);

        // Pending rows whose retry time has arrived, oldest first, a small batch at a time.
        var due = await _db.Notifications
            .Where(n => n.Status == NotificationStatus.Pending && n.NextAttemptAt <= now)
            .OrderBy(n => n.NextAttemptAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        foreach (var notification in due)
        {
            await SendOneAsync(notification, ct);
        }
    }

    // If the app crashed while a row was "Processing", it would stay that way forever.
    // Rows stuck longer than StuckAfter go back to Pending so they are retried.
    private async Task RecoverStuckAsync(DateTime now, CancellationToken ct)
    {
        var cutoff = now - StuckAfter;

        var stuck = await _db.Notifications
            .Where(n => n.Status == NotificationStatus.Processing && n.LastAttemptAt < cutoff)
            .ToListAsync(ct);

        foreach (var n in stuck)
        {
            n.Status = NotificationStatus.Pending;
            n.NextAttemptAt = now;
            n.LastError = "Recovered: the worker stopped during a send attempt.";
        }

        if (stuck.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
            _logger.LogWarning("Recovered {Count} stuck notification(s).", stuck.Count);
        }
    }

    private async Task SendOneAsync(Notification n, CancellationToken ct)
    {
        // Save "Processing" BEFORE calling the vendor. If we crash during the call,
        // the row shows as in-progress and RecoverStuckAsync can find it later.
        n.Status = NotificationStatus.Processing;
        n.AttemptCount += 1;
        n.LastAttemptAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var result = await _vendor.SendAsync(
            new VendorMessage(n.IdempotencyKey, n.Channel.ToString(), n.Recipient ?? string.Empty, n.TemplateName, n.PayloadJson),
            ct);

        var now = DateTime.UtcNow;

        if (result.Succeeded)
        {
            n.Status = NotificationStatus.Sent;
            n.SentAt = now;
            n.VendorMessageId = result.MessageId;
            n.LastError = null;
        }
        else if (result.IsRetryable && n.AttemptCount < MaxAttempts)
        {
            // Try again later instead of right now. If the vendor sent Retry-After, obey it;
            // otherwise use our own exponential backoff.
            n.Status = NotificationStatus.Pending;
            n.NextAttemptAt = now + (result.RetryAfter is { } hint
                ? TimeSpan.FromSeconds(Math.Min(MaxRetryAfterSeconds, hint.TotalSeconds))   // cap a huge vendor hint
                : Backoff(n.AttemptCount));
            n.LastError = result.Error;
        }
        else
        {
            // Either the vendor refused for good, or we ran out of attempts.
            n.Status = NotificationStatus.Failed;
            n.FailureReason = result.IsRetryable
                ? NotificationFailureReason.MaxAttemptsExceeded
                : NotificationFailureReason.VendorRejected;
            n.LastError = result.Error;
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Notification {Id} ({Channel}, attempt {Attempt}) is now {Status}.",
            n.Id, n.Channel, n.AttemptCount, n.Status);
    }

    // Exponential backoff: 5s, 10s, 20s, 40s, ... capped at 5 minutes.
    private static TimeSpan Backoff(int attemptCount) =>
        TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, attemptCount - 1)));
}
