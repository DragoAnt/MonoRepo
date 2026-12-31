namespace DragoAnt.MonoRepo.Tests;

/// <summary>Folder names that MSBuild could read as something else.</summary>
public sealed class PathTests(Feed feed)
{
    [Fact]
    public void A_checkout_can_have_any_name()
    {
        using var w = new Workspace(feed);
        const string name = "o'brien (50%) ядро, $x@y";
        Directory.Move(w.At("core"), w.At(name));
        w.WriteApp();
        Assert.Contains("ядро", w.Tool(".", "add", name, "lib", "--global"));
        w.Tool(".", "install");
        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp());

        Assert.Contains($"Acme.Core -> {w.At(name)}", w.Tool("app", "dotnet", "build", "App"));
        Assert.Equal("lib-source+core-source", w.RunApp());
        Assert.Contains(w.At(name), w.Tool(".", "status"));
        w.Tool(name, "status");
        w.Tool(".", "skip", name, "--global");
        Assert.DoesNotContain("Acme.Core", w.Taken("."));
    }

    [Fact]
    public void A_folder_with_an_escape_in_its_name_does_not_switch_the_list_off()
    {
        using var w = new Workspace(feed);
        w.WriteApp(folder: "my%20apps/app");
        Directory.Move(w.At("core"), w.At("my%20apps/core"));
        w.Tool("my%20apps", "add", "../lib", "--at", ".");
        Assert.Equal("Acme.Lib", w.Taken("my%20apps"));
    }

    [Fact]
    public void A_checkout_of_another_owner_is_a_message_with_the_way_out()
    {
        using var w = new Workspace(feed);
        w.Git("core", "init", "-q");
        w.Set("GIT_TEST_ASSUME_DIFFERENT_OWNER", "1");
        // A build server trusts every folder in its own git settings.
        w.Write("git.config", "");
        w.Set("GIT_CONFIG_GLOBAL", w.At("git.config"));
        w.Set("GIT_CONFIG_NOSYSTEM", "1");
        Assert.Contains("safe.directory", w.ToolFails(1, ".", "add", "core", "--at", "."));
        Assert.Contains("safe.directory", w.ToolFails(1, "core", "add", "../lib"));
        Assert.False(Directory.Exists(w.At("core/.da-monorepo")));
    }

    [Fact]
    public void A_solution_for_several_checkouts_has_a_file_name_also_at_a_root()
    {
        Assert.Equal("shop.da-monorepo.slnx", IdeSolution.NameFor("/src/shop"));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal("all.da-monorepo.slnx", IdeSolution.NameFor("/"));
            return;
        }

        Assert.Equal("repos.da-monorepo.slnx", IdeSolution.NameFor(@"\\nas\repos"));
        Assert.Equal("P.da-monorepo.slnx", IdeSolution.NameFor(@"P:\"));
    }
}
