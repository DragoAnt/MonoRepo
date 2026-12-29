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
        w.Write("app/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        Assert.False(File.Exists(w.At("app/App.monorepo.slnx")));
        w.Tool("app", "slnx", "App.slnx");
        Assert.Equal("<Solution><Project Path=\"App/App.csproj\" /></Solution>", w.Read("app/App.slnx"));
        var solution = w.Read("app/App.monorepo.slnx");
        Assert.Contains("../core/Acme.Core/Acme.Core.csproj", solution);
        w.Tool("app", "dotnet", "build", "App.monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());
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
        w.Dotnet("app", "build", "App.monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());

        w.Dotnet("app", "build", "App.slnx");
        Assert.Equal("lib-package+core-package", w.RunApp());

        w.Dotnet("app", "build", "App.monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp());

        // The command line has the last word.
        w.Dotnet("app", "build", "App.monorepo.slnx", "-p:DA_MonoRepoEnabled=false");
        Assert.Equal("lib-package+core-package", w.RunApp());
    }
}
