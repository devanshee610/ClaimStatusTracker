using ClaimStatusTracker.Api.Models;

namespace ClaimStatusTracker.Api.Services;

// Plain-language text for the customer page. Adjusters see the internal status names;
// customers see these words instead. Keeping the wording in one class means it is
// easy to review and change without touching the data logic.
public static class CustomerStatusText
{
    // The five steps of the progress bar, in order.
    public static readonly string[] ProgressLabels =
    {
        "Received", "Under review", "Decision", "Repair", "Settled"
    };

    // Index into ProgressLabels for each status.
    // Rejected sits at "Decision" because a decision has been made. The page shows it as closed.
    public static int ProgressStep(ClaimStatus status) => status switch
    {
        ClaimStatus.Lodged => 0,
        ClaimStatus.UnderAssessment => 1,
        ClaimStatus.AwaitingDocuments => 1,
        ClaimStatus.Approved => 2,
        ClaimStatus.Rejected => 2,
        ClaimStatus.RepairInProgress => 3,
        ClaimStatus.Settled => 4,
        _ => 0
    };

    // Name of the message template the vendor uses for this status (e.g. "claim-awaiting-documents").
    public static string TemplateName(ClaimStatus status) => "claim-" + ToKebab(status.ToString());

    private static string ToKebab(string pascal) =>
        string.Concat(pascal.Select((c, i) => i > 0 && char.IsUpper(c) ? "-" + char.ToLower(c) : char.ToLower(c).ToString()));

    public static string Title(ClaimStatus status) => status switch
    {
        ClaimStatus.Lodged => "Claim received",
        ClaimStatus.UnderAssessment => "Under review",
        ClaimStatus.AwaitingDocuments => "More information needed",
        ClaimStatus.Approved => "Claim approved",
        ClaimStatus.RepairInProgress => "Repair in progress",
        ClaimStatus.Settled => "Claim settled",
        ClaimStatus.Rejected => "Claim not approved",
        _ => "Status update"
    };

    // Says what happens next, so the customer is not left guessing.
    public static string Description(ClaimStatus status) => status switch
    {
        ClaimStatus.Lodged => "We have received your claim and an adjuster will pick it up shortly.",
        ClaimStatus.UnderAssessment => "An adjuster is reviewing your claim. You do not need to do anything right now.",
        ClaimStatus.AwaitingDocuments => "We need more information before we can continue. Please send the items listed below.",
        ClaimStatus.Approved => "Your claim has been approved. Settlement or repairs are being arranged.",
        ClaimStatus.RepairInProgress => "A repairer is working on your claim.",
        ClaimStatus.Settled => "Your claim is settled and payment has been made. This claim is now closed.",
        ClaimStatus.Rejected => "We are unable to approve this claim. The reason is shown below. This claim is now closed.",
        _ => string.Empty
    };
}
