namespace DragoAnt.MonoRepo.Tests;

/// <summary>What add finds in a checkout, and what it says it cannot take from source.</summary>
public sealed class ScanTests(Feed feed)
{
    const string Library = "<TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework>";

    [Fact]
    public void The_tool_asks_without_the_build_server_and_the_user_builds_as_set()
    {
        using var w = new Workspace(feed);
        w.Set("DOTNET_CLI_USE_MSBUILD_SERVER", "true");
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.$(DOTNET_CLI_USE_MSBUILD_SERVER)</PackageId>"));
        Assert.Contains("Acme.false", w.Tool(".", "add", "core", "--at", "."));
        Assert.Contains("Acme.true", w.Tool(".", "dotnet", "msbuild", "core/Acme.Core", "-getProperty:PackageId"));
    }

    [Fact]
    public void Packages_that_bring_more_than_a_project_can_stay_packages_and_tests_are_none()
    {
        using var w = new Workspace(feed);
        w.Write("repo/Extra/Extra.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Library}</PropertyGroup><ItemGroup><None Include=\"Other.dll\" Pack=\"true\" PackagePath=\"lib/net10.0\" /></ItemGroup></Project>");
        w.Write("repo/Extra/Other.dll", "");
        w.Write("repo/Spec/Spec.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Library}<NuspecFile>Spec.nuspec</NuspecFile></PropertyGroup></Project>");
        w.Write("repo/Target/Target.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Library}<TargetsForTfmSpecificContentInPackage>$(TargetsForTfmSpecificContentInPackage);Mine</TargetsForTfmSpecificContentInPackage></PropertyGroup></Project>");
        w.Write("repo/Some.Tests/Some.Tests.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Library}</PropertyGroup><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"18.0.0\" /></ItemGroup></Project>");

        var said = w.Tool(".", "add", "repo", "--at", ".");

        Assert.Contains("Extra stays a package: it brings more assemblies than its own", said);
        Assert.Contains("Spec stays a package: a .nuspec file says what is in it", said);
        Assert.Contains("Target adds files to its package while it is packed", said);
        Assert.DoesNotContain("Some.Tests", said);
    }

    [Fact]
    public void One_project_of_a_checkout_in_a_nearer_list_adds_to_the_others_above()
    {
        using var w = new Workspace(feed);
        w.Write("core/Acme.Two/Acme.Two.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Tool(".", "add", "core/Acme.Core/Acme.Core.csproj", "--at", ".");
        w.Tool("lib", "add", "../core/Acme.Two/Acme.Two.csproj", "--at", ".");

        var status = w.Tool("lib", "status");

        Assert.Contains("Acme.Core", status);
        Assert.Contains("Acme.Two", status);
    }

    [Fact]
    public void A_folder_that_does_not_exist_is_no_place_for_a_list()
    {
        using var w = new Workspace(feed);
        Assert.Contains("does not exist", w.ToolFails(1, ".", "clear", "--at", "typ0"));
        Assert.False(Directory.Exists(w.At("typ0")));
    }

    [Fact]
    public void A_reference_that_asks_for_compile_assets_only_copies_nothing()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace("Include=\"Acme.Lib\"", "Include=\"Acme.Lib\" IncludeAssets=\"compile\""));
        w.Tool(".", "add", "core", "lib", "--at", ".");

        w.Tool("app", "dotnet", "build", "App");

        Assert.Empty(Directory.GetFiles(w.At("app/App/bin"), "Acme.Lib.dll", SearchOption.AllDirectories));
    }
}
