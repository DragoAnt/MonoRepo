namespace DragoAnt.MonoRepo.Tests;

/// <summary>da-monorepo dotnet: the file of the folder it runs in, and nearer ones.</summary>
public sealed class StartFolderTests(Feed feed)
{
    [Fact]
    public void A_nearer_file_counts_and_a_project_outside_follows_the_start_folder()
    {
        using var w = new Workspace(feed);
        w.WriteApp(packages: "Acme.Lib;Acme.Core", folder: "task/app");
        w.Tool("task", "add", "../core", "../lib", "--at", ".");
        w.Tool("task/app", "skip", "Acme.Lib", "--at", ".");
        w.Tool("task", "dotnet", "build", "app/App");
        Assert.Equal("lib-package+core-source", w.RunApp("task/app"));

        w.Tool("task/app", "unskip", "Acme.Lib", "--at", ".");
        w.Tool("task", "dotnet", "build", "app/App");
        Assert.Equal("lib-source+core-source", w.RunApp("task/app"));
        Assert.Contains("Acme.Core", w.Tool("task", "status", "../lib/Acme.Lib/Acme.Lib.csproj").Split("uses from source")[1]);
    }

    [Fact]
    public void What_the_environment_adds_to_builds_stays()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("other.targets", "<Project><PropertyGroup><OtherSeen>yes</OtherSeen></PropertyGroup></Project>");
        w.Set("AfterMicrosoftNETSdkTargets", w.At("other.targets"));
        w.Tool("app", "add", "../lib", "--at", ".");
        Assert.Contains("yes", w.Tool("app", "dotnet", "msbuild", "App", "-getProperty:OtherSeen"));
        Assert.Contains("MonoRepo:", w.Tool("app", "dotnet", "build", "App"));
    }
}
