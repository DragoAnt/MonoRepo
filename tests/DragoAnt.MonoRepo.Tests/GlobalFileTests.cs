namespace DragoAnt.MonoRepo.Tests;

/// <summary>One file for every folder of the machine.</summary>
public sealed class GlobalFileTests(Feed feed)
{
    [Fact]
    public void The_global_file_serves_every_folder_and_enable_switches_it_on()
    {
        using var w = new Workspace(feed);
        w.WriteApp(folder: "one");
        w.WriteApp(folder: "far/away/two");
        w.Tool(".", "install");
        w.Tool(".", "add", "core", "lib", "--global");
        w.Tool(".", "enable", "--global");
        w.Dotnet("one", "build", "App");
        w.Dotnet("far/away/two", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp("one"));
        Assert.Equal("lib-source+core-source", w.RunApp("far/away/two"));

        w.Tool("one", "disable", "--at", ".");
        w.Dotnet("one", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp("one"));
    }

    [Fact]
    public void The_tool_and_a_build_look_for_it_in_the_same_place_in_the_user_folder()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "install");
        w.Set("DA_MonoRepoGlobalFile", "");

        // Nothing is written: this is the folder of whoever runs the tests.
        var build = w.Dotnet(".", "msbuild", "core/Acme.Core", "-getProperty:DA_MonoRepoGlobalFile").Trim();

        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dragoant", "Directory.MonoRepo.props");
        Assert.Equal(expected, LevelFile.GlobalPath);
        Assert.Equal(expected, Path.GetFullPath(build));
    }
}
