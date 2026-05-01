namespace DeclarationService.Application.Abstractions;

public interface IEmailService
{
    Task SendVerificationEmailAsync(string toEmail, string toName, string verificationToken, CancellationToken ct);
    Task SendPasswordResetEmailAsync(string toEmail, string toName, string resetToken, CancellationToken ct);
}
