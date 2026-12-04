namespace ClaimStatusTracker.Api.Services;

// A BackgroundService starts when the app starts and keeps running until the app stops.
// Every few seconds it asks NotificationSender to send whatever is due in the outbox.
public class NotificationWorker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationWorker> _logger;

    public NotificationWorker(IServiceScopeFactory scopeFactory, ILogger<NotificationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Notification worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // The worker lives as long as the app (a singleton), but DbContext is short-lived.
                // So each cycle creates its own scope, and therefore its own DbContext.
                using var scope = _scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<NotificationSender>();
                await sender.ProcessDueNotificationsAsync(stoppingToken);

                await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The app is shutting down. This is normal, so leave the loop.
                break;
            }
            catch (Exception ex)
            {
                // Never let one bad batch stop the worker. Log it and try again next cycle.
                _logger.LogError(ex, "Notification batch failed. Retrying in {Seconds} seconds.", PollInterval.TotalSeconds);
                await Task.Delay(PollInterval, stoppingToken);
            }
        }

        _logger.LogInformation("Notification worker stopped.");
    }
}
