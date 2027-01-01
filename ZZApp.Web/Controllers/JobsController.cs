using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZZApp.Application.Possessions;

namespace ZZApp.Web.Controllers;

/// <summary>
/// Work an external scheduler starts, with no user signed in. The caller proves who it is with the key configured
/// under <c>Jobs:Key</c>, sent in the <c>X-Job-Key</c> header; while no key is configured the endpoints do not exist.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[Route("jobs")]
public class JobsController(RefreshAllPortfolios refreshAllPortfolios, IConfiguration configuration) : Controller
{
    public const string KeyHeader = "X-Job-Key";
    public const string KeySetting = "Jobs:Key";

    // The scheduler calls several times a day; two refreshes at once would rebuild the same possessions twice.
    private static readonly SemaphoreSlim RefreshRunning = new(1, 1);

    /// <summary>Brings every user's portfolio up to date when the market day is over; see <see cref="RefreshAllPortfolios"/> for when a call does nothing.</summary>
    [HttpPost("refresh-portfolios")]
    public async Task<IActionResult> RefreshPortfolios()
    {
        var expectedKey = configuration[KeySetting];
        if (string.IsNullOrWhiteSpace(expectedKey))
            return NotFound();

        if (!SameKey(Request.Headers[KeyHeader].ToString(), expectedKey))
            return Unauthorized();

        if (!await RefreshRunning.WaitAsync(TimeSpan.Zero))
            return Conflict(new { error = "Ya hay una actualización en curso." });

        try
        {
            // Not the request's token: a caller that stops waiting must not leave the refresh half done.
            var result = await refreshAllPortfolios.ExecuteAsync(CancellationToken.None);
            return Json(new
            {
                refreshed = result.Refreshed,
                dataDate = result.DataDate?.ToString("yyyy-MM-dd"),
                users = result.Users
            });
        }
        finally
        {
            RefreshRunning.Release();
        }
    }

    private static bool SameKey(string received, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(expected));
}
