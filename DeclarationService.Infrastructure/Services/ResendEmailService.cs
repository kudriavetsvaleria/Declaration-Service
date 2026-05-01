using DeclarationService.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Resend;

namespace DeclarationService.Infrastructure.Services;

public class ResendEmailService : IEmailService
{
    private readonly IResend _resend;
    private readonly string _fromAddress;
    private readonly string _frontendUrl;

    public ResendEmailService(IResend resend, IConfiguration configuration)
    {
        _resend = resend;
        _fromAddress = configuration["Email:FromAddress"] ?? "noreply@declarationservice.app";
        _frontendUrl = configuration["Email:FrontendUrl"] ?? "http://localhost:5173";
    }

    public async Task SendVerificationEmailAsync(string toEmail, string toName, string verificationToken, CancellationToken ct)
    {
        var verifyUrl = $"{_frontendUrl}/verify-email/{verificationToken}";

        var message = new EmailMessage();
        message.From = _fromAddress;
        message.To.Add(toEmail);
        message.Subject = "Підтвердіть вашу електронну пошту — Declaration Service";
        message.HtmlBody = BuildVerificationEmailHtml(toName, verifyUrl);

        await _resend.EmailSendAsync(message);
    }

    public async Task SendPasswordResetEmailAsync(string toEmail, string toName, string resetToken, CancellationToken ct)
    {
        var resetUrl = $"{_frontendUrl}/reset-password/{resetToken}";

        var message = new EmailMessage();
        message.From = _fromAddress;
        message.To.Add(toEmail);
        message.Subject = "Відновлення паролю — Declaration Service";
        message.HtmlBody = BuildPasswordResetEmailHtml(toName, resetUrl);

        await _resend.EmailSendAsync(message);
    }

    private static string BuildVerificationEmailHtml(string name, string verifyUrl) => $"""
        <!DOCTYPE html>
        <html lang="uk">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>Підтвердження email</title>
        </head>
        <body style="margin:0;padding:0;background:#06101f;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;">
          <table width="100%" cellpadding="0" cellspacing="0" style="background:#06101f;min-height:100vh;">
            <tr><td align="center" style="padding:48px 16px;">
              <table width="100%" style="max-width:520px;background:rgba(255,255,255,0.035);border:1px solid rgba(255,255,255,0.08);border-radius:16px;overflow:hidden;">
                <!-- Header -->
                <tr>
                  <td style="background:rgba(37,99,235,0.12);border-bottom:1px solid rgba(37,99,235,0.18);padding:28px 36px;">
                    <table cellpadding="0" cellspacing="0">
                      <tr>
                        <td style="background:rgba(37,99,235,0.18);border:1px solid rgba(37,99,235,0.3);border-radius:8px;width:36px;height:36px;text-align:center;vertical-align:middle;">
                          <span style="color:#60a5fa;font-size:18px;">&#x1F4C4;</span>
                        </td>
                        <td style="padding-left:10px;">
                          <span style="color:#f1f5f9;font-weight:800;font-size:16px;letter-spacing:-0.025em;">Declaration Service</span>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
                <!-- Body -->
                <tr>
                  <td style="padding:36px 36px 28px;">
                    <h1 style="margin:0 0 12px;color:#f1f5f9;font-size:22px;font-weight:700;letter-spacing:-0.02em;">Підтвердіть вашу пошту</h1>
                    <p style="margin:0 0 20px;color:rgba(148,163,184,0.85);font-size:15px;line-height:1.6;">
                      Привіт, {name}! Дякуємо за реєстрацію. Натисніть кнопку нижче, щоб підтвердити вашу адресу електронної пошти.
                    </p>
                    <a href="{verifyUrl}"
                       style="display:inline-block;padding:12px 28px;background:rgba(37,99,235,0.85);color:#f1f5f9;text-decoration:none;border-radius:10px;font-weight:600;font-size:14px;letter-spacing:-0.01em;">
                      Підтвердити email
                    </a>
                    <p style="margin:24px 0 0;color:rgba(148,163,184,0.55);font-size:12px;line-height:1.6;">
                      Посилання дійсне протягом 24 годин. Якщо ви не реєструвалися — проігноруйте цей лист.
                    </p>
                    <p style="margin:8px 0 0;color:rgba(148,163,184,0.40);font-size:11px;word-break:break-all;">
                      Або скопіюйте посилання: {verifyUrl}
                    </p>
                  </td>
                </tr>
                <!-- Footer -->
                <tr>
                  <td style="padding:16px 36px;border-top:1px solid rgba(255,255,255,0.06);">
                    <p style="margin:0;color:rgba(148,163,184,0.35);font-size:11px;">&copy; 2025 Declaration Service. Усі права захищені.</p>
                  </td>
                </tr>
              </table>
            </td></tr>
          </table>
        </body>
        </html>
        """;

    private static string BuildPasswordResetEmailHtml(string name, string resetUrl) => $"""
        <!DOCTYPE html>
        <html lang="uk">
        <head>
          <meta charset="UTF-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>Відновлення паролю</title>
        </head>
        <body style="margin:0;padding:0;background:#06101f;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;">
          <table width="100%" cellpadding="0" cellspacing="0" style="background:#06101f;min-height:100vh;">
            <tr><td align="center" style="padding:48px 16px;">
              <table width="100%" style="max-width:520px;background:rgba(255,255,255,0.035);border:1px solid rgba(255,255,255,0.08);border-radius:16px;overflow:hidden;">
                <!-- Header -->
                <tr>
                  <td style="background:rgba(37,99,235,0.12);border-bottom:1px solid rgba(37,99,235,0.18);padding:28px 36px;">
                    <table cellpadding="0" cellspacing="0">
                      <tr>
                        <td style="background:rgba(37,99,235,0.18);border:1px solid rgba(37,99,235,0.3);border-radius:8px;width:36px;height:36px;text-align:center;vertical-align:middle;">
                          <span style="color:#60a5fa;font-size:18px;">&#x1F4C4;</span>
                        </td>
                        <td style="padding-left:10px;">
                          <span style="color:#f1f5f9;font-weight:800;font-size:16px;letter-spacing:-0.025em;">Declaration Service</span>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
                <!-- Body -->
                <tr>
                  <td style="padding:36px 36px 28px;">
                    <h1 style="margin:0 0 12px;color:#f1f5f9;font-size:22px;font-weight:700;letter-spacing:-0.02em;">Відновлення паролю</h1>
                    <p style="margin:0 0 20px;color:rgba(148,163,184,0.85);font-size:15px;line-height:1.6;">
                      Привіт, {name}! Ми отримали запит на відновлення паролю для вашого акаунту. Натисніть кнопку нижче, щоб встановити новий пароль.
                    </p>
                    <a href="{resetUrl}"
                       style="display:inline-block;padding:12px 28px;background:rgba(37,99,235,0.85);color:#f1f5f9;text-decoration:none;border-radius:10px;font-weight:600;font-size:14px;letter-spacing:-0.01em;">
                      Відновити пароль
                    </a>
                    <p style="margin:24px 0 0;color:rgba(148,163,184,0.55);font-size:12px;line-height:1.6;">
                      Посилання дійсне протягом 1 години. Якщо ви не робили цей запит — просто проігноруйте цей лист, ваш пароль залишиться без змін.
                    </p>
                    <p style="margin:8px 0 0;color:rgba(148,163,184,0.40);font-size:11px;word-break:break-all;">
                      Або скопіюйте посилання: {resetUrl}
                    </p>
                  </td>
                </tr>
                <!-- Footer -->
                <tr>
                  <td style="padding:16px 36px;border-top:1px solid rgba(255,255,255,0.06);">
                    <p style="margin:0;color:rgba(148,163,184,0.35);font-size:11px;">&copy; 2025 Declaration Service. Усі права захищені.</p>
                  </td>
                </tr>
              </table>
            </td></tr>
          </table>
        </body>
        </html>
        """;
}
