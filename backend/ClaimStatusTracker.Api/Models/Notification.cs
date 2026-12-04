namespace ClaimStatusTracker.Api.Models;

// One outbox row: one message to one customer on one channel.
// This is the "Notifications" table. Written in the same transaction as the status change,
// and read later by NotificationSender, which sends it to the vendor.
public class Notification
{
    public int Id { get; set; }

    public int ClaimId { get; set; }
    public Claim? Claim { get; set; }

    public int StatusHistoryId { get; set; }          // which status change caused this message
    public ClaimStatusHistory? StatusHistory { get; set; }

    public NotificationChannel Channel { get; set; }
    public string? Recipient { get; set; }            // email or phone, copied at creation. Never logged.
    public string TemplateName { get; set; } = string.Empty;   // e.g. "claim-rejected"
    public string PayloadJson { get; set; } = "{}";            // template data as JSON text

    // Stable key, created once when the row is inserted, e.g. "CLM-1001-v2-Email".
    // Reused on every retry, so the vendor can recognise a repeat and not send twice.
    public string IdempotencyKey { get; set; } = string.Empty;

    public NotificationStatus Status { get; set; }
    public int AttemptCount { get; set; }
    public DateTime NextAttemptAt { get; set; }       // the worker only picks rows whose time has passed
    public DateTime? LastAttemptAt { get; set; }
    public string? LastError { get; set; }            // readable text for the adjuster
    public NotificationFailureReason? FailureReason { get; set; }
    public string? VendorMessageId { get; set; }      // returned by the vendor on success
    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
