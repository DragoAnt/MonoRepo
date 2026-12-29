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
        Assert.DoesNotContain("Acme.Core", w.Tool(".", "status"));
    }
}
