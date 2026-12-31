namespace ZZApp.Web.Models;

public class ConsentViewModel
{
    /// <summary>Name the client gave itself when it registered; not verified.</summary>
    public string ClientName { get; set; } = string.Empty;

    /// <summary>Host the browser returns to after the decision; this one is checked against the allowed hosts at registration.</summary>
    public string RedirectHost { get; set; } = string.Empty;

    /// <summary>The authorization request, to send again with the decision.</summary>
    public List<KeyValuePair<string, string>> Parameters { get; set; } = [];
}
