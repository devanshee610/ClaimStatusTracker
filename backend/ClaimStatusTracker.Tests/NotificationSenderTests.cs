using ClaimStatusTracker.Api.Models;
using ClaimStatusTracker.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClaimStatusTracker.Tests;

// The worker's logic: Pending -> Processing -> Sent / retry / Failed.
// A FakeVendorClient plays the vendor, so no HTTP and no timers are involved.
public class NotificationSenderTests
{
    // Creates one Pending Email notification for CLM-1002 (Under Assessment -> Approved).
    private static async Task<int> CreatePendingNotification(TestDatabase db)
    {
        await db.CreateClaimService().ChangeStatusAsync("CLM-1002", "Approved", 2, null, "alice", CancellationToken.None);
        await using var ctx = db.CreateContext();
        return (await ctx.Notifications.AsNoTracking().SingleAsync(n => n.IdempotencyKey == "CLM-1002-v3-Email")).Id;
    }

    private static NotificationSender NewSender(TestDatabase db, FakeVendorClient vendor) =>
        new(db.CreateContext(), vendor, NullLogger<NotificationSender>.Instance);

    private static async Task<Notification> Load(TestDatabase db, int id)
    {
        await using var ctx = db.CreateContext();
        return await ctx.Notifications.AsNoTracking().SingleAsync(n => n.Id == id);
    }

    // Moves a row's "try again at" time (and optionally attempt count) so a test does not have to wait.
    private static async Task Edit(TestDatabase db, int id, Action<Notification> change)
    {
        await using var ctx = db.CreateContext();
        var n = await ctx.Notifications.SingleAsync(x => x.Id == id);
        change(n);
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task Accepted_message_becomes_Sent_with_the_vendor_message_id()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Accepted("msg-123"));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(NotificationStatus.Sent, n.Status);
        Assert.Equal("msg-123", n.VendorMessageId);
        Assert.NotNull(n.SentAt);
        Assert.Equal(1, n.AttemptCount);
        Assert.Null(n.LastError);
    }

    [Fact]
    public async Task Vendor_receives_the_stored_idempotency_key_and_recipient()
    {
        using var db = new TestDatabase();
        await CreatePendingNotification(db);
        var vendor = new FakeVendorClient();

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var sent = Assert.Single(vendor.Sent);
        Assert.Equal("CLM-1002-v3-Email", sent.IdempotencyKey);
        Assert.Equal("marcus.t@example.com", sent.Recipient);
        Assert.Equal("claim-approved", sent.TemplateName);
    }

    [Fact]
    public async Task Retryable_failure_goes_back_to_Pending_with_a_later_attempt_time()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Retryable("Vendor unavailable (503)"));

        var before = DateTime.UtcNow;
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(NotificationStatus.Pending, n.Status);
        Assert.Equal(1, n.AttemptCount);
        Assert.Equal("Vendor unavailable (503)", n.LastError);
        Assert.True(n.NextAttemptAt >= before.AddSeconds(4), "first backoff should be about 5 seconds");
    }

    [Fact]
    public async Task Not_yet_due_retry_is_not_sent_again()
    {
        using var db = new TestDatabase();
        await CreatePendingNotification(db);
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Retryable("503"));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);   // attempt 1 fails
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);   // 5 seconds have not passed

        Assert.Single(vendor.Sent);
    }

    [Fact]
    public async Task Retry_after_the_wait_can_succeed_and_reuses_the_same_idempotency_key()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient()
            .Returns(VendorSendResult.Retryable("429 rate limited"))
            .Returns(VendorSendResult.Accepted("msg-9"));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);
        await Edit(db, id, n => n.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1));   // pretend the wait is over
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(NotificationStatus.Sent, n.Status);
        Assert.Equal(2, n.AttemptCount);
        Assert.Equal(2, vendor.Sent.Count);
        Assert.Equal(vendor.Sent[0].IdempotencyKey, vendor.Sent[1].IdempotencyKey);   // the key that makes retries safe
    }

    [Fact]
    public async Task Vendor_Retry_After_hint_sets_the_wait_instead_of_our_backoff()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Retryable("429", TimeSpan.FromSeconds(42)));

        var before = DateTime.UtcNow;
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(NotificationStatus.Pending, n.Status);
        // Our first backoff would be 5 seconds; the vendor asked for 42.
        Assert.True(n.NextAttemptAt >= before.AddSeconds(41), "should wait the Retry-After time");
        Assert.True(n.NextAttemptAt <= DateTime.UtcNow.AddSeconds(43));
    }

    [Fact]
    public async Task Huge_Retry_After_hint_is_capped_at_five_minutes()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Retryable("429", TimeSpan.FromHours(10)));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.True(n.NextAttemptAt <= DateTime.UtcNow.AddSeconds(301));
    }

    [Fact]
    public async Task Backoff_grows_with_each_attempt()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient()
            .Returns(VendorSendResult.Retryable("503"))
            .Returns(VendorSendResult.Retryable("503"));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);
        var firstWait = (await Load(db, id)).NextAttemptAt - DateTime.UtcNow;

        await Edit(db, id, n => n.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1));
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);
        var secondWait = (await Load(db, id)).NextAttemptAt - DateTime.UtcNow;

        Assert.True(secondWait > firstWait, $"second wait {secondWait} should be longer than first {firstWait}");
    }

    [Fact]
    public async Task Fifth_retryable_failure_marks_the_row_Failed_MaxAttemptsExceeded()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        await Edit(db, id, n => n.AttemptCount = 4);   // four attempts already used
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Retryable("503"));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(5, n.AttemptCount);
        Assert.Equal(NotificationStatus.Failed, n.Status);
        Assert.Equal(NotificationFailureReason.MaxAttemptsExceeded, n.FailureReason);
    }

    [Fact]
    public async Task Permanent_vendor_rejection_fails_at_once_without_retrying()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        var vendor = new FakeVendorClient().Returns(VendorSendResult.Rejected("Vendor rejected the request (400)"));

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(NotificationStatus.Failed, n.Status);
        Assert.Equal(NotificationFailureReason.VendorRejected, n.FailureReason);
        Assert.Equal(1, n.AttemptCount);
    }

    [Fact]
    public async Task Sent_row_is_never_sent_twice()
    {
        using var db = new TestDatabase();
        await CreatePendingNotification(db);
        var vendor = new FakeVendorClient();

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);
        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        Assert.Single(vendor.Sent);
    }

    [Fact]
    public async Task Row_stuck_in_Processing_is_recovered_and_sent()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        // Simulate a crash: the worker saved "Processing" ten minutes ago and never finished.
        await Edit(db, id, n =>
        {
            n.Status = NotificationStatus.Processing;
            n.AttemptCount = 1;
            n.LastAttemptAt = DateTime.UtcNow.AddMinutes(-10);
        });
        var vendor = new FakeVendorClient();

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        var n = await Load(db, id);
        Assert.Equal(NotificationStatus.Sent, n.Status);
        Assert.Equal(2, n.AttemptCount);
    }

    [Fact]
    public async Task Recently_started_Processing_row_is_left_alone()
    {
        using var db = new TestDatabase();
        var id = await CreatePendingNotification(db);
        await Edit(db, id, n =>
        {
            n.Status = NotificationStatus.Processing;
            n.LastAttemptAt = DateTime.UtcNow;   // another worker may still be sending it
        });
        var vendor = new FakeVendorClient();

        await NewSender(db, vendor).ProcessDueNotificationsAsync(CancellationToken.None);

        Assert.Empty(vendor.Sent);
        Assert.Equal(NotificationStatus.Processing, (await Load(db, id)).Status);
    }
}
