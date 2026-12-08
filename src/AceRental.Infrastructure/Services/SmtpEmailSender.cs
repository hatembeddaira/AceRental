using System.Net;
using System.Net.Mail;
using AceRental.Domain.Common;
using Microsoft.Extensions.Options;

namespace AceRental.Infrastructure.Services
{
    /// <summary>Paramètres SMTP (section "Smtp" de la configuration ; mot de passe à placer dans les secrets).</summary>
    public class SmtpOptions
    {
        public string? Host { get; set; }
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string? UserName { get; set; }
        public string? Password { get; set; }
        public string? FromAddress { get; set; }
        public string FromName { get; set; } = "ACE SOUND";
    }

    public class SmtpEmailSender : IEmailSender
    {
        private readonly SmtpOptions _options;

        public SmtpEmailSender(IOptions<SmtpOptions> options)
        {
            _options = options.Value;
        }

        public async Task SendAsync(
            string to,
            string subject,
            string htmlBody,
            IReadOnlyCollection<EmailAttachment>? attachments = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.FromAddress))
                throw new InvalidOperationException("L'envoi d'e-mails n'est pas configuré (section Smtp : Host et FromAddress).");

            using var message = new MailMessage
            {
                From = new MailAddress(_options.FromAddress, _options.FromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true,
            };
            message.To.Add(to);

            var streams = new List<MemoryStream>();
            try
            {
                foreach (var attachment in attachments ?? [])
                {
                    var stream = new MemoryStream(attachment.Content);
                    streams.Add(stream);
                    message.Attachments.Add(new Attachment(stream, attachment.FileName, attachment.ContentType));
                }

                using var client = new SmtpClient(_options.Host, _options.Port) { EnableSsl = _options.EnableSsl };
                if (!string.IsNullOrWhiteSpace(_options.UserName))
                    client.Credentials = new NetworkCredential(_options.UserName, _options.Password);

                await client.SendMailAsync(message, cancellationToken);
            }
            finally
            {
                streams.ForEach(stream => stream.Dispose());
            }
        }
    }
}
