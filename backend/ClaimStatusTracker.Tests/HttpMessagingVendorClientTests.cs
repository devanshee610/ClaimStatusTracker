using System.Net;
using System.Net.Http.Headers;
using ClaimStatusTracker.Api.Services;

namespace ClaimStatusTracker.Tests;

// Tests the real HTTP mapping in HttpMessagingVendorClient: which vendor status codes
// count as "accepted", "try again later" or "refused for good".
//
// No real network is used. A fake HttpMessageHandler returns the status code we choose,
// so the test is fast and deterministic. The vendor stub itself is not started.
public class HttpMessagingVendorClientTests
{
    private static readonly VendorMessage Message =
        new("CLM-1002-v3-Email", "Email", "marcus.t@example.com", "claim-approved", "{}");

    // A handler that answers every request with one canned response, or throws.
    private sealed class CannedHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _respond;
        public string? LastIdempotencyKey { get; private set; }

        public CannedHandler(Func<HttpResponseMessage> respond) => _respond = respond;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastIdempotencyKey = request.Headers.TryGetValues("Idempotency-Key", out var values)
                ? values.Single()
                : null;
            return Task.FromResult(_respond());
        }
    }

    private static HttpMessagingVendorClient ClientFor(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://vendor.test/") });

    private static HttpResponseMessage Json(HttpStatusCode code, string body) =>
        new(code) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Vendor_202_with_a_message_id_is_accepted()
    {
        var handler = new CannedHandler(() => Json(HttpStatusCode.Accepted, "{\"messageId\":\"msg-abc\"}"));

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.False(result.IsRetryable);
        Assert.Equal("msg-abc", result.MessageId);
    }

    [Fact]
    public async Task The_idempotency_key_is_sent_as_a_header()
    {
        var handler = new CannedHandler(() => Json(HttpStatusCode.Accepted, "{\"messageId\":\"msg-abc\"}"));

        await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.Equal("CLM-1002-v3-Email", handler.LastIdempotencyKey);
    }

    [Fact]
    public async Task Vendor_503_is_retryable()
    {
        var handler = new CannedHandler(() => Json(HttpStatusCode.ServiceUnavailable, "{}"));

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.True(result.IsRetryable);
        Assert.Equal("Vendor returned HTTP 503", result.Error);
        Assert.Null(result.RetryAfter);
    }

    [Fact]
    public async Task Vendor_429_is_retryable_and_reads_Retry_After_seconds()
    {
        var handler = new CannedHandler(() =>
        {
            var response = Json(HttpStatusCode.TooManyRequests, "{}");
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return response;
        });

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.True(result.IsRetryable);
        Assert.Equal(TimeSpan.FromSeconds(7), result.RetryAfter);
    }

    [Fact]
    public async Task Vendor_400_is_refused_for_good_and_not_retried()
    {
        var handler = new CannedHandler(() => Json(HttpStatusCode.BadRequest, "{}"));

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.False(result.IsRetryable);
    }

    [Fact]
    public async Task Vendor_500_is_retryable()
    {
        var handler = new CannedHandler(() => Json(HttpStatusCode.InternalServerError, "{}"));

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.True(result.IsRetryable);
    }

    [Fact]
    public async Task Request_timeout_is_retryable()
    {
        // HttpClient reports its own timeout as TaskCanceledException while our token is not cancelled.
        var handler = new CannedHandler(() => throw new TaskCanceledException("The request timed out."));

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.True(result.IsRetryable);
        Assert.Equal("Vendor request timed out", result.Error);
    }

    [Fact]
    public async Task Network_failure_is_retryable()
    {
        var handler = new CannedHandler(() => throw new HttpRequestException("Connection refused"));

        var result = await ClientFor(handler).SendAsync(Message, CancellationToken.None);

        Assert.True(result.IsRetryable);
    }
}
