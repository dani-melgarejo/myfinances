using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ZZApp.Tests.Support;

namespace ZZApp.Tests.Web;

public class HomeControllerTests : IDisposable
{
    private readonly SqlServerFixture _fixture = new();
    private readonly WebApplicationFactory<Program> _factory;

    public HomeControllerTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _fixture.ConnectionString);
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
    }

    [Fact]
    public async Task Home_welcomes_the_user_without_the_lists_that_look_like_shortcuts()
    {
        var client = TestClients.Create(_factory);
        await client.RegisterAsync();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/"));

        Assert.Contains("Bienvenido a ZZ Portfolio Manager", html);
        Assert.DoesNotContain("Acceso Rápido", html);
        Assert.DoesNotContain("Reportes y Análisis", html);
        Assert.DoesNotContain("info-card", html);
    }
}
