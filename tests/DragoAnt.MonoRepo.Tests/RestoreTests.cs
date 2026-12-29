namespace DragoAnt.MonoRepo.Tests;

/// <summary>A restore that does not fit the switch.</summary>
public sealed class RestoreTests(Feed feed)
{
    [Fact]
    public void A_restore_from_before_the_switch_is_an_error()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../lib", "--at", ".");
        w.Dotnet("app", "restore", "App");
        Assert.Contains("error DAMR002", w.ToolFails(1, "app", "dotnet", "build", "App", "--no-restore"));
    }
}
