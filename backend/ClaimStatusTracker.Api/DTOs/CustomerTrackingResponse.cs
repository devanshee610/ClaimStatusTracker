namespace ClaimStatusTracker.Api.DTOs;

// What the customer tracker page receives. Deliberately smaller than the adjuster response.
// Anyone who knows a claim number can call this endpoint (there is no login), so it
// exposes only what a customer needs to see.
public class CustomerTrackingResponse
{
    public string ClaimNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;        // e.g. "More information needed"
    public string Description { get; set; } = string.Empty;  // what happens next, in plain words

    public List<string> ProgressLabels { get; set; } = new(); // the five progress steps
    public int CurrentProgressStep { get; set; }              // index into ProgressLabels
    public bool IsClosed { get; set; }                        // true for Settled and Rejected

    public string? Note { get; set; }                         // documents needed, or rejection reason
    public DateTime LastUpdatedAt { get; set; }

    public List<TimelineItem> Timeline { get; set; } = new();
}

public class TimelineItem
{
    public string Title { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Note { get; set; }
}
