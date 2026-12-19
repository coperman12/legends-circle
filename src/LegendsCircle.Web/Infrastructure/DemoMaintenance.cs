using LegendsCircle.Core.Demo;
using LegendsCircle.Data.Club;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Starts every day of the public demo from the same place. Runs only when demo accounts are on.</summary>
public sealed class DemoMaintenance(
    IDemoData demo, ClubSnapshotLoader club, TimeProvider clock, ILogger<DemoMaintenance> logger) : BackgroundService
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(10);

    /// <summary>Before the site answers requests, so the first visitor already finds the examples.</summary>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await TryRunAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var done = true;
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var wait = done ? DemoRules.LastReset(now).AddDays(1) - now : RetryAfter;
            await Task.Delay(wait, clock, stoppingToken);
            done = await TryRunAsync(stoppingToken);
        }
    }

    private async Task<bool> TryRunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await club.RefreshDatesAsync(cancellationToken);
            if (await demo.NeedsResetAsync(cancellationToken))
            {
                await demo.ResetAsync(cancellationToken);
                logger.LogInformation("Demo data was reset");
            }

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not reset the demo data");
            return false;
        }
    }
}
