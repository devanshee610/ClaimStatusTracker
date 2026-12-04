using System.ComponentModel.DataAnnotations;

namespace ClaimStatusTracker.Api.DTOs;

// The JSON body the adjuster screen sends to change a claim's status.
// [ApiController] checks these attributes automatically and returns HTTP 400
// (with details) before our controller code even runs.
public class UpdateStatusRequest
{
    // e.g. "UnderAssessment". Kept as text here; the service converts it to the enum
    // and rejects unknown values with HTTP 400.
    [Required]
    public string NewStatus { get; set; } = string.Empty;

    // The Version the adjuster saw when they loaded the claim.
    // int? (nullable) lets [Required] detect a missing value; a plain int would silently become 0.
    [Required]
    public int? ExpectedVersion { get; set; }

    // Mandatory when NewStatus is "Rejected" (the rejection reason) or "AwaitingDocuments"
    // (which documents are needed). Checked in the service. Optional for every other status.
    [StringLength(500)]
    public string? Reason { get; set; }
}
