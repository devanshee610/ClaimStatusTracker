using Microsoft.AspNetCore.Mvc;

namespace ClaimStatusTracker.Api.VendorStub;

// A pretend messaging vendor living at /vendor-stub. The NotificationWorker calls it over
// real HTTP (http://localhost:5080/vendor-stub/messages), exactly as it would call a real vendor.
// It is only for local development and the assessment; it has no place in a real deployment.
[ApiController]
[Route("vendor-stub")]
public class VendorStubController : ControllerBase
{
    private readonly VendorStubState _state;

    public VendorStubController(VendorStubState state)
    {
        _state = state;
    }

    // POST /vendor-stub/messages
    // Order of checks, like a real vendor: already seen? -> rate limit -> slow response -> random outage -> accept.
    [HttpPost("messages")]
    public async Task<IActionResult> Send(
        [FromBody] VendorMessageRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Problem(title: "Missing Idempotency-Key header", statusCode: StatusCodes.Status400BadRequest);
        }

        // 1. Duplicate send (for example a retry after a timeout): return the original result, send nothing new.
        if (_state.TryGetAccepted(idempotencyKey, out var existingId))
        {
            Response.Headers["X-Duplicate"] = "true";
            return StatusCode(StatusCodes.Status202Accepted, new { messageId = existingId });
        }

        // 2. Rate limit: HTTP 429 with a Retry-After hint (in seconds).
        if (!_state.TryTakeRateSlot())
        {
            Response.Headers["Retry-After"] = "1";
            return Problem(title: "Too many requests", statusCode: StatusCodes.Status429TooManyRequests);
        }

        // 3. Slow vendor.
        var settings = _state.Settings;
        await Task.Delay(Random.Shared.Next(settings.MinDelayMs, settings.MaxDelayMs + 1), ct);

        // 4. Random outage: HTTP 503.
        if (Random.Shared.NextDouble() < settings.FailureRate)
        {
            return Problem(title: "Vendor temporarily unavailable", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        // 5. Accepted. Remember the key so a repeat gets the same messageId.
        var messageId = "msg-" + Guid.NewGuid().ToString("N")[..12];
        _state.Remember(idempotencyKey, messageId);

        // 202 Accepted: the vendor has taken the message for delivery. Delivery itself happens later.
        return StatusCode(StatusCodes.Status202Accepted, new { messageId });
    }

    // GET /vendor-stub/config: see the current behaviour settings.
    [HttpGet("config")]
    public ActionResult<VendorStubSettings> GetConfig() => Ok(_state.Settings);

    // POST /vendor-stub/config: change behaviour while the app runs. Send only the fields you want to change.
    [HttpPost("config")]
    public ActionResult<VendorStubSettings> UpdateConfig([FromBody] VendorStubConfigUpdate update)
    {
        var s = _state.Settings;

        var failureRate = update.FailureRate ?? s.FailureRate;
        var minDelay = update.MinDelayMs ?? s.MinDelayMs;
        var maxDelay = update.MaxDelayMs ?? s.MaxDelayMs;
        var rateLimit = update.RateLimitPerSecond ?? s.RateLimitPerSecond;

        if (failureRate is < 0 or > 1 || minDelay < 0 || maxDelay < minDelay || rateLimit < 1)
        {
            return Problem(
                title: "Invalid stub settings",
                detail: "failureRate must be 0 to 1, minDelayMs >= 0, maxDelayMs >= minDelayMs, rateLimitPerSecond >= 1.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        s.FailureRate = failureRate;
        s.MinDelayMs = minDelay;
        s.MaxDelayMs = maxDelay;
        s.RateLimitPerSecond = rateLimit;

        return Ok(s);
    }
}

// Body the worker sends. Matches what HttpMessagingVendorClient posts.
public class VendorMessageRequest
{
    public string Channel { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
}

// All fields optional: only the ones you send are changed.
public class VendorStubConfigUpdate
{
    public double? FailureRate { get; set; }
    public int? MinDelayMs { get; set; }
    public int? MaxDelayMs { get; set; }
    public int? RateLimitPerSecond { get; set; }
}
