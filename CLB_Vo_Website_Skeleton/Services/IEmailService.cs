namespace CLBVo.Services;

public interface IEmailService
{
    Task SendEmailAsync(string recipientEmail, string subject, string body, CancellationToken cancellationToken = default);
}
