namespace DragoAnt.MonoRepo.Tests;

/// <summary>da-monorepo install, and the switch in plain dotnet commands.</summary>
public sealed class InstallTests(Feed feed)
{
    const string On = "-p:DA_MonoRepoEnabled=true";

    [Fact]
    public void Status_knows_the_version_and_a_change_and_install_repairs_it()
    {
        using var w = new Workspace(feed);
        Assert.Contains("not installed", w.Tool(".", "status"));
        Assert.Contains("it was not installed", w.Tool(".", "uninstall"));
        Assert.Contains("loads it", w.Tool(".", "install"));
        Assert.Contains($"installed {Program.Version}", w.Tool(".", "status"));

        var hook = Directory.GetFiles(w.At("user"), "DragoAnt.MonoRepo.props", SearchOption.AllDirectories).Single();
        File.WriteAllText(hook, File.ReadAllText(hook).Replace($">{Program.Version}<", ">0.0.1<"));
        Assert.Contains($"of version 0.0.1, this tool is {Program.Version}", w.ToolFails(1, ".", "status"));
        w.Tool(".", "install");
        w.Tool(".", "status");

        File.WriteAllText(hook, $"<Project><PropertyGroup><DA_MonoRepoInstalled>{Program.Version}</DA_MonoRepoInstalled></PropertyGroup></Project>");
        w.ToolFails(1, ".", "status");
    }

    [Fact]
    public void Installed_it_waits_for_the_switch_from_the_command_line_or_the_repository()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../core", "../lib", "--at", "..");
        w.Dotnet("app", "build", "App", On);
        Assert.Equal("lib-package+core-package", w.RunApp());

        w.Tool("app", "install");
        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp());
        w.Dotnet("app", "build", "App", On);
        Assert.Equal("lib-source+core-source", w.RunApp());

        w.Write("Directory.Build.props", "<Project><PropertyGroup><DA_MonoRepoEnabled>true</DA_MonoRepoEnabled></PropertyGroup></Project>");
        Assert.Contains("MonoRepo:", w.Dotnet("app", "build", "App", "--no-incremental"));
        Assert.DoesNotContain("MonoRepo:", w.Dotnet("app", "build", "App", "-p:DA_MonoRepoEnabled=false"));
        Assert.DoesNotContain("MSB4011", w.Tool("app", "dotnet", "build", "App"));

        w.Tool("app", "uninstall");
        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp());
        Assert.Empty(Directory.GetFiles(w.At("user"), "*", SearchOption.AllDirectories));
    }
}
