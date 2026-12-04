using ClaimStatusTracker.Api.Models;
using ClaimStatusTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Tests;

// The outbox: a status change must create the right notification rows, in the same
// transaction, and the idempotency key must stop duplicates.
// Seed: CLM-1001 email + SMS, CLM-1002 email only, CLM-1003 malformed email and no phone.
public class OutboxTests
{
    private static Task<StatusChangeResult> Change(
        TestDatabase db, string claimNumber, string status, int version, string? reason = null) =>
        db.CreateClaimService().ChangeStatusAsync(claimNumber, status, version, reason, "alice", CancellationToken.None);

    // Notifications created by tests, excluding the one seeded row for CLM-1003.
    private static async Task<List<Notification>> NotificationsFor(TestDatabase db, string claimNumber)
    {
        await using var ctx = db.CreateContext();
        return await ctx.Notifications.AsNoTracking()
            .Where(n => n.Claim!.ClaimNumber == claimNumber)
            .OrderBy(n => n.Id)
            .ToListAsync();
    }

    [Fact]
    public async Task Status_that_does_not_notify_creates_no_outbox_rows()
    {
        using var db = new TestDatabase();

        // Appendix A: Under Assessment does not notify the customer.
        await Change(db, "CLM-1001", "UnderAssessment", 1);

        Assert.Empty(await NotificationsFor(db, "CLM-1001"));
    }

    [Fact]
    public async Task Customer_with_email_and_sms_gets_two_pending_rows()
    {
        using var db = new TestDatabase();
        await Change(db, "CLM-1001", "UnderAssessment", 1);   // version 2, no notification

        await Change(db, "CLM-1001", "Approved", 2);          // version 3, notifies

        var rows = await NotificationsFor(db, "CLM-1001");
        Assert.Equal(2, rows.Count);
        Assert.All(rows, n => Assert.Equal(NotificationStatus.Pending, n.Status));
        Assert.All(rows, n => Assert.Equal("claim-approved", n.TemplateName));
        Assert.Contains(rows, n => n.Channel == NotificationChannel.Email && n.IdempotencyKey == "CLM-1001-v3-Email");
        Assert.Contains(rows, n => n.Channel == NotificationChannel.Sms && n.IdempotencyKey == "CLM-1001-v3-Sms");
    }

    [Fact]
    public async Task Email_only_customer_gets_one_email_row()
    {
        using var db = new TestDatabase();

        await Change(db, "CLM-1002", "Approved", 2);

        var rows = await NotificationsFor(db, "CLM-1002");
        var row = Assert.Single(rows);
        Assert.Equal(NotificationChannel.Email, row.Channel);
        Assert.Equal("marcus.t@example.com", row.Recipient);
    }

    [Fact]
    public async Task Customer_with_no_valid_contact_gets_a_failed_row_immediately()
    {
        using var db = new TestDatabase();
        await Change(db, "CLM-1003", "UnderAssessment", 3);   // version 4, no notification

        var result = await Change(db, "CLM-1003", "Approved", 4);

        Assert.Equal(StatusChangeOutcome.Success, result.Outcome);

        var created = (await NotificationsFor(db, "CLM-1003")).Last();
        Assert.Equal(NotificationChannel.None, created.Channel);
        Assert.Equal(NotificationStatus.Failed, created.Status);
        Assert.Equal(NotificationFailureReason.NoValidContact, created.FailureReason);
        Assert.Equal(0, created.AttemptCount);
        Assert.Equal("CLM-1003-v5-None", created.IdempotencyKey);
    }

    [Fact]
    public async Task Failed_no_contact_row_is_never_sent_to_the_vendor()
    {
        using var db = new TestDatabase();
        await Change(db, "CLM-1003", "UnderAssessment", 3);
        await Change(db, "CLM-1003", "Approved", 4);

        var vendor = new FakeVendorClient();
        var sender = new NotificationSender(db.CreateContext(), vendor, Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificationSender>.Instance);
        await sender.ProcessDueNotificationsAsync(CancellationToken.None);

        Assert.Empty(vendor.Sent);
    }

    [Fact]
    public async Task Rejection_reason_is_carried_in_the_notification_payload()
    {
        using var db = new TestDatabase();

        await Change(db, "CLM-1002", "Rejected", 2, "Policy lapsed");

        var row = Assert.Single(await NotificationsFor(db, "CLM-1002"));
        Assert.Equal("claim-rejected", row.TemplateName);
        Assert.Contains("Policy lapsed", row.PayloadJson);
    }

    [Fact]
    public async Task Refused_change_creates_no_outbox_rows()
    {
        using var db = new TestDatabase();

        // Lodged -> Settled is forbidden, so nothing at all may be written.
        await Change(db, "CLM-1001", "Settled", 1);
        // Rejection without a reason is refused too.
        await Change(db, "CLM-1002", "Rejected", 2, null);

        Assert.Empty(await NotificationsFor(db, "CLM-1001"));
        Assert.Empty(await NotificationsFor(db, "CLM-1002"));
    }

    [Fact]
    public async Task Duplicate_idempotency_key_cannot_be_saved()
    {
        using var db = new TestDatabase();
        await Change(db, "CLM-1002", "Approved", 2);   // creates key CLM-1002-v3-Email

        await using var ctx = db.CreateContext();
        var existing = await ctx.Notifications.AsNoTracking().SingleAsync(n => n.IdempotencyKey == "CLM-1002-v3-Email");

        ctx.Notifications.Add(new Notification
        {
            ClaimId = existing.ClaimId,
            StatusHistoryId = existing.StatusHistoryId,
            Channel = NotificationChannel.Email,
            TemplateName = existing.TemplateName,
            IdempotencyKey = existing.IdempotencyKey,   // same key again
            Status = NotificationStatus.Pending,
            NextAttemptAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync());
    }
}
