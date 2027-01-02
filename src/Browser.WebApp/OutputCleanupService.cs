using Browser.Core;

namespace Browser.WebApp;

/// <summary>Regularly deletes screenshots and html files that are older than the retention time.</summary>
public class OutputCleanupService(BrowserOptions options, ILogger<OutputCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.OutputRetentionMinutes <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);

        try
        {
            do
            {
                try
                {
                    OutputCleaner.DeleteOlderThan(DateTime.UtcNow.AddMinutes(-options.OutputRetentionMinutes));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Could not delete old files");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // The app is stopping
        }
    }
}
