namespace DragoAnt.MonoRepo.Tests;

/// <summary>The file in git checkouts and worktrees.</summary>
public sealed class GitTests(Feed feed)
{
    [Fact]
    public void Git_does_not_see_the_file_in_a_checkout_or_a_worktree_and_one_repository_is_one_source()
    {
        using var w = new Workspace(feed);
        w.Git("core", "init", "-q");
        w.Git("core", "remote", "add", "origin", "https://example.com/acme/core-repo.git");
        w.Git("core", "add", ".");
        w.Git("core", "commit", "-q", "-m", "x");
        w.Git("core", "worktree", "add", "-q", "../other-name");
        w.Tool("other-name", "add", "../lib");
        Assert.True(File.Exists(w.At("other-name/.da-monorepo/Directory.MonoRepo.props")));
        Assert.Equal("", w.Git("other-name", "status", "--porcelain", "--untracked-files=all"));
        // One folder that hides itself: nothing else is new, and nothing of git is changed.
        Assert.Equal([".da-monorepo", ".git", "Acme.Core"], Directory.GetFileSystemEntries(w.At("other-name")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(".da-monorepo", w.Read("core/.git/info/exclude"));

        w.Tool(".", "add", "other-name", "--at", ".");
        Assert.Contains("Source=\"acme/core-repo\"", w.Read(LevelFile.Of(".")));
    }
}
