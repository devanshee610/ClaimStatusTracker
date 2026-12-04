using System.Net.Http.Json;

namespace ClaimStatusTracker.Api.Services;

// Sends messages to the vendor over HTTP. The base address comes from appsettings
// ("MessagingVendor:BaseUrl"), so in Phase 11 it will point at our local stub.
// Registered with AddHttpClient in Program.cs, which gives it a configured HttpClient.
public class HttpMessagingVendorClient : IMessagingVendorClient
{
    private readonly HttpClient _http;

    public HttpMessagingVendorClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<VendorSendResult> SendAsync(VendorMessage message, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "messages")
            {
                Content = JsonContent.Create(new
                {
                    message.Channel,
                    message.Recipient,
                    message.TemplateName,
                    message.PayloadJson
                })
            };

            // The vendor uses this header to recognise a message it has already accepted.
            request.Headers.Add("Idempotency-Key", message.IdempotencyKey);

            using var response = await _http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadFromJsonAsync<VendorAcceptedResponse>(cancellationToken: ct);
                return VendorSendResult.Accepted(body?.MessageId);
            }

            var code = (int)response.StatusCode;

            // 429 = rate limited, 5xx (including 503) = vendor temporarily unavailable.
            // Both are worth retrying later. Other 4xx means the vendor refused the message for good.
            if (code == 429 || code >= 500)
            {
                // The vendor may say how long to wait (Retry-After). The sender uses it if present.
                var retryAfter = response.Headers.RetryAfter?.Delta;
                return VendorSendResult.Retryable($"Vendor returned HTTP {code}", retryAfter);
            }

            return VendorSendResult.Rejected($"Vendor returned HTTP {code}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            // HttpClient.Timeout fired. Not our cancellation, so the vendor is just slow.
            return VendorSendResult.Retryable("Vendor request timed out");
        }
        catch (HttpRequestException ex)
        {
            // Connection refused, DNS failure, and similar network problems.
            return VendorSendResult.Retryable($"Network error: {ex.Message}");
        }
    }
}
