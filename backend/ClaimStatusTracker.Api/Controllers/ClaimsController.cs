using ClaimStatusTracker.Api.DTOs;
using ClaimStatusTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimStatusTracker.Api.Controllers;

// Adjuster-facing endpoints. The "Api" suffix in the project name is not part of the route.
// [ApiController] turns on automatic model validation and standard error responses.
[ApiController]
[Route("api/claims")]
public class ClaimsController : ControllerBase
{
    private readonly ClaimService _claims;
    private readonly ILogger<ClaimsController> _logger;

    public ClaimsController(ClaimService claims, ILogger<ClaimsController> logger)
    {
        _claims = claims;
        _logger = logger;
    }

    // GET /api/claims/CLM-1001
    [HttpGet("{claimNumber}")]
    [ProducesResponseType(typeof(AdjusterClaimResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdjusterClaimResponse>> GetClaim(string claimNumber, CancellationToken ct)
    {
        var claim = await _claims.GetAdjusterViewAsync(claimNumber, ct);

        if (claim is null)
        {
            return Problem(
                title: "Claim not found",
                detail: $"No claim with number '{claimNumber}' exists.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(claim);
    }

    // POST /api/claims/CLM-1001/status
    // Header:  X-Adjuster-Id: alice
    // Body:    { "newStatus": "UnderAssessment", "expectedVersion": 1, "reason": null }
    // There is no login in this assessment, so the adjuster identifies themselves with a header.
    [HttpPost("{claimNumber}/status")]
    [ProducesResponseType(typeof(AdjusterClaimResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AdjusterClaimResponse>> ChangeStatus(
        string claimNumber,
        [FromBody] UpdateStatusRequest request,
        [FromHeader(Name = "X-Adjuster-Id")] string? adjusterId,
        CancellationToken ct)
    {
        // The audit trail needs to know WHO made the change, so the header is mandatory.
        if (string.IsNullOrWhiteSpace(adjusterId))
        {
            return Problem(
                title: "Missing adjuster identity",
                detail: "The X-Adjuster-Id header is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        // request.ExpectedVersion is never null here: [Required] on the DTO already returned 400 if it was.
        var result = await _claims.ChangeStatusAsync(
            claimNumber,
            request.NewStatus,
            request.ExpectedVersion!.Value,
            request.Reason,
            adjusterId.Trim(),
            ct);

        // One log line per attempt. Deliberately NOT logged: the customer's name, email, phone and the
        // rejection reason or documents note (free text that may contain personal details).
        _logger.LogInformation(
            "Status change to {NewStatus} for claim {ClaimNumber} by {AdjusterId} returned {Outcome}",
            request.NewStatus, claimNumber, adjusterId.Trim(), result.Outcome);

        // Translate the service's outcome into an HTTP response.
        switch (result.Outcome)
        {
            case StatusChangeOutcome.Success:
                return Ok(result.Claim);

            case StatusChangeOutcome.BadRequest:
                return Problem(title: "Invalid status", detail: result.Message,
                    statusCode: StatusCodes.Status400BadRequest);

            case StatusChangeOutcome.NotFound:
                return Problem(title: "Claim not found", detail: result.Message,
                    statusCode: StatusCodes.Status404NotFound);

            case StatusChangeOutcome.VersionConflict:
                // 409 Conflict. The body carries the latest claim so the screen can refresh without a second call.
                var conflict = new ProblemDetails
                {
                    Title = "Claim was modified by someone else",
                    Detail = result.Message,
                    Status = StatusCodes.Status409Conflict
                };
                conflict.Extensions["latestClaim"] = result.Claim;
                return Conflict(conflict);

            case StatusChangeOutcome.InvalidTransition:
                return Problem(title: "Status change not allowed", detail: result.Message,
                    statusCode: StatusCodes.Status422UnprocessableEntity);

            case StatusChangeOutcome.ReasonRequired:
                return Problem(title: "Rejection reason required", detail: result.Message,
                    statusCode: StatusCodes.Status422UnprocessableEntity);

            default:
                return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
