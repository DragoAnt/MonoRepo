namespace DragoAnt.MonoRepo.Tests;

/// <summary>Packages that come only through another package.</summary>
public sealed class TransitivePackageTests(Feed feed)
{
    [Fact]
    public void A_package_behind_another_package_is_reported_and_attach_switches_it()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../core", "--at", ".");
        var output = w.Tool("app", "dotnet", "build", "App");
        Assert.Contains("warning DAMR003", output);
        Assert.Contains("da-monorepo attach Acme.Core --to App", output);
        Assert.Equal("lib-package+core-package", w.RunApp());
        Assert.DoesNotContain("DAMR003", w.Tool("app", "dotnet", "build", "App", "-p:NoWarn=DAMR003"));

        w.Tool("app", "attach", "Acme.Core", "--to", "App", "--at", ".");
        Assert.DoesNotContain("DAMR", w.Tool("app", "dotnet", "build", "App"));
        Assert.Equal("lib-package+core-source", w.RunApp());
    }
}
