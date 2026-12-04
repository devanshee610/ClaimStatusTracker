using System.ComponentModel.DataAnnotations;

namespace ClaimStatusTracker.Api.Models;

// One insurance claim. This is the "Claims" table.
public class Claim
{
    public int Id { get; set; }                       // primary key (auto-increment in SQLite)

    public string ClaimNumber { get; set; } = string.Empty;   // business ID, e.g. "CLM-1001" (unique)
    public string CustomerName { get; set; } = string.Empty;

    public string? Email { get; set; }                // nullable: may be missing
    public string? Phone { get; set; }
    public bool EmailOptIn { get; set; }              // customer agreed to email
    public bool SmsOptIn { get; set; }                // customer agreed to SMS

    public ClaimStatus Status { get; set; }

    // Application-managed concurrency token.
    // Our code adds 1 on every successful update. [ConcurrencyCheck] makes EF Core
    // add "AND Version = <expected>" to the UPDATE, so a stale write matches 0 rows.
    [ConcurrencyCheck]
    public int Version { get; set; }

    public DateTime CreatedAt { get; set; }           // always UTC, set by our code
    public DateTime UpdatedAt { get; set; }           // always UTC, set by our code
    public string? UpdatedBy { get; set; }            // adjuster ID from the X-Adjuster-Id header

    // Navigation properties: EF Core uses these to load related rows.
    public List<ClaimStatusHistory> StatusHistory { get; set; } = new();
    public List<Notification> Notifications { get; set; } = new();
}
