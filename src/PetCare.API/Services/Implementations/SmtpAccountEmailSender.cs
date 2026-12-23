using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using PetCare.API.Exceptions;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class SmtpAccountEmailSender(IConfiguration configuration, ILogger<SmtpAccountEmailSender> logger)
    : IAccountEmailSender
{
    private readonly IConfigurationSection _settings = configuration.GetSection("AccountEmail");

    public void EnsureAvailable() => ReadSettings();

    public Task SendVerificationAsync(string email, string code, CancellationToken cancellationToken) =>
        SendAsync(email, "Xác minh email PetCare", code, cancellationToken);

    public Task SendPasswordResetAsync(string email, string code, CancellationToken cancellationToken) =>
        SendAsync(email, "Đặt lại mật khẩu PetCare", code, cancellationToken);

    private async Task SendAsync(string email, string subject, string code, CancellationToken cancellationToken)
    {
        var (host, port, from, timeoutSeconds) = ReadSettings();
        if (!MailAddress.TryCreate(email, out var recipient))
            throw new AccountEmailException("Account email could not be sent. Request a new code.",
                "ACCOUNT_EMAIL_DELIVERY_FAILED");

        using var message = CreateMessage(from, recipient, subject, code);
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            Credentials = string.IsNullOrEmpty(_settings["Username"])
                ? null
                : new NetworkCredential(_settings["Username"], _settings["Password"])
        };

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            await client.SendMailAsync(message, linked.Token);
        }
        catch (Exception error) when (error is OperationCanceledException or SmtpException)
        {
            // SMTP exceptions can include addresses and provider diagnostics. Log only classified outcomes.
            if (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Account email operation was canceled.");
                throw new OperationCanceledException(cancellationToken);
            }

            if (deadline.IsCancellationRequested)
            {
                logger.LogWarning("Account email SMTP timed out after {TimeoutSeconds}s.", timeoutSeconds);
                throw new AccountEmailException("Email delivery took too long. Request a new code.", "ACCOUNT_EMAIL_TIMEOUT");
            }

            if (error is not SmtpException smtp) throw;
            logger.LogWarning("Account email SMTP failure {Category}. Status {SmtpStatus}.",
                FailureCategory(smtp), (int)smtp.StatusCode);
            throw new AccountEmailException("Account email could not be sent. Request a new code.",
                "ACCOUNT_EMAIL_DELIVERY_FAILED");
        }
    }

    private static string FailureCategory(SmtpException error)
    {
        if (error.StatusCode == SmtpStatusCode.ClientNotPermitted || (int)error.StatusCode is 534 or 535 or 538)
            return "Authentication";

        if (error.InnerException is SocketException or IOException or AuthenticationException ||
            error.StatusCode is SmtpStatusCode.ServiceNotAvailable or SmtpStatusCode.MustIssueStartTlsFirst
                or SmtpStatusCode.GeneralFailure)
            return "ConnectionOrTls";

        return "DeliveryRejected";
    }

    private (string Host, int Port, MailAddress From, int TimeoutSeconds) ReadSettings()
    {
        var host = _settings["Host"];
        if (string.IsNullOrWhiteSpace(host) ||
            !MailAddress.TryCreate(_settings["From"], out var from) ||
            !int.TryParse(_settings["Port"] ?? "587", NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
            port is < 1 or > 65535 ||
            !int.TryParse(_settings["TimeoutSeconds"] ?? "30", NumberStyles.None, CultureInfo.InvariantCulture, out var timeout) ||
            timeout is < 1 or > 60)
        {
            logger.LogWarning("Account email SMTP configuration is missing or invalid.");
            throw new AccountEmailException("Account email is unavailable.", "ACCOUNT_EMAIL_UNAVAILABLE");
        }

        return (host, port, from, timeout);
    }

    private static MailMessage CreateMessage(MailAddress from, MailAddress recipient, string subject, string code)
    {
        const string slogan = "Chăm sóc yêu thương, mỗi ngày.";
        var lifetime = $"Mã có hiệu lực {AccountService.OtpLifetimeMinutes} phút kể từ khi cấp.";
        const string safety = "Không chia sẻ mã này với bất kỳ ai. Nếu bạn không yêu cầu mã, hãy bỏ qua email này.";
        var plain = $"{subject}\n\n{code}\n\n{lifetime}\n{safety}\n\nPetCare\n{slogan}";
        var html = $"""
            <!doctype html>
            <html lang="vi"><body style="margin:0;background:#FFF9F3;color:#172D24;font-family:Arial,sans-serif">
              <table role="presentation" width="100%" style="background:#FFF9F3"><tr><td align="center" style="padding:24px">
                <table role="presentation" width="100%" style="max-width:520px;background:#ffffff;border-radius:16px">
                  <tr><td style="padding:24px">
                    <p style="margin:0;color:#245B48;font-size:20px;font-weight:bold">PetCare</p>
                    <h1 style="color:#245B48;font-size:24px">{WebUtility.HtmlEncode(subject)}</h1>
                    <p style="padding:16px;background:#E6F4EE;color:#245B48;font-size:28px;font-weight:bold;letter-spacing:4px">{WebUtility.HtmlEncode(code)}</p>
                    <p>{WebUtility.HtmlEncode(lifetime)}</p>
                    <p>{safety}</p>
                    <p style="color:#245B48">{slogan}</p>
                  </td></tr>
                </table>
              </td></tr></table>
            </body></html>
            """;
        var message = new MailMessage(from, recipient)
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8
        };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(plain, Encoding.UTF8, "text/plain"));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, "text/html"));
        return message;
    }
}
