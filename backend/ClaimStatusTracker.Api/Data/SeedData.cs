using ClaimStatusTracker.Api.Models;

namespace ClaimStatusTracker.Api.Data;

// The three seed claims from Appendix B, plus the history each one would really have.
//
// EF Core's HasData() needs FIXED values: every Id and every date is written out by hand.
// If we used DateTime.UtcNow, each migration would see "different" data and try to change it.
// HasData also cannot use navigation properties, so we set the foreign keys (ClaimId,
// StatusHistoryId) directly.
//
// Rule that keeps the seed consistent: a claim's Version equals the number of history rows
// it has. Lodged = v1, each change adds 1. So a stale-version test against a seed claim behaves
// exactly like it would against a claim that went through the UI.
public static class SeedData
{
    private static DateTime Utc(int day, int hour, int minute) =>
        new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);

    public static Claim[] Claims() => new[]
    {
        // CLM-1001: Priya, email AND SMS opt-in, just lodged. The happy-path demo claim.
        new Claim
        {
            Id = 1, ClaimNumber = "CLM-1001", CustomerName = "Priya N.",
            Email = "priya.n@example.com", Phone = "+61400000001",
            EmailOptIn = true, SmsOptIn = true,
            Status = ClaimStatus.Lodged, Version = 1,
            CreatedAt = Utc(1, 9, 0), UpdatedAt = Utc(1, 9, 0), UpdatedBy = "system"
        },

        // CLM-1002: Marcus, EMAIL ONLY, under assessment. The concurrency demo claim:
        // two adjusters open it, both try to change it.
        new Claim
        {
            Id = 2, ClaimNumber = "CLM-1002", CustomerName = "Marcus T.",
            Email = "marcus.t@example.com", Phone = null,
            EmailOptIn = true, SmsOptIn = false,
            Status = ClaimStatus.UnderAssessment, Version = 2,
            CreatedAt = Utc(1, 9, 30), UpdatedAt = Utc(2, 10, 0), UpdatedBy = "adj.sarah"
        },

        // CLM-1003: Elena, awaiting documents, NO VALID CONTACT.
        // She opted in to email, but "elena.r@" is not a valid address, and she has no phone.
        new Claim
        {
            Id = 3, ClaimNumber = "CLM-1003", CustomerName = "Elena R.",
            Email = "elena.r@", Phone = null,
            EmailOptIn = true, SmsOptIn = false,
            Status = ClaimStatus.AwaitingDocuments, Version = 3,
            CreatedAt = Utc(1, 10, 0), UpdatedAt = Utc(2, 14, 0), UpdatedBy = "adj.raj"
        }
    };

    public static ClaimStatusHistory[] StatusHistories() => new[]
    {
        // CLM-1001: only the starting record (FromStatus is null because there was no earlier status).
        new ClaimStatusHistory { Id = 1, ClaimId = 1, FromStatus = null, ToStatus = ClaimStatus.Lodged,
            ChangedBy = "system", ChangedAt = Utc(1, 9, 0), Reason = null, ClaimVersion = 1 },

        // CLM-1002: Lodged, then picked up by an adjuster.
        new ClaimStatusHistory { Id = 2, ClaimId = 2, FromStatus = null, ToStatus = ClaimStatus.Lodged,
            ChangedBy = "system", ChangedAt = Utc(1, 9, 30), Reason = null, ClaimVersion = 1 },
        new ClaimStatusHistory { Id = 3, ClaimId = 2, FromStatus = ClaimStatus.Lodged, ToStatus = ClaimStatus.UnderAssessment,
            ChangedBy = "adj.sarah", ChangedAt = Utc(2, 10, 0), Reason = null, ClaimVersion = 2 },

        // CLM-1003: Lodged, assessed, then documents requested.
        new ClaimStatusHistory { Id = 4, ClaimId = 3, FromStatus = null, ToStatus = ClaimStatus.Lodged,
            ChangedBy = "system", ChangedAt = Utc(1, 10, 0), Reason = null, ClaimVersion = 1 },
        new ClaimStatusHistory { Id = 5, ClaimId = 3, FromStatus = ClaimStatus.Lodged, ToStatus = ClaimStatus.UnderAssessment,
            ChangedBy = "adj.raj", ChangedAt = Utc(2, 9, 0), Reason = null, ClaimVersion = 2 },
        new ClaimStatusHistory { Id = 6, ClaimId = 3, FromStatus = ClaimStatus.UnderAssessment, ToStatus = ClaimStatus.AwaitingDocuments,
            ChangedBy = "adj.raj", ChangedAt = Utc(2, 14, 0),
            Reason = "Please send photos of the damage and a repair estimate.", ClaimVersion = 3 }
    };

    // Only CLM-1003 has a notification. Entering Awaiting Documents is a notifying transition,
    // but Elena has no valid contact, so the outbox row is created already Failed and the vendor
    // is never called. The adjuster sees this the first time they open CLM-1003.
    //
    // CLM-1002 has none: entering Under Assessment never notifies (Appendix A).
    // CLM-1001 has none: the Lodged acknowledgement would be sent when a claim is created, and
    // creating claims is out of scope (see the scoping note).
    public static Notification[] Notifications() => new[]
    {
        new Notification
        {
            Id = 1, ClaimId = 3, StatusHistoryId = 6,
            Channel = NotificationChannel.None,
            Recipient = null,
            TemplateName = "claim-awaiting-documents",
            PayloadJson = "{\"documentsNeeded\":\"Please send photos of the damage and a repair estimate.\"}",
            IdempotencyKey = "CLM-1003-v3-None",
            Status = NotificationStatus.Failed,
            AttemptCount = 0,
            NextAttemptAt = Utc(2, 14, 0),
            LastAttemptAt = null,
            LastError = "Customer has no valid email or phone on file. Contact the customer by another channel.",
            FailureReason = NotificationFailureReason.NoValidContact,
            VendorMessageId = null,
            SentAt = null,
            CreatedAt = Utc(2, 14, 0)
        }
    };
}
