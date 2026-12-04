namespace ClaimStatusTracker.Api.VendorStub;

// Settings for the fake vendor. Initial values come from the "VendorStub" section of appsettings.json.
// They can be changed while the app runs through POST /vendor-stub/config (handy for demos).
public class VendorStubSettings
{
    // Chance (0.0 to 1.0) that a send fails with HTTP 503. 0.2 = one in five.
    public double FailureRate { get; set; } = 0.2;

    // Each send waits a random time between these two values, to mimic a slow vendor.
    public int MinDelayMs { get; set; } = 200;
    public int MaxDelayMs { get; set; } = 3000;

    // More than this many calls inside one second gets HTTP 429 (Too Many Requests).
    public int RateLimitPerSecond { get; set; } = 5;

    // How long the stub remembers an idempotency key.
    public int IdempotencyWindowHours { get; set; } = 24;
}
