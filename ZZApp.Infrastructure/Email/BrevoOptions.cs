namespace ZZApp.Infrastructure.Email;

/// <summary>Settings of the Brevo account that sends the application's mail.</summary>
public sealed record BrevoOptions(string? ApiKey, string? SenderEmail, string? SenderName);
