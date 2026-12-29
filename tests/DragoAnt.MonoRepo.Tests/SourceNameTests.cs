namespace DragoAnt.MonoRepo.Tests;

/// <summary>Which checkouts are the same repository.</summary>
public sealed class SourceNameTests(Feed feed)
{
    [Fact]
    public void Two_owners_can_have_a_repository_of_one_name()
    {
        using var w = new Workspace(feed);
        foreach (var (folder, owner) in new[] { ("core", "acme"), ("lib", "other") })
        {
            w.Git(folder, "init", "-q");
            w.Git(folder, "remote", "add", "origin", $"https://example.com/{owner}/common.git");
        }
        w.Tool(".", "add", "core", "--global");
        w.Tool(".", "add", "lib", "--at", ".");
        var status = w.Tool(".", "status");
        Assert.Contains("Packages of acme/common", status);
        Assert.Contains("Packages of other/common", status);
        w.Tool(".", "skip", "acme/common", "--at", ".");
        w.Tool(".", "skip", "acme/common", "--at", ".");
        Assert.DoesNotContain("acme/common", w.Tool(".", "status"));
        w.Tool(".", "unskip", "common", "--at", ".");
        Assert.Contains("Acme.Core", w.Tool(".", "status"));
    }
}
