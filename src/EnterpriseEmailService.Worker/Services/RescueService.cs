using Dapper;
using EnterpriseEmailService.Infrastructure.Services;
using EnterpriseEmailService.Shared.Entities;

namespace EnterpriseEmailService.Worker.Services;

public class RescueService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RescueService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(5);
    private readonly TimeSpan _zombieThreshold = TimeSpan.FromMinutes(2);

    public RescueService(IServiceScopeFactory scopeFactory, ILogger<RescueService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Rescue Service started.");

        using var timer = new PeriodicTimer(_checkInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessZombies(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred during Rescue cycle.");
            }
        }
    }

    private async Task ProcessZombies(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbConnectionFactory = scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>();
        using var connection = dbConnectionFactory.CreateConnection();
        var cutoff = DateTime.UtcNow.Subtract(_zombieThreshold);

        _logger.LogInformation("Checking for zombie processes (Heartbeat < {Cutoff})", cutoff);

        // Find stuck emails
        // Ideally we select ID and then update, or just update directly.
        // Let's reset them to RetryPending so they get picked up again (implied consumer retry or similar?)
        // Actually, if we reset to Pending, who picks them up?
        // - MassTransit Consumer is triggered by EVENTS from the Queue.
        // - If the worker crashed, the message might have been Acked or Nacked?
        // - If MassTransit Auto-Acks *after* success, then a crash *during* processing means the message is returned to the queue (Nack) by the broker (lock timeout).
        // 
        // IF we are relying entirely on the message broker's reliability, we might not *need* a DB poller for crashes *if* the broker handles redelivery.
        // HOWEVER, the Requirements say: "Rescue Service ... Monitors for 'Zombie' processes ... and resets them".
        // This implies we might want to catch cases where we manually marked it "Processing" in DB but the Broker thinks it's done or lost it?
        // Or maybe strictly for DB State consistency?
        // 
        // If we reset DB status to "Pending" or "RetryPending", we *also* need to re-publish the event if the broker message is gone.
        // OR the requirement implies we have a "Polling Consumer" fallback?
        // 
        // Let's assume the Rescue Service just updates the DB state for visibility, AND maybe re-publishes?
        // A simple re-publish might duplicate messages if the original is still queued.
        // 
        // Refined Logic based on "Zombie Process Recovery":
        // "Resets Status to Pending ... to allow a healthy worker to pick them up."
        // If the worker picks them up from the Queue, changing DB status doesn't help unless the generic consumer checks DB status.
        // BUT, if the Message is LOST from the queue (processed but crashed before Ack?), RabbitMQ re-queues it.
        // 
        // If the Requirement assumes a Producer-Consumer where Consumer *polls* db, then resetting works.
        // But we are using MassTransit (Push).
        // 
        // INTERPRETATION:
        // The "Rescue Service" might be intended for when the *Broker* delivery is not the only mechanism, or to fix state.
        // BUT, let's implement the DB update.
        // If we really want to re-process, we should re-publish the event.
        // 
        // Let's implemented the DB update as requested.
        
        var sql = @"
            UPDATE ""Emails"" 
            SET ""Status"" = @NewStatus, ""LastHeartbeat"" = NULL, ""RetryCount"" = ""RetryCount"" + 1 
            WHERE ""Status"" = @OldStatus 
            AND (""LastHeartbeat"" < @Cutoff OR ""LastHeartbeat"" IS NULL)
        ";

        var affected = await connection.ExecuteAsync(sql, new { 
            NewStatus = EmailStatus.RetryPending, 
            OldStatus = EmailStatus.Processing, 
            Cutoff = cutoff 
        });

        if (affected > 0)
        {
            _logger.LogWarning("Rescued {Count} zombie emails.", affected);
            // In a real system, we might need to Republish the event here if the message is truly lost.
            // For now, we update the state so at least it's not stuck in "Processing".
            // A separate "RetryPending" poller would be needed to actually re-send if the queue message is gone.
        }
    }
}
