using ClaimStatusTracker.Api.DTOs;
using ClaimStatusTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimStatusTracker.Api.Controllers;

// Customer-facing endpoint. Returns only the customer-safe view.
[ApiController]
[Route("api/track")]
public class TrackingController : ControllerBase
{
    private readonly ClaimService _claims;

    public TrackingController(ClaimService claims)
    {
        _claims = claims;
    }

    // GET /api/track/CLM-1003
    [HttpGet("{claimNumber}")]
    [ProducesResponseType(typeof(CustomerTrackingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerTrackingResponse>> GetTracking(string claimNumber, CancellationToken ct)
    {
        var view = await _claims.GetCustomerViewAsync(claimNumber, ct);

        if (view is null)
        {
            return Problem(
                title: "Claim not found",
                detail: "We could not find a claim with that number. Please check and try again.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(view);
    }
}
