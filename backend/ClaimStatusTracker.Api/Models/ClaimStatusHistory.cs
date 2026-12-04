namespace ClaimStatusTracker.Api.Models;

// The audit trail: one row per successful status change. This is the "ClaimStatusHistory" table.
// Rows are only ever INSERTED. The code never updates or deletes them.
public class ClaimStatusHistory
{
    public int Id { get; set; }

    public int ClaimId { get; set; }                  // foreign key to Claims.Id
    public Claim? Claim { get; set; }

    public ClaimStatus? FromStatus { get; set; }      // null for the very first record
    public ClaimStatus ToStatus { get; set; }

    public string ChangedBy { get; set; } = string.Empty;   // who: adjuster ID
    public DateTime ChangedAt { get; set; }                  // when: UTC
    public string? Reason { get; set; }                      // rejection reason or documents needed
    public int ClaimVersion { get; set; }                    // the claim's Version after this change

    // Notifications that this change caused (0, 1 or 2 rows).
    public List<Notification> Notifications { get; set; } = new();
}
