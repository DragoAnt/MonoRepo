namespace DragoAnt.MonoRepo.Tests;

/// <summary>Several repositories in one solution, and a list that follows them.</summary>
public sealed class ManyCheckoutsTests(Feed feed)
{
    [Fact]
    public void One_solution_has_each_checkout_with_its_folders_files_and_tests()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App.Tests/App.Tests.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Write("app/readme.md", "");
        w.Write("app/App.sln", "");
        w.Dotnet("app", "new", "sln", "--name", "App", "--format", "sln", "--force", "--no-update-check");
        w.Dotnet("app", "sln", "App.sln", "add", "App/App.csproj", "--in-root");
        w.Dotnet("app", "sln", "App.sln", "add", "App.Tests/App.Tests.csproj", "--solution-folder", "tests");
        w.Write("core/Core.slnx", "<Solution><Folder Name=\"/docs/\"><File Path=\"notes.txt\" /></Folder><Folder Name=\"/src/deep/\"><Project Path=\"Acme.Core/Acme.Core.csproj\" /></Folder></Solution>");
        w.Write("core/notes.txt", "");
        foreach (var repository in new[] { "app", "core", "lib" }) w.Git(repository, "init", "-q");
        w.Tool(".", "add", "--all", "--at", ".");
        w.Tool(".", "install");

        w.Tool(".", "slnx", "app", "core", "lib", "--at", ".");

        var file = Directory.GetFiles(w.At(".da-monorepo"), "*.da-monorepo.slnx").Single();
        var solution = File.ReadAllText(file);
        Assert.Contains("<Folder Name=\"/app/tests/\">", solution);
        Assert.Contains("Path=\"../app/App.Tests/App.Tests.csproj\"", solution);
        Assert.Contains("<Folder Name=\"/core/src/deep/\">", solution);
        Assert.Contains("<File Path=\"../core/notes.txt\" />", solution);
        // Without a solution of its own: its projects.
        Assert.Contains("Path=\"../lib/Acme.Lib/Acme.Lib.csproj\"", solution);
        w.Dotnet(".", "build", file);
        Assert.Equal("lib-source+core-source", w.RunApp());

        // After a choice, all means the chosen ones.
        w.Tool(".", "only", "core", "--at", ".");
        w.Tool(".", "slnx", "--all", "--at", ".");
        Assert.DoesNotContain("Acme.Lib", File.ReadAllText(file));
    }

    [Fact]
    public void A_new_project_is_registered_when_the_next_build_starts()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("core/Core.slnx", "<Solution><Project Path=\"Acme.Core/Acme.Core.csproj\" /></Solution>");
        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool(".", "skip", "Acme.Lib", "--at", ".");
        Assert.DoesNotContain("read again", w.Tool("app", "dotnet", "--version"));

        w.Write("core/Acme.New/Acme.New.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Write("core/Core.slnx", "<Solution><Project Path=\"Acme.Core/Acme.Core.csproj\" /><Project Path=\"Acme.New/Acme.New.csproj\" /></Solution>");

        Assert.Contains("read again, because a solution or project changed: core; new: Acme.New", w.Tool("app", "dotnet", "--version"));
        Assert.DoesNotContain("read again", w.Tool("app", "dotnet", "--version"));
        var status = w.Tool("app", "status");
        Assert.Contains("Acme.New", status);
        Assert.Contains("Listed, but packages here", status);

        // The other way round, and a package with another name.
        Directory.Delete(w.At("core/Acme.New"), true);
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.Renamed</PackageId>"));
        Assert.Contains("new: Acme.Renamed; gone: Acme.Core, Acme.New", w.Tool("app", "dotnet", "--version"));
    }

    [Fact]
    public void A_checkout_that_is_not_chosen_is_not_read_again()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool(".", "only", "lib", "--at", ".");
        w.Write("core/Core.slnx", "<Solution />");
        Assert.DoesNotContain("read again", w.Tool(".", "dotnet", "--version"));
        w.Write("lib/Lib.slnx", "<Solution />");
        Assert.Contains("changed: lib", w.Tool(".", "dotnet", "--version"));
    }

    [Fact]
    public void An_old_checkout_is_named_when_it_is_chosen_and_when_a_build_fails()
    {
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine(Acme.Core.Fresh);", "Acme.Core");
        w.Git("core", "init", "-q", "-b", "main");
        w.Git("core", "add", ".");
        w.Git("core", "commit", "-q", "-m", "old");
        w.Git(".", "clone", "-q", "--bare", "core", "server/core.git");
        w.Git("core", "remote", "add", "origin", w.At("server/core.git"));
        w.Write("core/Acme.Core/Core.cs", """namespace Acme; public static class Core { public static string Name => "core-new"; public static string Fresh => "fresh"; }""");
        w.Git("core", "commit", "-q", "-am", "new");
        w.Git("core", "push", "-q", "origin", "main");
        w.Git("core", "fetch", "-q", "origin");
        w.Git("core", "reset", "-q", "--hard", "HEAD~1");
        w.Tool(".", "add", "core", "--at", ".");

        Assert.Contains("core is 1 commit behind origin/main, as fetched last", w.Tool(".", "only", "core", "--at", "."));
        Assert.Contains("core is 1 commit behind origin/main, as fetched last. A member that is missing may be there", w.ToolFails(1, "app", "dotnet", "build", "App"));

        w.Git("core", "merge", "-q", "--ff-only", "origin/main");
        Assert.DoesNotContain("behind", w.Tool("app", "dotnet", "build", "App"));
        Assert.Equal("fresh", w.RunApp());
    }
}
