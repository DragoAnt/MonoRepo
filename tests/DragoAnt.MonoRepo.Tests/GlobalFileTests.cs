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
    public void A_folder_below_the_global_list_reads_it_once()
    {
        using var w = new Workspace(feed);
        w.Set("DA_MonoRepoGlobalFile", w.At("data/.da-monorepo/Directory.MonoRepo.props"));
        Directory.CreateDirectory(w.At("data"));
        w.WriteApp(folder: "data/temp/app");
        w.Tool(".", "add", "core", "--global");
        w.Write("two/Acme.Two/Acme.Two.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Tool(".", "add", "two", "--at", ".");
        w.Tool("data/temp/app", "add", "../../../lib", "--at", ".");

        Assert.DoesNotContain("MSB4011", w.Tool("data/temp/app", "dotnet", "build", "App", "-tl:off"));
        Assert.Equal("lib-source+core-source", w.RunApp("data/temp/app"));
        using var json = System.Text.Json.JsonDocument.Parse(w.Tool("data/temp/app", "status", "--json"));
        // The global one, the one above it, and its own: the tool and a build agree.
        Assert.Equal(3, json.RootElement.GetProperty("files").GetArrayLength());
        var project = "-getItem:DA_MonoRepoPackage";
        Assert.Contains("Acme.Two", w.Tool("data/temp/app", "dotnet", "msbuild", "App", project));

        // Without a list of its own.
        w.Tool("data/temp/app", "remove", "../../../lib", "--at", ".");
        Directory.Delete(w.At("data/temp/app/.da-monorepo"), true);
        Assert.DoesNotContain("MSB4011", w.Tool("data/temp/app", "dotnet", "build", "App", "-tl:off"));
        Assert.Contains("Acme.Two", w.Tool("data/temp/app", "dotnet", "msbuild", "App", project));
        w.Tool("data/temp/app", "install");
        Assert.Contains("Acme.Two", w.Dotnet("data/temp/app", "msbuild", "App", project, "-p:DA_MonoRepoEnabled=true"));
    }

    [Fact]
    public void The_tool_and_a_build_look_for_it_in_the_same_place_in_the_user_folder()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "install");
        w.Set("DA_MonoRepoGlobalFile", "");

        // Nothing is written: this is the folder of whoever runs the tests.
        var build = w.Dotnet(".", "msbuild", "core/Acme.Core", "-getProperty:DA_MonoRepoGlobalFile").Trim();

        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ".da-monorepo", "Directory.MonoRepo.props");
        Assert.Equal(expected, LevelFile.GlobalPath);
        Assert.Equal(expected, Path.GetFullPath(build));
    }
}
