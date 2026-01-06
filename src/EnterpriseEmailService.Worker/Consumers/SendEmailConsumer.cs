using Dapper;
using EnterpriseEmailService.Infrastructure.Data;
using EnterpriseEmailService.Infrastructure.Services;
using EnterpriseEmailService.Shared.Entities;
using EnterpriseEmailService.Shared.Messages;
using EnterpriseEmailService.Worker.Services;
using MassTransit;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EnterpriseEmailService.Worker.Consumers;

public class SendEmailConsumer : IConsumer<SendEmailEvent>
{
    private readonly IDbConnectionFactory _dbConnectionFactory;
    private readonly IEmailSender _emailSender;
    private readonly IMongoDbService _mongoDbService;
    private readonly ILogger<SendEmailConsumer> _logger;

    public SendEmailConsumer(
        IDbConnectionFactory dbConnectionFactory, 
        IEmailSender emailSender,
        IMongoDbService mongoDbService,
        ILogger<SendEmailConsumer> logger)
    {
        _dbConnectionFactory = dbConnectionFactory;
        _emailSender = emailSender;
        _mongoDbService = mongoDbService;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<SendEmailEvent> context)
    {
        var emailId = context.Message.EmailId;
        _logger.LogInformation("Processing EmailId: {EmailId}", emailId);

        using var connection = _dbConnectionFactory.CreateConnection();
        
        // 1. Fetch Email using Dapper
        var sql = "SELECT * FROM \"Emails\" WHERE \"Id\" = @Id";
        var email = await connection.QueryFirstOrDefaultAsync<Email>(sql, new { Id = emailId });

        if (email == null)
        {
            _logger.LogWarning("Email {EmailId} not found in DB.", emailId);
            return; 
        }

        if (email.Status == EmailStatus.Sent)
        {
            _logger.LogInformation("Email {EmailId} already sent.", emailId);
            return;
        }

        // Update Status to Processing
        // Note: Dapper execute
        await connection.ExecuteAsync("UPDATE \"Emails\" SET \"Status\" = @Status, \"UpdatedAt\" = @Now WHERE \"Id\" = @Id", 
            new { Status = EmailStatus.Processing, Now = DateTime.UtcNow, Id = emailId });

        // Start Heartbeat (simulated or actual separate task? For simplicity, we update heartbeat just before long op)
        await connection.ExecuteAsync("UPDATE \"Emails\" SET \"LastHeartbeat\" = @Now WHERE \"Id\" = @Id", 
             new { Now = DateTime.UtcNow, Id = emailId });

        // 2. Send Email
        var logEntry = new BsonDocument
        {
            { "EmailId", emailId.ToString() },
            { "Event", "Processing" },
            { "Timestamp", DateTime.UtcNow },
            { "To", email.To }
        };

        try
        {
            await _emailSender.SendAsync(email, context.CancellationToken);
            
            // 3. Success
            await connection.ExecuteAsync("UPDATE \"Emails\" SET \"Status\" = @Status, \"UpdatedAt\" = @Now WHERE \"Id\" = @Id", 
                new { Status = EmailStatus.Sent, Now = DateTime.UtcNow, Id = emailId });

            logEntry.Add("Status", "Sent");
            logEntry.Add("ProviderResponse", "250 OK");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending email {EmailId}", emailId);
            
            // 4. Failure
            // MassTransit will handle retries if configured.
            // We should mark as RetryPending or Failed depending on logic.
            // If we propagate exception, MassTransit puts it in _error queue or retries.
            // Let's update DB status to RetryPending and throw so MassTransit retries.
            
            await connection.ExecuteAsync("UPDATE \"Emails\" SET \"Status\" = @Status, \"RetryCount\" = \"RetryCount\" + 1, \"UpdatedAt\" = @Now WHERE \"Id\" = @Id", 
                new { Status = EmailStatus.RetryPending, Now = DateTime.UtcNow, Id = emailId });

            logEntry.Add("Status", "Failed");
            logEntry.Add("Error", ex.Message);

            throw; // Trigger MassTransit retry
        }
        finally
        {
            // Log to Mongo
            var logs = _mongoDbService.GetCollection<BsonDocument>("EmailLogs");
            await logs.InsertOneAsync(logEntry);
        }
    }
}
