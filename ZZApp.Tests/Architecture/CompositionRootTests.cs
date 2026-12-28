using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZZApp.Application;
using ZZApp.Application.Common;
using ZZApp.Domain;
using ZZApp.Infrastructure;
using ZZApp.Infrastructure.Persistence;
using ZZApp.Web.Controllers;

namespace ZZApp.Tests.Architecture;

public class CompositionRootTests
{
    private static ServiceCollection Services()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=(localdb)\\MSSQLLocalDB;Database=ZZApp_NotUsed;Integrated Security=True"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(new MarketHours(new TimeSpan(14, 30, 0), new TimeSpan(21, 0, 0)));
        services.AddApplication();
        services.AddInfrastructure(configuration);
        return services;
    }

    [Fact]
    public void Every_registered_service_can_be_built()
    {
        using var provider = Services().BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        Assert.NotNull(provider.GetRequiredService<IClock>());
    }

    [Fact]
    public void Everything_the_controllers_ask_for_from_application_and_domain_is_registered()
    {
        var registered = Services().Select(descriptor => descriptor.ServiceType).ToHashSet();

        var needed = typeof(HomeController).Assembly.GetTypes()
            .Where(type => typeof(Controller).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .Where(type => type.Namespace is not null
                           && (type.Namespace.StartsWith("ZZApp.Application") || type.Namespace.StartsWith("ZZApp.Domain")))
            .Distinct()
            .ToList();

        Assert.NotEmpty(needed);
        Assert.Empty(needed.Where(type => !registered.Contains(type)).Select(type => type.FullName));
    }

    [Fact]
    public void Every_use_case_class_is_registered()
    {
        var registered = Services().Select(descriptor => descriptor.ServiceType).ToHashSet();

        var useCases = typeof(ZZApp.Application.Assets.IAssetRepository).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsPublic: true }
                           && type.GetMethods().Any(method => method.Name.EndsWith("Async") && method.DeclaringType == type)
                           && type.GetConstructors().Any(constructor => constructor.GetParameters().Length > 0))
            .ToList();

        Assert.NotEmpty(useCases);
        Assert.Empty(useCases.Where(type => !registered.Contains(type)).Select(type => type.FullName));
    }
}
