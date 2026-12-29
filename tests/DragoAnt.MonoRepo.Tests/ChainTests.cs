namespace DragoAnt.MonoRepo.Tests;

/// <summary>A swapped project that itself uses a swapped package.</summary>
public sealed class ChainTests(Feed feed)
{
    [Fact]
    public void A_chain_of_checkouts_is_built_from_source_and_back()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../core", "../lib", "--at", ".");

        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp());

        var output = w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp());
        Assert.Contains("MonoRepo: App (net", output);
        Assert.Contains($"Acme.Lib -> {w.At("lib/Acme.Lib/Acme.Lib.csproj")}", output);
        Assert.Contains($"Acme.Core -> {w.At("core/Acme.Core/Acme.Core.csproj")}", output);

        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-package", w.RunApp());
    }
}
