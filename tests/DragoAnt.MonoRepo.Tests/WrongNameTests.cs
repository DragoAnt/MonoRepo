namespace DragoAnt.MonoRepo.Tests;

/// <summary>Names that nothing has.</summary>
public sealed class WrongNameTests(Feed feed)
{
    [Fact]
    public void They_are_refused_with_what_there_is()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        Assert.Contains("Repositories: core", w.ToolFails(1, ".", "skip", "nope", "--at", "."));
        Assert.Contains("no list has a package 'Acme.Croe'", w.ToolFails(1, ".", "attach", "Acme.Croe", "--to", "App", "--at", "."));
        Assert.Contains("empty name", w.ToolFails(1, ".", "add", "", "--at", "."));
        w.Write("bad.slnx", "<Solution");
        Assert.Contains("cannot be read", w.ToolFails(1, ".", "slnx", "bad.slnx"));
    }
}
