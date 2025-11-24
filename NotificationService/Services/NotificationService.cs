using NotificationManager.Models;

namespace NotificationManager.Services;

public class NotificationService(EmailService emailService)
{
    public async Task SendEmailAsync(EmailRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.To))
        {
            throw new Exception("Email address can't be empty");
        }

        if (string.IsNullOrWhiteSpace(request.Subject))
        {
            throw new Exception("Subject can't be empty");
        }

        await emailService.SendAsync(request);
    }
}