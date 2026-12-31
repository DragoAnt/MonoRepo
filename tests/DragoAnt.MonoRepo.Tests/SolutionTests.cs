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
    public void The_solution_takes_only_what_it_uses_or_with_all_the_whole_solutions()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        const string plain = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>";
        const string unpacked = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsPackable>false</IsPackable></PropertyGroup>";
        w.Write("core/Acme.Unused/Acme.Unused.csproj", plain + "</Project>");
        w.Write("core/tests/Acme.Core.Tests/Acme.Core.Tests.csproj", unpacked + "<ItemGroup><ProjectReference Include=\"../../Acme.Hidden/Acme.Hidden.csproj\" /></ItemGroup></Project>");
        // Nobody put it into the solution of its repository.
        w.Write("core/Acme.Hidden/Acme.Hidden.csproj", unpacked + "</Project>");
        w.Write("core/Core.slnx", "<Solution><Folder Name=\"/docs/\"><File Path=\"readme.md\" /></Folder><Project Path=\"Acme.Core/Acme.Core.csproj\" /><Project Path=\"Acme.Unused/Acme.Unused.csproj\" /><Folder Name=\"/tests/\"><Project Path=\"tests/Acme.Core.Tests/Acme.Core.Tests.csproj\" /></Folder></Solution>");
        foreach (var repository in new[] { "core", "lib" }) w.Git(repository, "init", "-q");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");

        Assert.Contains("2 source projects added", w.Tool("app", "slnx", "App.slnx"));
        var needed = w.Read("app/.da-monorepo/App.da-monorepo.slnx");
        Assert.Contains("Acme.Lib.csproj", needed);
        Assert.Contains("Acme.Core.csproj", needed);
        Assert.DoesNotContain("Acme.Unused", needed);

        Assert.Contains("5 source projects added, with the whole solutions they are in", w.Tool("app", "slnx", "App.slnx", "--all"));
        var whole = w.Read("app/.da-monorepo/App.da-monorepo.slnx");
        Assert.Contains("Folder Name=\"/.da-monorepo/core/tests/\"", whole);
        Assert.Contains("../../core/readme.md", whole);
        foreach (var project in new[] { "Acme.Unused", "Acme.Core.Tests", "Acme.Hidden", "Acme.Lib", "App" }) Assert.Contains($"/{project}.csproj", whole);
        w.Tool("app", "dotnet", "build", ".da-monorepo/App.da-monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());
        Assert.Contains("takes one solution file", w.ToolFails(1, "app", "slnx", "../core", "--all"));

        // Every project that is needed is in the solution already; its repository is taken all the same.
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /><Project Path=\"../core/Acme.Core/Acme.Core.csproj\" /><Project Path=\"../lib/Acme.Lib/Acme.Lib.csproj\" /></Solution>");
        var said = w.Tool("app", "slnx", "App.slnx");
        Assert.Contains("0 source projects added", said);
        Assert.DoesNotContain("uses none of the listed packages", said);
        Assert.Contains("3 source projects added, with the whole solutions they are in", w.Tool("app", "slnx", "App.slnx", "--all"));
        Assert.Contains("Acme.Core.Tests", w.Read("app/.da-monorepo/App.da-monorepo.slnx"));
    }

    [Fact]
    public void A_project_that_cannot_be_read_does_not_stop_the_solution_and_one_in_it_already_is_looked_through()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        const string unpacked = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>netstandard2.0</TargetFramework><IsPackable>false</IsPackable></PropertyGroup>";
        w.Write("core/Acme.Deep/Acme.Deep.csproj", unpacked + "</Project>");
        w.Write("core/Acme.Broken/Acme.Broken.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><Import Project=\"only-in-visual-studio.targets\" /></Project>");
        w.Write("core/Acme.Inner/Acme.Inner.csproj", unpacked + "<ItemGroup><ProjectReference Include=\"../Acme.Deep/Acme.Deep.csproj\" /><ProjectReference Include=\"../Acme.Broken/Acme.Broken.csproj\" /></ItemGroup></Project>");
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("</Project>", "<ItemGroup><ProjectReference Include=\"../Acme.Inner/Acme.Inner.csproj\" /><ProjectReference Include=\"../Acme.Gone/Acme.Gone.csproj\" /></ItemGroup></Project>"));
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /><Project Path=\"../core/Acme.Inner/Acme.Inner.csproj\" /></Solution>");
        w.Tool("app", "add", "../core/Acme.Core/Acme.Core.csproj", "../lib", "--at", ".");
        var said = w.Tool("app", "slnx", "App.slnx");
        Assert.Contains("Acme.Broken.csproj cannot be read now", said);
        Assert.Contains("Acme.Gone.csproj does not exist", said);
        var solution = w.Read("app/.da-monorepo/App.da-monorepo.slnx");
        foreach (var project in new[] { "Acme.Core", "Acme.Lib", "Acme.Deep", "Acme.Broken" }) Assert.Contains($"/{project}.csproj", solution);
    }

    [Fact]
    public void A_reference_that_a_property_of_the_list_switches_on_is_in_the_solution()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        w.Write("lib/Extra/Extra.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>netstandard2.0</TargetFramework><IsPackable>false</IsPackable></PropertyGroup></Project>");
        w.Write("lib/Acme.Lib/Acme.Lib.csproj", w.Read("lib/Acme.Lib/Acme.Lib.csproj").Replace("</Project>", "<ItemGroup Condition=\"'$(UseExtra)'=='true'\"><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup></Project>"));
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        Assert.Contains("2 source projects added", w.Tool("app", "slnx", "App.slnx"));
        var list = LevelFile.Of("app");
        w.Write(list, w.Read(list).Replace("</Project>", "<PropertyGroup Condition=\"'$(DA_MonoRepoEnabled)'=='true'\"><UseExtra>true</UseExtra></PropertyGroup></Project>"));
        Assert.Contains("3 source projects added", w.Tool("app", "slnx", "App.slnx"));
    }

    [Fact]
    public void Each_project_follows_its_own_list_in_the_solution_as_in_the_build()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /><Project Path=\"Gone/Gone.csproj\" /></Solution>");
        // The list above has Lib only; Lib itself takes Core from source.
        w.Tool(".", "add", "lib", "--at", ".");
        w.Tool("lib", "add", "../core", "--at", ".");
        Assert.Contains("2 source projects added", w.Tool("app", "slnx", "App.slnx"));
        Assert.Contains("Acme.Core.csproj", w.Read("app/.da-monorepo/App.da-monorepo.slnx"));
    }

    [Fact]
    public void An_attached_package_and_a_project_of_an_unknown_kind()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("core/Acme.Setup/Acme.Setup.wixproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("</Project>", "<ItemGroup><ProjectReference Include=\"../Acme.Setup/Acme.Setup.wixproj\" /></ItemGroup></Project>"));
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        w.Tool("app", "add", "../core/Acme.Core/Acme.Core.csproj", "--at", ".");
        Assert.Contains("0 source projects added", w.Tool("app", "slnx", "App.slnx"));
        w.Tool("app", "attach", "Acme.Core", "--to", "Other", "--at", ".");
        Assert.Contains("0 source projects added", w.Tool("app", "slnx", "App.slnx"));
        w.Tool("app", "attach", "Acme.Core", "--to", "App", "--at", ".");
        w.Tool("app", "slnx", "App.slnx");
        Assert.Contains("Acme.Core.csproj", w.Read("app/.da-monorepo/App.da-monorepo.slnx"));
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
