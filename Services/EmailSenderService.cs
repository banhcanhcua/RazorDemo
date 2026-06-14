using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace RazorDemo.Services;

public class EmailSenderService
{
    private readonly EmailOptions _emailOptions;

    public EmailSenderService(IOptions<EmailOptions> emailOptions)
    {
        _emailOptions = emailOptions.Value;
    }

    public bool CanSendEmails => IsSmtpConfigured();

    public async Task SendPasswordResetCodeAsync(string recipientEmail, string username, string verificationCode)
    {
        var subject = "Ma xac minh dat lai mat khau RazorDemo";
        var body = $"Xin chao {username},\n\nMa xac minh dat lai mat khau cua ban la: {verificationCode}\nMa co hieu luc trong 10 phut.\n\nNeu ban khong thuc hien yeu cau nay, vui long doi mat khau va bo qua email.";
        await SendEmailAsync(recipientEmail, subject, body);
    }

    public async Task SendEmailAsync(string recipientEmail, string subject, string body)
    {
        if (!IsSmtpConfigured())
        {
            throw new InvalidOperationException("Chua cau hinh SMTP de gui email. Vui long cap nhat phan Email trong appsettings hoac bien moi truong.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(_emailOptions.FromEmail, _emailOptions.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false
        };
        message.To.Add(recipientEmail);

        using var client = new SmtpClient(_emailOptions.SmtpHost, _emailOptions.SmtpPort)
        {
            EnableSsl = _emailOptions.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_emailOptions.SmtpUsername, _emailOptions.SmtpPassword)
        };

        await client.SendMailAsync(message);
    }

    private bool IsSmtpConfigured()
    {
        return !string.IsNullOrWhiteSpace(_emailOptions.SmtpHost)
            && !string.IsNullOrWhiteSpace(_emailOptions.SmtpUsername)
            && !string.IsNullOrWhiteSpace(_emailOptions.SmtpPassword)
            && !string.IsNullOrWhiteSpace(_emailOptions.FromEmail);
    }
}