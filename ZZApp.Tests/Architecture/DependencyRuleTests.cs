using System.Xml.Linq;
using NetArchTest.Rules;
using ZZApp.Application.Assets;
using ZZApp.Domain;
using ZZApp.Web.Controllers;

namespace ZZApp.Tests.Architecture;

public class DependencyRuleTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    [Fact]
    public void Domain_depends_on_nothing_else()
    {
        var result = Types.InAssembly(typeof(Asset).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "ZZApp.Application", "ZZApp.Infrastructure", "ZZApp.Web", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        AssertNoOffenders(result);
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_web()
    {
        var result = Types.InAssembly(typeof(IAssetRepository).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "ZZApp.Infrastructure", "ZZApp.Web", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        AssertNoOffenders(result);
    }

    [Fact]
    public void Controllers_do_not_touch_persistence()
    {
        var result = Types.InAssembly(typeof(HomeController).Assembly)
            .That()
            .ResideInNamespace("ZZApp.Web.Controllers")
            .ShouldNot()
            .HaveDependencyOn("ZZApp.Infrastructure.Persistence")
            .GetResult();

        AssertNoOffenders(result);
    }

    [Fact]
    public void Domain_project_has_no_package_references()
    {
        var project = XDocument.Load(Path.Combine(RepositoryRoot, "ZZApp.Domain", "ZZApp.Domain.csproj"));

        Assert.Empty(project.Descendants("PackageReference"));
    }

    [Fact]
    public void Application_project_references_only_the_domain_and_the_two_abstraction_packages()
    {
        var project = XDocument.Load(Path.Combine(RepositoryRoot, "ZZApp.Application", "ZZApp.Application.csproj"));

        var packages = project.Descendants("PackageReference").Select(p => p.Attribute("Include")!.Value);
        var projects = project.Descendants("ProjectReference").Select(p => Path.GetFileName(p.Attribute("Include")!.Value.Replace('\\', '/')));

        Assert.All(packages, package => Assert.Contains(
            package,
            new[] { "Microsoft.Extensions.Logging.Abstractions", "Microsoft.Extensions.DependencyInjection.Abstractions" }));
        Assert.Equal(["ZZApp.Domain.csproj"], projects);
    }

    [Fact]
    public void No_project_references_the_old_logic_project()
    {
        var files = Directory.EnumerateFiles(RepositoryRoot, "*.csproj", SearchOption.AllDirectories)
            .Append(Path.Combine(RepositoryRoot, "ZZApp.sln"))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                           && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

        var offenders = files.Where(file => File.ReadAllText(file).Contains("MyFinances.Logic")).ToList();

        Assert.Empty(offenders);
    }

    private static void AssertNoOffenders(TestResult result) =>
        Assert.True(result.IsSuccessful, "Offending types: " + string.Join(", ", result.FailingTypeNames ?? []));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ZZApp.sln")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("ZZApp.sln not found above the test output folder.");
    }
}
