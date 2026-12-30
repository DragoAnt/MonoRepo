namespace DragoAnt.MonoRepo.Tests;

/// <summary>Which checkouts are the same repository.</summary>
public sealed class SourceNameTests(Feed feed)
{
    [Theory]
    [InlineData("https://dev.azure.com/acme/shop/_git/core", "acme/shop/core")]
    [InlineData("https://acme@dev.azure.com/acme/shop/_git/core", "acme/shop/core")]
    [InlineData("git@ssh.dev.azure.com:v3/acme/shop/core", "acme/shop/core")]
    [InlineData("https://gitlab.com/acme/a/libs/core.git", "acme/a/libs/core")]
    [InlineData("ssh://git@gitlab.example.com:2222/acme/a/libs/core.git", "acme/a/libs/core")]
    [InlineData("git@gitlab.com:acme/a/libs/core.git", "acme/a/libs/core")]
    [InlineData("https://acme.visualstudio.com/DefaultCollection/shop/_git/core", "acme/shop/core")]
    [InlineData("acme@vs-ssh.visualstudio.com:v3/acme/shop/core", "acme/shop/core")]
    [InlineData("https://dev.azure.com/acme/_git/core", "acme/core/core")]
    [InlineData("https://tfs.example.com/DefaultCollection/shop/_git/core", "shop/core")]
    [InlineData("https://bitbucket.example.com/scm/acme/core.git", "acme/core")]
    [InlineData("ssh://git@bitbucket.example.com:7999/acme/core.git", "acme/core")]
    [InlineData("C:\\backup\\acme\\core.git", "acme/core")]
    [InlineData("/srv/git/acme/core.git", "acme/core")]
    [InlineData("file:///srv/git/acme/core.git", "acme/core")]
    [InlineData("git@github.com:acme/core.git", "acme/core")]
    public void The_path_of_the_address_is_the_name_and_https_or_ssh_does_not_matter(string address, string name)
    {
        using var w = new Workspace(feed);
        w.Git("core", "init", "-q");
        w.Git("core", "remote", "add", "origin", address);
        w.Tool(".", "add", "core", "--at", ".");
        Assert.Contains($"Source=\"{name}\"", w.Read(LevelFile.Of(".")));
    }

    [Fact]
    public void A_skip_by_the_ending_of_a_name_counts_after_the_name_got_longer()
    {
        using var w = new Workspace(feed);
        w.Git("core", "init", "-q");
        w.Git("core", "remote", "add", "origin", "https://example.com/acme/team/core.git");
        w.Tool(".", "add", "core", "--at", ".");
        w.Tool(".", "skip", "core", "--at", ".");
        w.Write(LevelFile.Of("."), w.Read(LevelFile.Of(".")).Replace("'Source','acme/team/core'", "'Source','team/core'"));
        Assert.Equal("Acme.Core", w.Taken("."));
        w.Tool(".", "skip", "core", "--at", ".");
        Assert.Equal("", w.Taken("."));
        // The whole name goes first.
        w.Tool(".", "unskip", "team/core", "--at", ".");
        Assert.Equal("", w.Taken("."));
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
        Assert.DoesNotContain("Acme.Core", w.Taken("."));
        w.Tool(".", "unskip", "common", "--at", ".");
        Assert.Contains("Acme.Core", w.Taken("."));
    }
}
