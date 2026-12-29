using System.Net.Http.Json;
using ZZApp.Application.Common;

namespace ZZApp.Infrastructure.Email;

public sealed class BrevoEmailSender(HttpClient httpClient, BrevoOptions options) : IEmailSender
{
    private const string Endpoint = "https://api.brevo.com/v3/smtp/email";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.ApiKey) && !string.IsNullOrWhiteSpace(options.SenderEmail);

    public async Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken ct)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Brevo is not configured: set Brevo:ApiKey and Brevo:SenderEmail.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new
            {
                sender = new { name = options.SenderName, email = options.SenderEmail },
                to = new[] { new { email = toEmail, name = string.IsNullOrWhiteSpace(toName) ? toEmail : toName } },
                subject,
                htmlContent = htmlBody
            })
        };
        request.Headers.Add("api-key", options.ApiKey);

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var reason = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Brevo rejected the email ({(int)response.StatusCode}): {reason}");
        }
    }
}
