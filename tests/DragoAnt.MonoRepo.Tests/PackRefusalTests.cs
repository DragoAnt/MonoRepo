namespace DragoAnt.MonoRepo.Tests;

/// <summary>da-monorepo pack stops before it says "push" when the packages would not carry the change.</summary>
public sealed class PackRefusalTests(Feed feed)
{
    [Fact]
    public void A_library_that_asks_for_the_old_version_stops_it()
    {
        using var w = PackChain.Create(feed, asked: "2.0.0");

        var said = w.ToolFails(1, "app", "pack", "App");

        Assert.Contains("Acme.Lib asks for Acme.Core 2.0.0, and the checkout makes 3.0.0", said);
        Assert.DoesNotContain("Push in this order", said);
    }

    [Fact]
    public void With_every_version_published_there_is_nothing_to_prove()
    {
        using var w = PackChain.Create(feed, "2.0.0", "2.0.0", "2.0.0");

        Assert.Contains("Nothing to publish", w.ToolFails(1, "app", "pack", "App"));
    }

    [Fact]
    public void An_assembly_left_over_from_a_source_build_stops_it()
    {
        using var w = PackChain.Create(feed);
        w.Dotnet("tools", "build", "Acme.Build", "-o", w.At("lib/extra"), "-p:AssemblyVersion=9999.0.0.0");
        w.Write("lib/Directory.Build.targets", """<Project><ItemGroup><None Include="$(MSBuildThisFileDirectory)extra/Acme.Build.dll" Pack="true" PackagePath="tools" /></ItemGroup></Project>""");

        Assert.Contains("tools/Acme.Build.dll in the package Acme.Lib is left over from a build with source projects", w.ToolFails(1, "app", "pack", "App"));
    }

    [Fact]
    public void A_folder_with_anything_in_it_is_refused_and_a_folder_of_ones_own_is_used()
    {
        using var w = PackChain.Create(feed);
        w.Write("full/cache/mine/important.txt", "mine");

        Assert.Contains("is not empty", w.ToolFails(1, "app", "pack", "App", "-o", "../full"));
        Assert.Equal("mine", w.Read("full/cache/mine/important.txt"));
        w.Tool("app", "pack", "App", "-o", "../out");
        Assert.Equal(["Acme.Core.3.0.0.nupkg", "Acme.Lib.3.0.1.nupkg"], Directory.GetFileSystemEntries(w.At("out")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_consumer_without_a_listed_package_is_an_error()
    {
        using var w = PackChain.Create(feed);
        w.WriteApp("System.Console.WriteLine();", "Acme.Build", folder: "other");
        w.Tool("other", "add", "../core", "--at", ".");

        Assert.Contains("uses no package of a listed checkout", w.ToolFails(1, "other", "pack", "App"));
    }

    [Fact]
    public void A_checkout_whose_release_tag_gives_the_version_needs_it_on_the_command_line()
    {
        using var w = PackChain.Create(feed, core: "9999.0.0");

        Assert.Contains("Say which one you will release: --version core=<version>", w.ToolFails(1, "app", "pack", "App"));
        Assert.Contains("'cores'", w.ToolFails(1, "app", "pack", "App", "--version", "cores=3.0.0"));

        Assert.Contains("Acme.Core.3.0.0.nupkg", w.Tool("app", "pack", "App", "--version", "core=3.0.0"));
        Assert.Equal("lib-source+core-source", w.RunApp());
    }

    [Fact]
    public void A_new_package_that_no_consumer_took_is_not_proved()
    {
        // Lib asks for the new Core, but nobody raised the version of Lib: the consumer gets the published Lib, and the old Core.
        using var w = PackChain.Create(feed, lib: "2.0.0");

        var said = w.ToolFails(1, "app", "pack", "App");

        Assert.Contains("Acme.Core 3.0.0 was packed, and no consumer took it. Acme.Lib 2.0.0 is published already and asks for an older one", said);
        Assert.DoesNotContain("Push in this order", said);
    }
}
