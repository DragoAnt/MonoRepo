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
            Assert.Contains("core cannot be read now, so its packages stay listed as they were", w.Tool(".", arguments));
            Assert.Contains("Include=\"Acme.Core\"", w.Read(LevelFile.Of(".")));
            Assert.Contains("Include=\"../core\"", w.Read(LevelFile.Of(".")));
        }

        w.Write("core/Acme.Core/Acme.Core.csproj", good.Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.Fixed</PackageId>"));
        Assert.Contains("new: Acme.Fixed; gone: Acme.Core", w.Tool(".", "dotnet", "--version"));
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
        try { Assert.Contains("da-monorepo: Access to the path", w.ToolFails(1, ".", "add", "lib", "--at", ".")); }
        finally { File.SetUnixFileMode(w.At("lib/locked"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
    }
}
