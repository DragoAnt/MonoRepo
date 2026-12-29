namespace DragoAnt.MonoRepo.Tests;

/// <summary>Packages compiled against a version the checkout does not have.</summary>
public sealed class AssemblyVersionTests(Feed feed)
{
    [Fact]
    public void A_package_that_is_not_switched_runs_with_a_lower_source_version()
    {
        using var w = new Workspace(feed);
        w.WriteApp(packages: "Acme.Lib;Acme.Core");
        w.Tool("app", "add", "../core", "--at", ".");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-package+core-source", w.RunApp());
    }
}
