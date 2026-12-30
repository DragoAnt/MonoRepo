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

    [Fact]
    public void A_task_folder_sees_only_its_own_worktrees()
    {
        using var w = new Workspace(feed);
        w.WriteApp(folder: "shop");
        w.Write("shop/App.slnx", "<Solution><Folder Name=\"/src/\"><Project Path=\"App/App.csproj\" /></Folder></Solution>");
        foreach (var repository in new[] { "core", "lib", "mix", "shop" })
        {
            w.Git(repository, "init", "-q");
            w.Git(repository, "remote", "add", "origin", $"https://example.com/acme/{repository}.git");
            w.Git(repository, "add", ".");
            w.Git(repository, "commit", "-q", "-m", "x");
        }
        // Everything is in the global list, and none of it may get into the task.
        w.Tool(".", "add", "--all", ".", "--global");
        foreach (var repository in new[] { "lib", "shop" }) w.Git(repository, "worktree", "add", "-q", "-b", "task-15", w.At($"wt/task-15/{repository}"));
        w.Write("wt/task-15/lib/Acme.Lib/Lib.cs", w.Read("lib/Acme.Lib/Lib.cs").Replace("lib-source", "lib-task"));

        w.Tool("wt/task-15", "add", "--all", "--clear", "--at", ".");

        using var json = System.Text.Json.JsonDocument.Parse(w.Tool("wt/task-15/shop", "status", "--json"));
        Assert.All(json.RootElement.GetProperty("packages").EnumerateArray(), p => Assert.Contains("task-15", p.GetProperty("project").GetString()));
        w.Tool("wt/task-15/shop", "dotnet", "build", "App");
        Assert.Equal("lib-task+core-package", w.RunApp("wt/task-15/shop"));
        w.Tool("shop", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp("shop"));

        // One solution for the task.
        w.Tool("wt/task-15", "install");
        w.Tool("wt/task-15", "slnx", "--all", "--at", ".");
        w.Dotnet("wt/task-15", "build", ".da-monorepo/task-15.da-monorepo.slnx");
        Assert.Equal("lib-task+core-package", w.RunApp("wt/task-15/shop"));
    }

    [Fact]
    public void A_list_in_the_root_of_a_drive_is_read_once()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var w = new Workspace(feed);
        w.WriteApp();
        // The one of the feed is above the folder that becomes the drive.
        File.Copy(Path.Combine(feed.Root, "nuget.config"), w.At("nuget.config"));
        var drive = Enumerable.Range('G', 17).Select(c => $"{(char)c}:").First(d => !Directory.Exists(d + @"\"));
        Assert.Equal(0, Workspace.Start(w.Root, "subst", [drive, w.Root], []).Exit);
        try
        {
            Assert.DoesNotContain("outside this folder", w.Tool(drive + @"\", "add", "core", "lib", "--at", "."));
            w.Tool(drive + @"\app", "skip", "Acme.Lib", "--at", ".");
            var said = w.Tool(drive + @"\", "dotnet", "build", @"app\App", "-tl:off");
            Assert.DoesNotContain("MSB4011", said);
            Assert.Equal("lib-package+core-package", w.RunApp());
        }
        finally { Workspace.Start(w.Root, "subst", [drive, "/D"], []); }
    }
}
