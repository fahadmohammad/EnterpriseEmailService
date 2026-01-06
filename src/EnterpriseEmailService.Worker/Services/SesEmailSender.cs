using Amazon.SimpleEmail;
using Amazon.SimpleEmail.Model;
using EnterpriseEmailService.Shared.Entities;
using Microsoft.Extensions.Configuration;

namespace EnterpriseEmailService.Worker.Services;

public class SesEmailSender : IEmailSender
{
    private readonly IAmazonSimpleEmailService _sesClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SesEmailSender> _logger;

    public SesEmailSender(IAmazonSimpleEmailService sesClient, IConfiguration configuration, ILogger<SesEmailSender> logger)
    {
        _sesClient = sesClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendAsync(Email email, CancellationToken cancellationToken)
    {
        var fromAddress = _configuration["Ses:FromEmail"] ?? throw new InvalidOperationException("Ses:FromEmail is not configured.");
        var fromName = _configuration["Ses:FromName"] ?? "Enterprise Email";

        var sendRequest = new SendEmailRequest
        {
            Source = $"{fromName} <{fromAddress}>",
            Destination = new Destination
            {
                ToAddresses = new List<string> { email.To }
            },
            Message = new Message
            {
                Subject = new Content { Data = email.Subject },
                Body = new Body
                {
                    Html = new Content { Data = email.Body }
                }
            }
        };

        try
        {
            _logger.LogInformation("Sending email to {To} via AWS SES...", email.To);
            var response = await _sesClient.SendEmailAsync(sendRequest, cancellationToken);
            _logger.LogInformation("Email sent successfully. MessageId: {MessageId}", response.MessageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email via AWS SES.");
            throw;
        }
    }
}
