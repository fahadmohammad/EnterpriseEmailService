namespace EnterpriseEmailService.Shared.Entities;

public enum EmailStatus
{
    Pending = 0,
    Processing = 1,
    Sent = 2,
    Failed = 3,
    RetryPending = 4
}

public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int CreditsBalance { get; set; }
}

public class Email
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string To { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public EmailStatus Status { get; set; }
    public DateTime? LastHeartbeat { get; set; }
    public int RetryCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();
}

public class Attachment
{
    public Guid Id { get; set; }
    public Guid EmailId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}
