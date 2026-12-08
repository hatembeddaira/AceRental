namespace AceRental.Domain.Common
{
    public record EmailAttachment(string FileName, byte[] Content, string ContentType);

    /// <summary>Envoi d'e-mails transactionnels (devis, notifications…).</summary>
    public interface IEmailSender
    {
        Task SendAsync(
            string to,
            string subject,
            string htmlBody,
            IReadOnlyCollection<EmailAttachment>? attachments = null,
            CancellationToken cancellationToken = default);
    }
}
