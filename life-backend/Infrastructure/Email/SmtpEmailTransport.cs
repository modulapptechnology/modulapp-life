using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace Life.Infrastructure.Email;

public sealed class SmtpEmailTransport(SmtpOptions smtp) : IEmailTransport
{
    public static MailMessage CreateMessage(SmtpOptions smtp, string to, RenderedEmail email)
    {
        ArgumentNullException.ThrowIfNull(smtp);
        ArgumentNullException.ThrowIfNull(email);

        var message = new MailMessage(new MailAddress(smtp.FromAddress, smtp.FromName), new MailAddress(to))
        {
            Subject = email.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = email.TextBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false,
        };

        message.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(email.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

        return message;
    }

    public async Task SendAsync(string to, RenderedEmail email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(smtp.Host) || string.IsNullOrWhiteSpace(smtp.FromAddress))
        {
            throw new InvalidOperationException(
                $"The settings '{SmtpOptions.SectionName}:Host' and '{SmtpOptions.SectionName}:FromAddress' "
                    + "are required to send emails.");
        }

        using var message = CreateMessage(smtp, to, email);
        using var client = new SmtpClient(smtp.Host, smtp.Port) { EnableSsl = smtp.EnableSsl };

        if (!string.IsNullOrWhiteSpace(smtp.UserName))
        {
            client.Credentials = new NetworkCredential(smtp.UserName, smtp.Password);
        }

        await client.SendMailAsync(message, cancellationToken);
    }
}
