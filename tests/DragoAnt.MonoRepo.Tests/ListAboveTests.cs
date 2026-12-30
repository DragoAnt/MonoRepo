namespace DragoAnt.MonoRepo.Tests;

/// <summary>The setup the guides start with: repositories, or the worktrees of a task, side by side and one list above them.</summary>
public sealed class ListAboveTests(Feed feed)
{
    [Fact]
    public void One_list_above_the_repositories_serves_all_of_them_and_a_nearer_one_changes_it()
    {
        using var w = new Workspace(feed);
        foreach (var repository in new[] { "shop", "billing" })
        {
            w.WriteApp(folder: repository);
            w.Write($"{repository}/App.slnx", "<Solution><Project Path=\"App/App.csproj\" /></Solution>");
            w.Git(repository, "init", "-q");
        }

        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool("shop", "dotnet", "build", "App");
        w.Tool("billing", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp("shop"));
        Assert.Equal("lib-source+core-source", w.RunApp("billing"));
        Assert.False(Directory.Exists(w.At("shop/.da-monorepo")));

        // No --at: in a git checkout the file of its root.
        w.Tool("shop", "skip", "Acme.Lib");
        w.Tool("shop", "dotnet", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp("shop"));
        w.Tool("billing", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp("billing"));

        // The second solution finds the list above it, and a clean-up of the repository does not reach the list.
        w.Tool("billing", "install");
        w.Tool("billing", "slnx", "App.slnx");
        w.Dotnet("billing", "build", ".da-monorepo/App.da-monorepo.slnx");
        Assert.Equal("lib-source+core-source", w.RunApp("billing"));
        w.Dotnet("billing", "build", "App.slnx");
        Assert.Equal("lib-package+core-package", w.RunApp("billing"));
        w.Git("billing", "clean", "-fdxq", "-e", "App", "-e", "App.slnx");
        Assert.False(Directory.Exists(w.At("billing/.da-monorepo")));
        Assert.True(File.Exists(w.At(LevelFile.Of("."))));
    }

    [Fact]
    public void Worktrees_of_a_task_use_the_list_above_them_and_the_rest_of_the_global_one()
    {
        using var w = new Workspace(feed);
        w.WriteApp(folder: "shop");
        foreach (var repository in new[] { "core", "lib", "shop" })
        {
            w.Git(repository, "init", "-q");
            w.Git(repository, "remote", "add", "origin", $"https://example.com/acme/{repository}.git");
            w.Git(repository, "add", ".");
            w.Git(repository, "commit", "-q", "-m", "x");
        }
        w.Tool(".", "add", "core", "lib", "--global");
        w.Git("core", "worktree", "add", "-q", w.At("task-15/core-task"), "-b", "task-15");
        w.Git("shop", "worktree", "add", "-q", w.At("task-15/shop"), "-b", "task-15");
        w.Write("task-15/core-task/Acme.Core/Core.cs", w.Read("core/Acme.Core/Core.cs").Replace("core-source", "core-task"));

        w.Tool("task-15", "add", "core-task", "--at", ".");
        w.Tool("task-15/shop", "dotnet", "build", "App");
        w.Tool("shop", "dotnet", "build", "App");

        Assert.Equal("lib-source+core-task", w.RunApp("task-15/shop"));
        Assert.Equal("lib-source+core-source", w.RunApp("shop"));
        Assert.Equal("", w.Git("task-15/shop", "status", "--porcelain", "--", ".da-monorepo"));
    }
}
