namespace DragoAnt.MonoRepo.Tests;

/// <summary>The switch in one repository's Directory.Build.props, which other checkouts do not read.</summary>
public sealed class RepositorySwitchTests(Feed feed)
{
    [Fact]
    public void It_says_how_to_switch_the_rest_of_the_chain()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../core", "../lib", "--at", "..");
        w.Tool("app", "install");
        w.Write("app/Directory.Build.props", "<Project><PropertyGroup><DA_MonoRepoEnabled>true</DA_MonoRepoEnabled></PropertyGroup></Project>");
        Assert.Contains("da-monorepo enable --at", w.Dotnet("app", "build", "App"));
        var plain = w.Tool("app", "status", "../lib/Acme.Lib/Acme.Lib.csproj").Split("built with plain dotnet")[1];
        Assert.Contains("nothing", plain);
        w.Tool("app", "enable", "--at", "..");
        Assert.DoesNotContain("DAMR", w.Dotnet("app", "build", "App"));
        Assert.Equal("lib-source+core-source", w.RunApp());
    }
}
