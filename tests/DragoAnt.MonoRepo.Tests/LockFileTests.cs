namespace DragoAnt.MonoRepo.Tests;

/// <summary>Lock files and central package management.</summary>
public sealed class LockFileTests(Feed feed)
{
    [Theory]
    [InlineData("TargetFramework")]
    [InlineData("TargetFrameworks")]
    public void A_locked_lock_file_and_central_versions_stay_as_they_are(string property)
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace("TargetFramework>", property + ">").Replace($" Version=\"{Feed.Version}\"", ""));
        w.Write("app/Directory.Packages.props", $"""
            <Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally><CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled></PropertyGroup>
            <ItemGroup><PackageVersion Include="Acme.Lib" Version="{Feed.Version}" /><PackageVersion Include="Acme.Core" Version="{Feed.Version}" /></ItemGroup></Project>
            """);
        w.Write("app/Directory.Build.props", "<Project><PropertyGroup><RestorePackagesWithLockFile>true</RestorePackagesWithLockFile></PropertyGroup></Project>");
        w.Dotnet("app", "restore", "App");
        var locked = w.Read("app/App/packages.lock.json");
        w.Write("app/Directory.Build.props", "<Project><PropertyGroup><RestorePackagesWithLockFile>true</RestorePackagesWithLockFile><RestoreLockedMode>true</RestoreLockedMode></PropertyGroup></Project>");

        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp());
        Assert.Equal(locked, w.Read("app/App/packages.lock.json"));
        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp());
    }
}
