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
}
