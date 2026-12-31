namespace DragoAnt.MonoRepo.Tests;

/// <summary>Reading again, by itself or asked for, gives what a fresh add gives and loses nothing.</summary>
public sealed class ReadAgainTests(Feed feed)
{
    [Fact]
    public void Of_two_checkouts_of_a_repository_the_first_one_counts_until_it_no_longer_makes_the_package()
    {
        using var w = new Workspace(feed);
        foreach (var checkout in new[] { "core", "core-wip" })
        {
            w.Write($"{checkout}/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
            w.Write($"{checkout}/Core.slnx", "<Solution />");
            w.Git(checkout, "init", "-q");
            w.Git(checkout, "remote", "add", "origin", "https://example.com/acme/core.git");
        }
        var said = w.Tool(".", "add", "--all", "--at", ".");
        Assert.Contains("core-wip is left out for a package: core is listed before it", said);

        w.Write("core-wip/Core.slnx", "<Solution></Solution>");
        Assert.Contains("changed: core-wip", w.Tool(".", "dotnet", "--version"));
        Assert.Contains("core/Acme.Core/", TheOnlyCore());

        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.Renamed</PackageId>"));
        Assert.Contains("new: Acme.Renamed", w.Tool(".", "dotnet", "--version"));
        Assert.Contains("core-wip/Acme.Core/", TheOnlyCore());
        Assert.DoesNotContain("read again", w.Tool(".", "dotnet", "--version"));

        string TheOnlyCore() => Assert.Single(w.Read(LevelFile.Of(".")).Split('\n'), l => l.Contains("Include=\"Acme.Core\""));
    }

    [Fact]
    public void A_broken_project_keeps_its_packages_listed_and_is_tried_again()
    {
        using var w = new Workspace(feed);
        w.Write("core/Acme.More/Acme.More.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        foreach (var repository in new[] { "core", "lib" }) w.Git(repository, "init", "-q");
        w.Tool(".", "add", "core", "lib", "--at", ".");
        var good = w.Read("core/Acme.Core/Acme.Core.csproj");

        // The other project of the checkout can still be read.
        w.Write("core/Acme.Core/Acme.Core.csproj", "<Project Sdk=");
        foreach (var arguments in new[] { new[] { "dotnet", "--version" }, ["sync", "--at", "."], ["add", "--all", "--at", "."] })
        {
            // A script must not take the list for fresh after a sync.
            Assert.Contains("core cannot be read now, so its packages stay listed as they were", arguments[0] == "sync" ? w.ToolFails(1, ".", arguments) : w.Tool(".", arguments));
            Assert.Contains("Include=\"Acme.Core\"", w.Read(LevelFile.Of(".")));
            Assert.Contains("Include=\"../core\"", w.Read(LevelFile.Of(".")));
        }

        w.Write("core/Acme.Core/Acme.Core.csproj", good.Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.Fixed</PackageId>"));
        Assert.Contains("new: Acme.Fixed; gone: Acme.Core", w.Tool(".", "dotnet", "--version"));
    }

    [Fact]
    public void A_checkout_that_was_away_is_read_again_when_it_is_back()
    {
        using var w = new Workspace(feed);
        w.Write("core/Core.slnx", "<Solution><Project Path=\"Acme.Core/Acme.Core.csproj\" /></Solution>");
        w.Tool(".", "add", "core", "lib", "--at", ".");
        Directory.Move(w.At("core"), w.At("away"));
        w.Tool(".", "sync", "--at", ".");
        Assert.Equal("Acme.Lib", JustIds());
        Directory.Move(w.At("away"), w.At("core"));
        Assert.Contains("new: Acme.Core", w.Tool(".", "dotnet", "--version"));

        // A time in the future is no change.
        File.SetLastWriteTimeUtc(w.At("core/Core.slnx"), DateTime.UtcNow.AddDays(2));
        Assert.Contains("read again", w.Tool(".", "dotnet", "--version"));
        Assert.DoesNotContain("read again", w.Tool(".", "dotnet", "--version"));

        string JustIds() => string.Join(' ', LevelFile.Open(w.At(LevelFile.Of("."))).Packages.Select(p => p.Id));
    }

    [Fact]
    public void Properties_over_several_lines_and_a_checkout_that_cannot_be_read_do_not_stop_the_others()
    {
        using var w = new Workspace(feed);
        w.Write("core/Acme.Core/Acme.Core.csproj", """
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFrameworks>
              net$(NETCoreAppMaximumVersion);
              netstandard2.0
            </TargetFrameworks><TargetsForTfmSpecificContentInPackage>
              $(TargetsForTfmSpecificContentInPackage);
              Mine
            </TargetsForTfmSpecificContentInPackage></PropertyGroup><Target Name="Mine" /></Project>
            """);
        w.Write("lib/Acme.Lib/Acme.Lib.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><Import Project=\"generated.props\" /></Project>");
        w.Write("lib/T/T.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsPackable>false</IsPackable></PropertyGroup></Project>");
        foreach (var repository in new[] { "core", "lib" }) w.Git(repository, "init", "-q");

        Assert.Contains("lib cannot be read now, so it gives no package", w.Tool(".", "add", "--all", "--at", "."));

        var list = w.Read(LevelFile.Of("."));
        Assert.Contains("Include=\"Acme.Core\"", list);
        Assert.Contains("Standard=\"netstandard2.0\"", list);
        Assert.Contains("Include=\"../lib\"", list);
        Assert.DoesNotContain("cannot be read", w.Tool(".", "dotnet", "--version"));
        // By name it is a note too, and the other one is added.
        Assert.Contains("lib cannot be read now, so it gives no package", w.Tool(".", "add", "lib", "core", "--at", "."));
        w.Write("lib/Acme.Lib/generated.props", "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        Assert.Contains("Acme.Lib", w.Tool(".", "sync", "--at", "."));
    }

    [Fact]
    public async Task A_command_that_fails_leaves_no_folder_behind_and_a_lock_elsewhere_is_waited_for()
    {
        using var w = new Workspace(feed);
        w.ToolFails(1, ".", "add", "nothing", "--at", ".");
        w.ToolFails(1, ".", "skip", "nothing", "--at", ".");
        Assert.False(Directory.Exists(w.At(".da-monorepo")));

        w.Tool(".", "add", "core", "--at", ".");
        using var held = LevelFile.OpenToChange(w.At(LevelFile.Of(".")));
        // Another folder for temporary files, as in a sandbox.
        Directory.CreateDirectory(w.At("temp"));
        foreach (var name in new[] { "TMP", "TEMP", "TMPDIR" }) w.Set(name, w.At("temp"));
        var waiting = Task.Run(() => w.Tool(".", "skip", "Acme.Core", "--at", "."), TestContext.Current.CancellationToken);
        Assert.NotSame(waiting, await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(4), TestContext.Current.CancellationToken)));
        held.Dispose();
        Assert.Contains("another one changes", await waiting);
    }

    [Fact]
    public void A_global_list_in_a_folder_of_the_user_leaves_that_folder_alone()
    {
        using var w = new Workspace(feed);
        w.Set("DA_MonoRepoGlobalFile", w.At("dotfiles/MonoRepo.props"));
        w.Write("dotfiles/lock", "");
        w.Tool(".", "add", "core", "--global");
        Assert.Equal(["MonoRepo.props", "MonoRepo.props.lock", "lock"], Directory.GetFiles(w.At("dotfiles")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_empty_gitignore_of_a_stopped_command_hides_the_folder_again_and_a_lock_with_content_stays()
    {
        using var w = new Workspace(feed);
        w.Write(".da-monorepo/.gitignore", "");
        w.Write(".da-monorepo/lock", "mine");
        w.Tool(".", "add", "core", "--at", ".");
        Assert.Contains("*", w.Read(".da-monorepo/.gitignore"));
        Assert.Equal("mine", w.Read(".da-monorepo/lock"));
    }

    [Fact]
    public void A_change_leaves_no_lock_file_and_git_sees_nothing_meanwhile()
    {
        using var w = new Workspace(feed);
        w.Git("core", "init", "-q");
        w.Git("core", "add", ".");
        w.Write("core/.da-monorepo/lock", "");

        w.Tool("core", "add", ".");

        Assert.Equal([".gitignore", LevelFile.FileName], Directory.GetFiles(w.At("core/.da-monorepo")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        using var held = LevelFile.OpenToChange(w.At(LevelFile.Of("core")));
        Assert.DoesNotContain(".da-monorepo", w.Git("core", "status", "--porcelain", "-uall"));
    }

    [Fact]
    public void A_new_project_counts_in_a_checkout_without_a_solution_too()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        w.Write("core/Acme.New/Acme.New.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        Assert.Contains("new: Acme.New", w.Tool(".", "dotnet", "--version"));
        Assert.DoesNotContain("read again", w.Tool(".", "dotnet", "--version"));
    }

    [Fact]
    public void Names_that_MSBuild_would_read_as_code_work_in_a_choice_and_when_read_again()
    {
        using var w = new Workspace(feed);
        w.Write("task/core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Write("core/Acme.New/Acme.New.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        foreach (var checkout in new[] { "core", "task/core" })
        {
            w.Git(checkout, "init", "-q");
            w.Git(checkout, "remote", "add", "origin", "https://dev.azure.com/o/My%20Project (2)/_git/Core");
        }
        w.Tool(".", "add", "core", "--at", ".");
        w.Tool("task", "add", "core", "../lib", "--at", ".");
        Assert.Equal("Acme.Core Acme.Lib", w.Taken("task"));

        // The branch of the task has no Acme.New, and the one above may not come back.
        w.Write("lib/Lib.slnx", "<Solution />");
        Assert.Contains("changed: lib", w.Tool("task", "dotnet", "--version"));
        Assert.Equal("Acme.Core Acme.Lib", w.Taken("task"));

        // A chosen checkout is watched, also while it makes no package.
        w.Tool(".", "only", "Core", "--at", ".");
        Directory.Move(w.At("core/Acme.New"), w.At("away"));
        Directory.Move(w.At("core/Acme.Core"), w.At("away2"));
        w.Write("core/T/T.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsPackable>false</IsPackable></PropertyGroup></Project>");
        Assert.Contains("gone: Acme.Core, Acme.New", w.Tool(".", "dotnet", "--version"));
        Directory.Move(w.At("away2"), w.At("core/Acme.Core"));
        Assert.Contains("new: Acme.Core", w.Tool(".", "dotnet", "--version"));
    }

    [Fact]
    public void A_list_above_a_cleared_one_is_not_read_again_and_an_add_says_what_a_choice_leaves_out()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        w.Tool("app/..", "only", "Acme.Core", "--at", ".");
        Assert.Contains("because an only or a skip leaves them out: lib", w.Tool(".", "add", "lib", "--at", "."));
        Directory.CreateDirectory(w.At("task"));
        w.Tool("task", "add", "../mix", "--clear", "--at", ".");
        w.Write("core/Core.slnx", "<Solution />");
        Assert.DoesNotContain("read again", w.Tool("task", "dotnet", "--version"));
    }

    [Fact]
    public async Task Commands_at_the_same_time_wait_for_each_other_and_none_is_lost()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "lib", "mix", "--at", ".");
        for (var round = 0; round < 3; round++)
        {
            w.Tool(".", "only", "--undo", "--at", ".");
            w.Write("core/Core.slnx", $"<Solution><!-- {round} --></Solution>");
            var builds = Enumerable.Range(0, 3).Select(_ => Task.Run(() => w.Tool(".", "dotnet", "--version"))).ToList();
            var choice = Task.Run(() => w.Tool(".", "only", "Acme.Lib", "--at", "."));
            await Task.WhenAll([.. builds, choice]);
            Assert.Equal("Acme.Lib", w.Taken("."));
        }
        Assert.DoesNotContain(Directory.GetFiles(w.At(".da-monorepo")), f => f.EndsWith(".new"));
    }

    [Fact]
    public void A_folder_that_cannot_be_read_is_a_message_and_not_a_crash()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root") return;
        using var w = new Workspace(feed);
        Directory.CreateDirectory(w.At("lib/locked"));
        File.SetUnixFileMode(w.At("lib/locked"), UnixFileMode.None);
        try { Assert.Contains("Access to the path", w.ToolFails(1, ".", "add", "lib", "--at", ".")); }
        finally { File.SetUnixFileMode(w.At("lib/locked"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }
}
