using System.Net.Mail;
using Microsoft.AspNetCore.Identity.UI.Services;
namespace RaWMVC.Services;
public sealed class RawMailpitSender(IWebHostEnvironment environment) : IEmailSender
{
    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("Local email is Development only.");
        using var client = new SmtpClient("127.0.0.1", 1025) { EnableSsl = false, UseDefaultCredentials = false, Timeout = 10000 };
        using var message = new MailMessage("no-reply@raw.test", email, subject, htmlMessage) { IsBodyHtml = true };
        await client.SendMailAsync(message);
    }
}
