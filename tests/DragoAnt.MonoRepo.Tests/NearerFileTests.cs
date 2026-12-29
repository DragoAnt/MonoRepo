namespace DragoAnt.MonoRepo.Tests;

/// <summary>A folder that differs from what is above it.</summary>
public sealed class NearerFileTests(Feed feed)
{
    [Fact]
    public void A_nearer_file_replaces_skips_or_clears_what_the_global_one_lists()
    {
        using var w = new Workspace(feed);
        w.WriteApp(folder: "work/app");
        w.Write("core/Acme.Only/Acme.Only.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Tool(".", "add", "core", "lib", "--global");

        w.Write("work/core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj"));
        w.Write("work/core/Acme.Core/Core.cs", w.Read("core/Acme.Core/Core.cs").Replace("core-source", "core-worktree"));
        w.Tool("work", "add", "core", "--at", ".");
        // One repository is one source: what only the other checkout makes goes with it.
        Assert.DoesNotContain("Acme.Only", w.Tool("work", "status"));
        w.Tool("work", "dotnet", "build", "app/App");
        Assert.Equal("lib-source+core-worktree", w.RunApp("work/app"));

        w.Tool("work", "skip", "lib", "--at", ".");
        w.Tool("work", "attach", "Acme.Core", "--to", "App", "--at", ".");
        w.Tool("work", "dotnet", "build", "app/App");
        Assert.Equal("lib-package+core-worktree", w.RunApp("work/app"));
        w.Tool("work", "unskip", "lib", "--at", ".");

        w.Tool("work/app", "clear", "--at", ".");
        w.Tool("work/app", "dotnet", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp("work/app"));
        w.Tool("work/app", "clear", "--undo", "--at", ".");
        w.Tool("work/app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-worktree", w.RunApp("work/app"));
    }
}
