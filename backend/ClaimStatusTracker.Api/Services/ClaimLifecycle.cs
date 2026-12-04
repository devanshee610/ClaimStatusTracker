using ClaimStatusTracker.Api.Models;

namespace ClaimStatusTracker.Api.Services;

// The lifecycle rules from Appendix A, written once, in one place.
// This is plain C# with no database access, so it is easy to read and easy to unit test.
// Phase 7 uses CanTransition() to validate status changes.
// Phase 10 uses ShouldNotify() to decide which transitions create outbox rows.
public static class ClaimLifecycle
{
    // Key = current status, value = the statuses a claim may move to next.
    private static readonly Dictionary<ClaimStatus, ClaimStatus[]> AllowedNext = new()
    {
        [ClaimStatus.Lodged] = new[] { ClaimStatus.UnderAssessment, ClaimStatus.Rejected },
        [ClaimStatus.UnderAssessment] = new[] { ClaimStatus.AwaitingDocuments, ClaimStatus.Approved, ClaimStatus.Rejected },
        [ClaimStatus.AwaitingDocuments] = new[] { ClaimStatus.UnderAssessment },
        [ClaimStatus.Approved] = new[] { ClaimStatus.RepairInProgress, ClaimStatus.Settled },
        [ClaimStatus.RepairInProgress] = new[] { ClaimStatus.Settled },
        [ClaimStatus.Settled] = Array.Empty<ClaimStatus>(),   // terminal
        [ClaimStatus.Rejected] = Array.Empty<ClaimStatus>()   // terminal
    };

    // Appendix A, "Notify Customer?" column: entering one of these statuses sends a message.
    // Lodged is not here: a claim is only Lodged when it is created, and creating claims is out of scope.
    // Under Assessment is not here either: Appendix A says No.
    private static readonly HashSet<ClaimStatus> NotifyingStatuses = new()
    {
        ClaimStatus.AwaitingDocuments,
        ClaimStatus.Approved,
        ClaimStatus.RepairInProgress,
        ClaimStatus.Settled,
        ClaimStatus.Rejected
    };

    public static IReadOnlyList<ClaimStatus> AllowedNextFrom(ClaimStatus current) =>
        AllowedNext.TryGetValue(current, out var next) ? next : Array.Empty<ClaimStatus>();

    public static bool CanTransition(ClaimStatus from, ClaimStatus to) =>
        AllowedNextFrom(from).Contains(to);

    public static bool ShouldNotify(ClaimStatus to) =>
        NotifyingStatuses.Contains(to);
}
