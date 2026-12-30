namespace DragoAnt.MonoRepo.Tests;

/// <summary>No package leaves a build with the switch on.</summary>
public sealed class PackTests(Feed feed)
{
    [Fact]
    public void Nothing_is_packed_with_the_switch_on()
    {
        using var w = new Workspace(feed);
        w.Tool("lib", "add", "../core", "--at", ".");
        Assert.Contains("error DAMR004", w.ToolFails(1, "lib", "dotnet", "pack", "Acme.Lib"));
        Assert.Contains("error DAMR004", w.ToolFails(1, "lib", "dotnet", "pack", "../core/Acme.Core"));
        w.Tool("lib", "dotnet", "pack", "Acme.Lib", "-p:DA_MonoRepoEnabled=false");
    }

    [Fact]
    public void A_project_without_a_listed_package_still_packs_on_build()
    {
        using var w = new Workspace(feed);
        w.Write("alone/Alone.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework><GeneratePackageOnBuild>true</GeneratePackageOnBuild></PropertyGroup></Project>");
        w.Tool(".", "add", "core", "--at", ".");
        w.Tool(".", "dotnet", "build", "alone");
        Assert.Single(Directory.GetFiles(w.At("alone/bin"), "*.nupkg", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_project_that_packs_on_build_still_builds()
    {
        using var w = new Workspace(feed);
        w.Write("core/Directory.Build.props", "<Project><PropertyGroup><GeneratePackageOnBuild>true</GeneratePackageOnBuild></PropertyGroup></Project>");
        w.WriteApp();
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp());
    }

    [Theory]
    [InlineData("lib/Acme.Lib")]
    [InlineData("core/Acme.Core")]
    public void What_a_source_build_left_is_not_packed_by_a_plain_dotnet_pack(string project)
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool(".", "dotnet", "build", "lib/Acme.Lib", "-c", "Release");

        Assert.Contains("error DAMR004", w.DotnetFails(".", "pack", project, "--no-build", "-o", "out"));

        // An ordinary build, or a pack that builds, puts it right.
        w.Dotnet(".", "pack", project, "-o", "out");
        w.Dotnet(".", "pack", project, "--no-build", "-o", "out");
    }
}
