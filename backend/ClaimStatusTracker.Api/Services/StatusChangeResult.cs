using ClaimStatusTracker.Api.DTOs;

namespace ClaimStatusTracker.Api.Services;

// What can happen when someone asks to change a claim's status.
// The service decides the outcome; the controller turns it into an HTTP status code.
// This keeps HTTP details out of the service, so the service is easy to unit test.
public enum StatusChangeOutcome
{
    Success,            // -> 200
    BadRequest,         // -> 400  the request itself is malformed (unknown status name)
    NotFound,           // -> 404  no such claim
    VersionConflict,    // -> 409  someone else changed the claim first
    InvalidTransition,  // -> 422  the lifecycle rules do not allow this move
    ReasonRequired      // -> 422  rejecting without a reason
}

public class StatusChangeResult
{
    public StatusChangeOutcome Outcome { get; init; }

    // Human-readable explanation for the error cases.
    public string? Message { get; init; }

    // Success: the updated claim. VersionConflict: the latest claim, so the UI can refresh.
    public AdjusterClaimResponse? Claim { get; init; }
}
