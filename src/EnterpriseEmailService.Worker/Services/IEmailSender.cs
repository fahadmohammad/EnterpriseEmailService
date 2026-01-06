using EnterpriseEmailService.Shared.Entities;

namespace EnterpriseEmailService.Worker.Services;

public interface IEmailSender
{
    Task SendAsync(Email email, CancellationToken cancellationToken);
}
