namespace DragoAnt.MonoRepo.Tests;

/// <summary>Solutions, for the command line and for an IDE.</summary>
public sealed class SolutionTests(Feed feed)
{
    [Fact]
    public void A_release_solution_builds_the_source_projects_as_release()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "dotnet", "build", "App.slnx", "-c", "Release");
        Assert.Equal("lib-source+core-source", w.RunApp(configuration: "Release"));
        Assert.False(Directory.Exists(w.At("core/Acme.Core/bin/Debug")));
        Assert.False(Directory.Exists(w.At("lib/Acme.Lib/bin/Debug")));
    }

    [Fact]
    public void The_solution_for_an_ide_is_a_second_file()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Folder Name=\"/docs/\"><File Path=\"readme.md\" /></Folder><Project Path=\"App/App.csproj\" /></Solution>");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        Assert.False(File.Exists(w.At("app/.da-monorepo/App.da-monorepo.slnx")));
        w.Tool("app", "slnx", "App.slnx");
        Assert.Equal("<Solution><Folder Name=\"/docs/\"><File Path=\"readme.md\" /></Folder><Project Path=\"App/App.csproj\" /></Solution>", w.Read("app/App.slnx"));
        var solution = w.Read("app/.da-monorepo/App.da-monorepo.slnx");
        Assert.Contains("../../core/Acme.Core/Acme.Core.csproj", solution);
        Assert.Contains("../App/App.csproj", solution);
        Assert.Contains("../readme.md", solution);
        Assert.Contains("Folder Name=\"/.da-monorepo/", solution);
        // One solution in the folder: a plain dotnet build still knows what to take. Git sees none of it.
        w.Dotnet("app", "build");
        w.Git("app", "init", "-q");
        Assert.DoesNotContain(".da-monorepo", w.Git("app", "status", "--porcelain", "--untracked-files=all"));
        w.Tool("app", "dotnet", "build", ".da-monorepo/App.da-monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());
    }

    [Fact]
    public void The_solution_for_an_ide_has_what_the_source_projects_reference_too()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        const string unpacked = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>netstandard2.0</TargetFramework><IsPackable>false</IsPackable></PropertyGroup>";
        w.Write("core/Acme.Deep/Acme.Deep.csproj", unpacked + "</Project>");
        w.Write("core/Acme.Inner/Acme.Inner.csproj", unpacked + "<ItemGroup><ProjectReference Include=\"../Acme.Deep/Acme.Deep.csproj\" /></ItemGroup></Project>");
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj")
            .Replace("</Project>", "<ItemGroup><ProjectReference Include=\"../Acme.Inner/Acme.Inner.csproj\" PrivateAssets=\"all\" /></ItemGroup></Project>"));
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        Assert.Contains("4 source projects added", w.Tool("app", "slnx", "App.slnx"));
        var solution = w.Read("app/.da-monorepo/App.da-monorepo.slnx");
        Assert.Contains("../../core/Acme.Inner/Acme.Inner.csproj", solution);
        Assert.Contains("../../core/Acme.Deep/Acme.Deep.csproj", solution);
    }

    [Fact]
    public void A_property_of_the_user_in_the_list_counts_in_the_solution_for_an_ide()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        w.Tool("app", "install");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "slnx", "App.slnx");
        var list = LevelFile.Of("app");
        w.Write(list, w.Read(list).Replace("</Project>", "<PropertyGroup Condition=\"'$(DA_MonoRepoEnabled)'=='true'\"><AcmeRequired>false</AcmeRequired></PropertyGroup></Project>"));
        Assert.Equal("false", w.Dotnet("app", "msbuild", "App/App.csproj", "-getProperty:AcmeRequired", "-p:SolutionFileName=App.da-monorepo.slnx", "-p:SolutionDir=" + w.At("app/.da-monorepo/")).Trim());
        Assert.Equal("", w.Dotnet("app", "msbuild", "App/App.csproj", "-getProperty:AcmeRequired", "-p:SolutionFileName=App.slnx").Trim());
    }

    [Fact]
    public void Installed_the_second_solution_switches_and_the_first_one_does_not()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        w.Tool("app", "install");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "slnx", "App.slnx");

        // Lib is outside of the folder with the list, and its reference to Core is switched too.
        w.Dotnet("app", "build", ".da-monorepo/App.da-monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());

        w.Dotnet("app", "build", "App.slnx");
        Assert.Equal("lib-package+core-package", w.RunApp());

        w.Dotnet("app", "build", ".da-monorepo/App.da-monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());

        // The command line has the last word.
        w.Dotnet("app", "build", ".da-monorepo/App.da-monorepo.slnx", "-p:DA_MonoRepoEnabled=false");
        Assert.Equal("lib-package+core-package", w.RunApp());
    }

    [Theory]
    [InlineData("build")]
    [InlineData("build", "-graph")]
    [InlineData("msbuild", "-restore", "-m")]
    public void Every_target_framework_is_switched_by_the_solution(params string[] command)
    {
        using var w = new Workspace(feed);
        w.Write("app/Both/Both.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFrameworks>net$(NETCoreAppMaximumVersion);net$(NETCoreAppMaximumVersion)-windows</TargetFrameworks><EnableWindowsTargeting>true</EnableWindowsTargeting><DisableTransitiveFrameworkReferenceDownloads>true</DisableTransitiveFrameworkReferenceDownloads></PropertyGroup>
            <ItemGroup><PackageReference Include="Acme.Lib" Version="{Feed.Version}" /></ItemGroup></Project>
            """);
        w.Write("app/App.slnx", "<Solution><Project Path=\"Both/Both.csproj\" /></Solution>");
        w.Tool("app", "install");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "slnx", "App.slnx");

        var said = w.Dotnet("app", [.. command, ".da-monorepo/App.da-monorepo.slnx", "-tl:off", "-v:n"]);

        Assert.Matches(@"MonoRepo: Both \(net[0-9.]+\) is built", said);
        Assert.Matches(@"MonoRepo: Both \(net[0-9.]+-windows\) is built", said);
    }
}
