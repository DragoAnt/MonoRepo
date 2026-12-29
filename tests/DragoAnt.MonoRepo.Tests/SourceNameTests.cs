namespace DragoAnt.MonoRepo.Tests;

/// <summary>Which checkouts are the same repository.</summary>
public sealed class SourceNameTests(Feed feed)
{
    [Theory]
    [InlineData("https://dev.azure.com/acme/shop/_git/core", "shop/core")]
    [InlineData("git@ssh.dev.azure.com:v3/acme/shop/core", "shop/core")]
    [InlineData("git@github.com:acme/core.git", "acme/core")]
    public void Owner_and_name_come_from_any_forge(string address, string name)
    {
        using var w = new Workspace(feed);
        w.Git("core", "init", "-q");
        w.Git("core", "remote", "add", "origin", address);
        w.Tool(".", "add", "core", "--at", ".");
        Assert.Contains($"Source=\"{name}\"", w.Read(LevelFile.FileName));
    }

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
