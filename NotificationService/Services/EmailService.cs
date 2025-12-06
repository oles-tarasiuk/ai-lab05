using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using NotificationService.Helpers;
using NotificationService.Models;

namespace NotificationService.Services;

public class EmailService(IOptions<EmailSettings> settings, ILogger<EmailService> logger)
{
    private readonly EmailSettings _settings = settings.Value;

    public async Task SendAsync(EmailRequest request)
    {
        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(_settings.FromName, _settings.FromEmail));
        email.To.Add(MailboxAddress.Parse(request.To));
        email.Subject = request.Subject;

        var builder = new BodyBuilder();
        
        if (request.IsHtml)
            builder.HtmlBody = request.Body;
        else
            builder.TextBody = request.Body;

        if (request.Attachments != null)
        {
            foreach (var file in request.Attachments.Where(File.Exists))
            {
                await builder.Attachments.AddAsync(file);
            }
        }

        email.Body = builder.ToMessageBody();

        using var smtp = new SmtpClient();
        try
        {
            smtp.ServerCertificateValidationCallback = (s, c, h, e) => true;

            await smtp.ConnectAsync(_settings.SmtpServer, _settings.SmtpPort, SecureSocketOptions.Auto);
            
            if (!string.IsNullOrEmpty(_settings.Username))
            {
                await smtp.AuthenticateAsync(_settings.Username, _settings.Password);
            }

            await smtp.SendAsync(email);
            logger.LogInformation("Email sent to {To}", request.To);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email to {To}", request.To);
        }
        finally
        {
            await smtp.DisconnectAsync(true);
        }
    }
}