namespace ClaimStatusTracker.Api.Models;

// The seven claim statuses from Appendix A.
// Enum names have no spaces, so "Under Assessment" is stored as "UnderAssessment".
// The UI converts them to friendly text.
public enum ClaimStatus
{
    Lodged,
    UnderAssessment,
    AwaitingDocuments,
    Approved,
    RepairInProgress,
    Settled,
    Rejected
}

// Which way a notification goes. None means the customer has no usable contact.
public enum NotificationChannel
{
    None,
    Email,
    Sms
}

// Lifecycle of one outbox row: Pending -> Processing -> Sent, or Failed.
public enum NotificationStatus
{
    Pending,
    Processing,
    Sent,
    Failed
}

// Why a notification ended in Failed. Shown to the adjuster.
public enum NotificationFailureReason
{
    NoValidContact,
    VendorRejected,
    MaxAttemptsExceeded
}
