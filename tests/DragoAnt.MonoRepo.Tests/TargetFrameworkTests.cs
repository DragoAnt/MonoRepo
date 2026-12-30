namespace DragoAnt.MonoRepo.Tests;

/// <summary>A consumer whose target framework the source does not have.</summary>
public sealed class TargetFrameworkTests(Feed feed)
{
    [Fact]
    public void It_keeps_the_package_where_the_source_does_not_fit_and_takes_it_where_it_does()
    {
        using var w = new Workspace(feed);
        w.WriteApp(packages: "Acme.Core");
        w.Tool("app", "add", "../core", "--at", ".");
        string Items(string framework) => w.Tool("app", "dotnet", "msbuild", "App", "-getItem:DA_MonoRepoSwapped", "-getItem:DA_MonoRepoUnfit", "-getItem:PackageReference", $"-p:TargetFramework={framework}");
        var old = Items("net8.0");
        Assert.DoesNotContain("DA_MonoRepoProject", old);
        Assert.Contains("\"Version\": \"2.0.0\"", old);

        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<TargetFrameworks>", "<TargetFrameworks>netstandard2.0;"));
        w.Tool("app", "sync", "--at", ".");
        Assert.Contains("DA_MonoRepoProject", Items("net8.0"));
        Assert.Contains("DA_MonoRepoProject", Items("net48"));
        Assert.DoesNotContain("DA_MonoRepoProject", Items("net45"));
    }

    [Theory]
    [InlineData("net10.0,net8.0,netstandard2.1,netstandard2.0,net48,net472", "net8.0;net472;netstandard2.0")]
    [InlineData("net9.0,", "net9.0")]
    [InlineData("net10.0,net10.0-windows", "net10.0")]
    [InlineData("net8.0-windows,net10.0", "")]
    [InlineData("net10.0-windows", "")]
    [InlineData("$(Mine)", "")]
    public void Only_the_lowest_of_a_family_is_kept(string all, string lowest) => Assert.Equal(lowest, SourceScan.LowestFrameworks(all));
}
