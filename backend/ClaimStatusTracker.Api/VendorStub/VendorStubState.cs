namespace ClaimStatusTracker.Api.VendorStub;

// The stub's memory. Registered as a singleton, so one instance is shared by every request.
// A real vendor would keep this in its own database; here it lives in memory, so it is
// forgotten when the app restarts (a known limitation of the stub, not of the real app).
public class VendorStubState
{
    private readonly object _lock = new();

    // Idempotency key -> the messageId we returned the first time.
    private readonly Dictionary<string, (string MessageId, DateTime At)> _accepted = new();

    // Times of recent calls, used to count "calls in the last second".
    private readonly Queue<DateTime> _recentCalls = new();

    public VendorStubState(VendorStubSettings settings)
    {
        Settings = settings;
    }

    public VendorStubSettings Settings { get; }

    // Has this key been accepted before (inside the window)? If so, return the original messageId.
    public bool TryGetAccepted(string key, out string messageId)
    {
        lock (_lock)
        {
            if (_accepted.TryGetValue(key, out var entry) &&
                entry.At > DateTime.UtcNow.AddHours(-Settings.IdempotencyWindowHours))
            {
                messageId = entry.MessageId;
                return true;
            }

            messageId = string.Empty;
            return false;
        }
    }

    public void Remember(string key, string messageId)
    {
        lock (_lock)
        {
            // Drop expired keys so the dictionary cannot grow forever.
            var cutoff = DateTime.UtcNow.AddHours(-Settings.IdempotencyWindowHours);
            foreach (var oldKey in _accepted.Where(e => e.Value.At < cutoff).Select(e => e.Key).ToList())
            {
                _accepted.Remove(oldKey);
            }

            _accepted[key] = (messageId, DateTime.UtcNow);
        }
    }

    // Returns false when too many calls arrived in the last second.
    public bool TryTakeRateSlot()
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;

            while (_recentCalls.Count > 0 && _recentCalls.Peek() < now.AddSeconds(-1))
            {
                _recentCalls.Dequeue();
            }

            if (_recentCalls.Count >= Settings.RateLimitPerSecond)
            {
                return false;
            }

            _recentCalls.Enqueue(now);
            return true;
        }
    }
}
