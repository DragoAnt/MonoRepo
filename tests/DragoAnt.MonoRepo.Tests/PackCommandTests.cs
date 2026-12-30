namespace DragoAnt.MonoRepo.Tests;

/// <summary>da-monorepo pack: the files that are pushed are the files the consumer was tested with.</summary>
public sealed class PackCommandTests(Feed feed)
{
    [Fact]
    public void The_packages_a_consumer_uses_are_packed_lowest_first_and_the_consumer_is_built_with_them()
    {
        using var w = PackChain.Create(feed);
        w.Git("app", "init", "-q");

        var said = w.Tool("app", "pack", "App");

        Assert.Equal("lib-source+core-source", w.RunApp());
        Assert.Matches(@"Push in this order[^\n]*\n\s+Acme\.Core\.3\.0\.0\.nupkg\s+Acme\.Lib\.3\.0\.1\.nupkg", said);
        Assert.DoesNotContain("Acme.Mix", said);
        Assert.Contains("App.csproj has no test project", said);
        Assert.True(File.Exists(w.At("app/.da-monorepo/packages/Acme.Core.3.0.0.nupkg")));
        Assert.DoesNotContain(".da-monorepo/", w.Git("app", "status", "--porcelain"));
        Assert.Contains("Version=\"2.0.0\"", w.Read("app/App/App.csproj"));
        // The user's own package cache never sees them.
        Assert.False(Directory.Exists(Path.Combine(feed.Root, "packages", "acme.core", "3.0.0")));
    }

    [Fact]
    public void A_second_run_takes_the_new_code_of_the_same_version()
    {
        using var w = PackChain.Create(feed);
        w.Tool("app", "pack", "App");
        w.Write("core/Acme.Core/Core.cs", """namespace Acme; public static class Core { public static string Name => "core-again"; }""");

        w.Tool("app", "pack", "App");

        Assert.Equal("lib-source+core-again", w.RunApp());
    }

    [Fact]
    public void A_version_that_is_published_is_taken_from_the_feed_so_a_change_without_a_new_version_shows()
    {
        using var w = PackChain.Create(feed, core: "2.0.0", asked: "2.0.0");

        var said = w.Tool("app", "pack", "App");

        Assert.Contains("Acme.Core 2.0.0 is published already", said);
        Assert.Equal("lib-source+core-package", w.RunApp());
        Assert.False(File.Exists(w.At("app/.da-monorepo/packages/Acme.Core.2.0.0.nupkg")));
    }

    [Fact]
    public void Package_validation_finds_the_version_it_compares_with_in_the_users_cache()
    {
        using var w = PackChain.Create(feed);
        w.Dotnet("app", "restore", "App");
        Assert.True(Directory.Exists(Path.Combine(feed.Root, "packages", "acme.core", "2.0.0")));
        w.Write("core/Directory.Build.props", "<Project><PropertyGroup><Version>3.0.0</Version><EnablePackageValidation>true</EnablePackageValidation></PropertyGroup></Project>");
        // As late as a repository can say it.
        w.Write("core/Directory.Build.targets", "<Project><PropertyGroup><PackageValidationBaselineVersion>2.0.0</PackageValidationBaselineVersion></PropertyGroup></Project>");

        Assert.Contains("Acme.Core 3.0.0 packed", w.Tool("app", "pack", "App"));

        // It does compare: a member that is gone is found.
        w.Write("core/Acme.Core/Core.cs", """namespace Acme; public static class Core { public static string Other => "core"; }""");
        Assert.Contains("CP0002", w.ToolFails(1, "app", "pack", "App"));
    }

    [Fact]
    public void A_comma_in_the_path_is_part_of_it()
    {
        using var w = PackChain.Create(feed);
        w.WriteApp(folder: "Smith, John's/app");
        w.Tool("Smith, John's/app", "add", "../../core", "../../lib", "--at", ".");

        w.Tool("Smith, John's/app", "pack", "App");

        Assert.Equal("lib-source+core-source", w.RunApp("Smith, John's/app"));
    }
}
