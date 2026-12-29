using System.Net;
using System.Text;
using System.Text.Json;
using ZZApp.Infrastructure.Email;

namespace ZZApp.Tests.Infrastructure;

public class BrevoEmailSenderTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        public string? SentBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            SentBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static readonly BrevoOptions Configured = new("test-key", "noreply@example.com", "ZZ Portfolio Manager");

    private static BrevoEmailSender Sender(StubHandler handler, BrevoOptions? options = null) =>
        new(new HttpClient(handler), options ?? Configured);

    [Fact]
    public async Task Sends_the_email_to_brevo_with_the_account_key()
    {
        var handler = new StubHandler(HttpStatusCode.Created, """{"messageId":"<1@smtp-relay.mailin.fr>"}""");

        await Sender(handler).SendAsync("ana@example.com", "Ana", "Reset your password", "<p>Hello</p>", default);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.brevo.com/v3/smtp/email", request.RequestUri?.ToString());
        Assert.Equal("test-key", Assert.Single(request.Headers.GetValues("api-key")));
        var json = JsonDocument.Parse(handler.SentBody!).RootElement;
        Assert.Equal("noreply@example.com", json.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("ZZ Portfolio Manager", json.GetProperty("sender").GetProperty("name").GetString());
        var to = Assert.Single(json.GetProperty("to").EnumerateArray());
        Assert.Equal("ana@example.com", to.GetProperty("email").GetString());
        Assert.Equal("Ana", to.GetProperty("name").GetString());
        Assert.Equal("Reset your password", json.GetProperty("subject").GetString());
        Assert.Equal("<p>Hello</p>", json.GetProperty("htmlContent").GetString());
    }

    [Fact]
    public async Task A_recipient_without_name_is_addressed_by_their_email()
    {
        var handler = new StubHandler(HttpStatusCode.Created, "{}");

        await Sender(handler).SendAsync("ana@example.com", " ", "Subject", "<p>Hello</p>", default);

        var to = Assert.Single(JsonDocument.Parse(handler.SentBody!).RootElement.GetProperty("to").EnumerateArray());
        Assert.Equal("ana@example.com", to.GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_rejection_from_brevo_throws_with_its_status_and_reason()
    {
        var handler = new StubHandler(HttpStatusCode.Unauthorized, """{"code":"unauthorized","message":"Key not found"}""");

        var error = await Assert.ThrowsAsync<HttpRequestException>(
            () => Sender(handler).SendAsync("ana@example.com", "Ana", "Subject", "<p>Hello</p>", default));

        Assert.Contains("401", error.Message);
        Assert.Contains("Key not found", error.Message);
        Assert.DoesNotContain("test-key", error.Message);
    }

    [Theory]
    [InlineData(null, "noreply@example.com")]
    [InlineData(" ", "noreply@example.com")]
    [InlineData("test-key", null)]
    [InlineData("test-key", "")]
    public async Task Without_key_or_sender_it_is_not_configured_and_sends_nothing(string? apiKey, string? senderEmail)
    {
        var handler = new StubHandler(HttpStatusCode.Created, "{}");
        var sender = Sender(handler, new BrevoOptions(apiKey, senderEmail, null));

        Assert.False(sender.IsConfigured);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendAsync("ana@example.com", "Ana", "Subject", "<p>Hello</p>", default));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void With_key_and_sender_it_is_configured()
    {
        Assert.True(Sender(new StubHandler(HttpStatusCode.Created, "{}")).IsConfigured);
    }
}
