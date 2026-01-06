using EnterpriseEmailService.Infrastructure.Data;
using EnterpriseEmailService.Shared.DTOs;
using EnterpriseEmailService.Shared.Entities;
using EnterpriseEmailService.Shared.Messages;
using MassTransit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseEmailService.Api.Controllers;

[ApiController]
[Route("v1/email")]
public class EmailController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<EmailController> _logger;

    public EmailController(AppDbContext dbContext, IPublishEndpoint publishEndpoint, ILogger<EmailController> logger)
    {
        _dbContext = dbContext;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    [HttpPost("send")]
    public async Task<IActionResult> SendEmail([FromBody] SendEmailRequest request)
    {
        // 1. Validation (Basic)
        if (string.IsNullOrWhiteSpace(request.To) || string.IsNullOrWhiteSpace(request.Subject))
        {
            return BadRequest("To and Subject are required.");
        }

        // 2. Validate User/Credits (SIMULATED for now)
        // In real app, we would get UserId from Auth token (Claims).
        // For MVP, we'll fetch the first user or create one if none exist.
        var user = await _dbContext.Users.FirstOrDefaultAsync();
        if (user == null)
        {
            user = new User 
            { 
                Id = Guid.NewGuid(), 
                Email = "demo@test.com", 
                ApiKey = "demo-key", 
                CreditsBalance = 1000 
            };
            _dbContext.Users.Add(user);
            await _dbContext.SaveChangesAsync();
        }

        if (user.CreditsBalance <= 0)
        {
            return StatusCode(402, "Insufficient credits.");
        }

        // 3. Create Email Entity
        var email = new Email
        {
            UserId = user.Id,
            To = request.To,
            Subject = request.Subject,
            Body = request.Body,
            Status = EmailStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            RetryCount = 0
        };

        // Handle attachments (Simulated Claim-Check)
        // In production, we'd upload byte[] to Blob Storage here and only save the URL.
        // We will skip actual Blob Storage upload for local dev and just save a dummy path.
        if (request.Attachments != null)
        {
            foreach (var att in request.Attachments)
            {
                email.Attachments.Add(new Attachment
                {
                    FileName = att.FileName,
                    ContentType = att.ContentType,
                    StoragePath = $"s3://bucket/{Guid.NewGuid()}-{att.FileName}" // Mock path
                });
            }
        }

        // 4. Transactional Outbox Pattern
        // MassTransit's Publish is automatically enlisted in the EF Core transaction 
        // because we added `AddEntityFrameworkOutbox` and `UseBusOutbox` in configuration.
        // We just need to SaveChangesAsync on the DbContext.

        _dbContext.Emails.Add(email);
        
        // Decrement credits
        user.CreditsBalance -= 1;

        await _publishEndpoint.Publish(new SendEmailEvent
        {
            EmailId = email.Id, // Note: Id is not generated yet if Identity column? 
                                // Actually, for EF Core with PostGres Serial/Identity, 
                                // the ID is temporary until save, OR we need to save first?
                                // 
                                // Issue: SendEmailEvent needs the EmailId.
                                // If Id is Identity (db generated), we won't have it until after SaveChanges.
                                // 
                                // Solution: 
                                // Option A: SaveChanges first, then Publish, then SaveChanges again? No, breaks atomicity.
                                // Option B: Use Guid for Email Id. (Easiest for distributed systems).
                                // Option C: Rely on EF Core's behavior. Postgres supports returning ID on insert.
                                // But the Outbox message is inserted *in the same transaction*. 
                                // MassTransit needs the message *payload* at publish time.
                                // 
                                // If we use "Hi-Lo" or Client-side ID generation (Guid), we are safe.
                                // The plan said "Id (BigInt PK)".
                                // 
                                // Let's check if we can switch to Guid or HiLo. 
                                // Or, we can use `HiLo` sequence so we can pre-generate ID.
                                // 
                                // Alternative: publish *after* SaveChanges?
                                // NO. That defeats the Outbox purpose. We want DB write + Outbox write in ONE transaction.
                                // 
                                // Correct Pattern for Auto-Inc PK + Outbox:
                                // EF Core can populate the ID *before* sending the layout command to DB if using HiLo.
                                // If using Identity, it executes INSERT to get ID. 
                                // But the Outbox message also needs INSERT.
                                // 
                                // Let's change Email.Id to Guid. It's much safer for distributed systems anyway.
                                // I will update `Email.cs` in Shared.
                                
            UserId = user.Id
        });

        await _dbContext.SaveChangesAsync();

        return Accepted(new { EmailId = email.Id, Status = "Queued" });
    }
}
