using System.Text.Json;

namespace DragoAnt.MonoRepo.Tests;

/// <summary>What a stable version must not get wrong, because old versions stay on people's machines.</summary>
public sealed class StableTests(Feed feed)
{
    [Fact]
    public void A_list_of_a_newer_version_is_never_written_again()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        var newer = w.Read(LevelFile.Of(".")).Replace("Format=\"1\"", "Format=\"2\"").Replace("Kind=", "Sort=");
        w.Write(LevelFile.Of("."), newer);
        w.Write("core/Core.slnx", "<Solution />");
        foreach (var arguments in new[] { new[] { "dotnet", "--version" }, ["sync"], ["skip", "Acme.Core"], ["add", "lib"], ["status"] })
            Assert.Contains("was written by a newer da-monorepo (format 2)", w.ToolFails(1, ".", arguments));
        Assert.Equal(newer, w.Read(LevelFile.Of(".")));
    }

    [Fact]
    public void An_entry_by_hand_without_a_path_is_a_message()
    {
        using var w = new Workspace(feed);
        w.Write(LevelFile.Of("."), "<Project><ItemGroup><DA_MonoRepoPackage Include=\"Acme.Core\" /></ItemGroup></Project>");
        foreach (var arguments in new[] { new[] { "status" }, ["skip", "Acme.Core"] })
            Assert.Contains("Acme.Core has no Path, the project that makes the package", w.ToolFails(1, ".", arguments));
    }

    [Fact]
    public void How_a_list_finds_the_one_above_is_written_again_with_each_change()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        var good = w.Read(LevelFile.Of("."));
        w.Write(LevelFile.Of("."), good.Replace("_DA_MonoRepoOverGlobal", "_DA_MonoRepoOfYesterday"));
        w.Tool(".", "sync");
        Assert.Contains("_DA_MonoRepoOverGlobal", w.Read(LevelFile.Of(".")));
        Assert.DoesNotContain("_DA_MonoRepoOfYesterday", w.Read(LevelFile.Of(".")));
    }

    [Fact]
    public void Status_gives_a_program_codes_and_a_format()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        Directory.Delete(w.At("core"), true);
        using var json = JsonDocument.Parse(w.ToolFails(1, ".", "status", "--json"));
        Assert.Equal(1, json.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(["source-missing", "project-missing"], json.RootElement.GetProperty("problems").EnumerateArray().Select(p => p.GetProperty("code").GetString()));
    }

    [Fact]
    public void A_list_above_the_tool_does_not_count_elsewhere()
    {
        using var w = new Workspace(feed);
        w.Tool("lib", "add", "../core", "--at", ".");
        var tool = Path.GetDirectoryName(typeof(LevelFile).Assembly.Location)!;
        foreach (var file in Directory.GetFiles(tool, "*", SearchOption.AllDirectories).Where(f => Path.GetRelativePath(tool, f) is var r && (r.StartsWith("msbuild") || r.StartsWith("da-monorepo.") || r.StartsWith("Microsoft.VisualStudio."))))
        {
            var to = Path.Combine(w.At("lib/tool"), Path.GetRelativePath(tool, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
        using var json = JsonDocument.Parse(w.Dotnet("mix", "exec", w.At("lib/tool/da-monorepo.dll"), "status", "--json"));
        Assert.Equal(0, json.RootElement.GetProperty("packages").GetArrayLength());
    }

    [Fact]
    public void In_a_git_hook_a_checkout_keeps_its_own_name()
    {
        using var w = new Workspace(feed);
        foreach (var repository in new[] { "core", "lib" })
        {
            w.Git(repository, "init", "-q");
            w.Git(repository, "remote", "add", "origin", $"https://example.com/acme/{repository}.git");
        }
        w.Set("GIT_DIR", w.At("lib/.git"));
        w.Tool(".", "add", "core", "--at", ".");
        Assert.Contains("Source=\"acme/core\"", w.Read(LevelFile.Of(".")));
    }

    [Fact]
    public void One_repository_switched_on_by_its_list_takes_generators_and_build_files_too()
    {
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine(Acme.Generated.Name + Acme.Extra.Name);", "Acme.Generator;Acme.Build");
        w.Tool("app", "install");
        w.Tool("app", "add", "../tools", "--at", ".");
        w.Tool("app", "enable", "--at", ".");
        w.Dotnet("app", "build", "App");
        Assert.Equal("generator-sourceextra-source", w.RunApp());
    }

    [Fact]
    public async Task A_program_that_is_asked_to_end_ends_by_itself()
    {
        if (OperatingSystem.IsWindows()) return;
        using var w = new Workspace(feed);
        w.WriteApp("""
            using System.Runtime.InteropServices;
            using var end = PosixSignalRegistration.Create(PosixSignal.SIGTERM, s => { s.Cancel = true; File.WriteAllText(args[0] + ".ended", ""); Environment.Exit(7); });
            File.WriteAllText(args[0] + ".started", "");
            Thread.Sleep(60000);
            """, "Acme.Core", "<ImplicitUsings>enable</ImplicitUsings>");
        w.Dotnet("app", "build", "App");
        var program = Directory.GetFiles(w.At("app/App/bin"), "App.dll", SearchOption.AllDirectories).Single();
        using var tool = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("dotnet", ["exec", typeof(LevelFile).Assembly.Location, "dotnet", "exec", program, w.At("signal")]) { WorkingDirectory = w.At("app") })!;
        for (var i = 0; i < 300 && !File.Exists(w.At("signal.started")); i++) await Task.Delay(100, TestContext.Current.CancellationToken);
        System.Diagnostics.Process.Start("kill", ["-TERM", $"{tool.Id}"]).WaitForExit();
        Assert.True(tool.WaitForExit(20000));
        Assert.True(File.Exists(w.At("signal.ended")));
        Assert.Equal(7, tool.ExitCode);
    }

    [Fact]
    public void A_nearer_list_of_the_named_solution_is_read_again_too()
    {
        using var w = new Workspace(feed);
        w.Write("app/App.slnx", "<Solution />");
        w.Tool(".", "add", "lib", "--at", ".");
        w.Tool("app", "add", "../core", "--at", ".");
        w.Write("core/Core.slnx", "<Solution />");
        // Behind -- are the arguments of the program.
        Assert.DoesNotContain("changed: core", w.ToolFails(1, ".", "dotnet", "run", "--", "app/App.slnx"));
        Assert.Contains("changed: core", w.Tool(".", "dotnet", "build", "app/App.slnx"));
    }
}
