namespace EnterpriseEmailService.Shared.Messages;

public class SendEmailEvent
{
    public Guid EmailId { get; set; }
    public Guid UserId { get; set; }
}
