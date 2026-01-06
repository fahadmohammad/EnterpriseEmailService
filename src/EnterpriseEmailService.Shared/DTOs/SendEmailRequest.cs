namespace EnterpriseEmailService.Shared.DTOs;

public class SendEmailRequest
{
    public string To { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    // Base64 encoded attachments or similar could be handled here, 
    // but for the MVP we might just assume plain text or implement a robust upload mechanism.
    // For now, let's keep it simple.
    public List<AttachmentDto> Attachments { get; set; } = new();
}

public class AttachmentDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public byte[] Content { get; set; } = Array.Empty<byte>();
}
