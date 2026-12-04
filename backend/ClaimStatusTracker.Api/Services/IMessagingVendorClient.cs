namespace ClaimStatusTracker.Api.Services;

// The only thing the rest of the app knows about the messaging vendor.
// To switch vendors, write a new class that implements this interface. Nothing else changes.
public interface IMessagingVendorClient
{
    Task<VendorSendResult> SendAsync(VendorMessage message, CancellationToken ct);
}

// What we send to the vendor. IdempotencyKey lets the vendor ignore a duplicate send
// if we retry after a timeout where the vendor actually did receive the first request.
public record VendorMessage(
    string IdempotencyKey,
    string Channel,
    string Recipient,
    string TemplateName,
    string PayloadJson);

// What came back. IsRetryable tells the sender whether trying again later could help
// (503, 429, timeouts) or whether the vendor has permanently refused (other 4xx).
// RetryAfter is the vendor's own "wait this long" hint, taken from the Retry-After header.
public record VendorSendResult(bool Succeeded, bool IsRetryable, string? MessageId, string? Error, TimeSpan? RetryAfter = null)
{
    public static VendorSendResult Accepted(string? messageId) => new(true, false, messageId, null);
    public static VendorSendResult Retryable(string error, TimeSpan? retryAfter = null) => new(false, true, null, error, retryAfter);
    public static VendorSendResult Rejected(string error) => new(false, false, null, error);
}

// Shape of the vendor's success body: { "messageId": "..." }
public record VendorAcceptedResponse(string? MessageId);
