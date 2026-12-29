namespace DragoAnt.MonoRepo.Tests;

/// <summary>What a build prints.</summary>
public sealed class BuildOutputTests(Feed feed)
{
    [Fact]
    public void The_terminal_logger_shows_the_switch_and_strict_warnings_do_not_fail_it()
    {
        using var w = new Workspace(feed);
        w.WriteApp(properties: "<TreatWarningsAsErrors>true</TreatWarningsAsErrors><MSBuildTreatWarningsAsErrors>true</MSBuildTreatWarningsAsErrors>");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        Assert.Contains("DAMR001", w.Tool("app", "dotnet", "build", "App", "--tl:on"));
        w.Tool("app", "skip", "Acme.Lib", "--at", ".");
        Assert.Contains("DAMR003", w.Tool("app", "dotnet", "build", "App"));
    }

    [Fact]
    public void A_detailed_log_says_why()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../lib", "../tools", "--at=.");
        var log = w.Tool("app", "dotnet", "build", "App", "-v:detailed");
        Assert.Contains($"Nearest file: {w.At("app/Directory.MonoRepo.props")}", log);
        Assert.Contains("listed, but App does not reference it: Acme.Generator", log);
        Assert.Contains("stays a package: Acme.Build (it brings build files", log);
    }

    [Fact]
    public void Without_a_file_it_says_so()
    {
        using var w = new Workspace(feed);
        Assert.Contains("no Directory.MonoRepo.props from", w.Tool("app/..", "dotnet", "--version"));
    }
}
