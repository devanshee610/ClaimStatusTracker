namespace ClaimStatusTracker.Api.DTOs;

// DTO = Data Transfer Object: the exact shape of the JSON sent to the adjuster screen.
// We never send database entities directly, so the API contract stays stable
// even if the table design changes.
public class AdjusterClaimResponse
{
    public string ClaimNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool EmailOptIn { get; set; }
    public bool SmsOptIn { get; set; }

    public string Status { get; set; } = string.Empty;

    // The adjuster screen sends this back with a status change (expectedVersion).
    public int Version { get; set; }

    // The only statuses the server will accept next. The UI shows these as choices.
    public List<string> AllowedNextStatuses { get; set; } = new();

    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public List<HistoryItem> History { get; set; } = new();
    public List<NotificationItem> Notifications { get; set; } = new();
}

public class HistoryItem
{
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Reason { get; set; }
    public int ClaimVersion { get; set; }
}

// Delivery state of one outbox row, shown to the adjuster (Pending, Sent, Failed).
public class NotificationItem
{
    public int Id { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
    public string? LastError { get; set; }
    public int AttemptCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
