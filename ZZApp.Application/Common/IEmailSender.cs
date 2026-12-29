namespace ZZApp.Application.Common;

public interface IEmailSender
{
    /// <summary>Whether the sender has the settings it needs to deliver mail.</summary>
    bool IsConfigured { get; }

    /// <summary>Sends one HTML email; throws when the mail service does not accept it.</summary>
    Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct);
}
