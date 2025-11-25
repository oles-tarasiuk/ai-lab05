using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using NotificationService.Helpers;
using NotificationService.Models;

namespace NotificationService.Services;

public class EmailService(IOptions<EmailSettings> settings)
{
    private readonly EmailSettings _settings = settings.Value;

    public async Task SendAsync(EmailRequest request)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(_settings.FromEmail, _settings.FromName),
            Subject = request.Subject,
            Body = request.Body,
            IsBodyHtml = request.IsHtml,
        };

        message.To.Add(request.To);

        if (!string.IsNullOrEmpty(request.Cc))
            message.CC.Add(request.Cc);

        if (!string.IsNullOrEmpty(request.Bcc))
            message.Bcc.Add(request.Bcc);

        if (request.Attachments != null)
        {
            foreach (var attachment in request.Attachments.Where(File.Exists))
            {
                message.Attachments.Add(new Attachment(attachment));
            }
        }

        using var smtpClient = new SmtpClient(_settings.SmtpServer, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.Username, _settings.Password)
        };

        await smtpClient.SendMailAsync(message);
    }
}