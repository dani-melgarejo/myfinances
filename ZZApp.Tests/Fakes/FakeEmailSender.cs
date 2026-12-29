using ZZApp.Application.Common;

namespace ZZApp.Tests.Fakes;

public sealed class FakeEmailSender : IEmailSender
{
    public sealed record Email(string ToEmail, string ToName, string Subject, string HtmlBody);

    public bool IsConfigured { get; set; } = true;

    public Exception? FailWith { get; set; }

    public List<Email> Sent { get; } = [];

    public Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct)
    {
        if (FailWith != null)
        {
            throw FailWith;
        }

        Sent.Add(new Email(toEmail, toName, subject, htmlBody));
        return Task.CompletedTask;
    }
}
