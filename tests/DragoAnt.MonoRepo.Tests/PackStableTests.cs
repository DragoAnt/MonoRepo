namespace DragoAnt.MonoRepo.Tests;

/// <summary>What pack proves is what it packed now, and what a consumer took as a package.</summary>
public sealed class PackStableTests(Feed feed)
{
    [Fact]
    public void A_library_that_packs_in_its_build_is_built_again()
    {
        using var w = PackChain.Create(feed);
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<PropertyGroup>", "<PropertyGroup><GeneratePackageOnBuild>true</GeneratePackageOnBuild>"));
        w.Dotnet("core", "build", "Acme.Core", "-c", "Release");
        w.Write("core/Acme.Core/Core.cs", w.Read("core/Acme.Core/Core.cs").Replace("core-source", "core-new"));
        // As tools that take the version from git write it.
        w.Write("core/Directory.Build.props", w.Read("core/Directory.Build.props").Replace("3.0.0<", "3.0.0+abc<"));

        w.Tool("app", "pack", "App");

        using var zip = System.IO.Compression.ZipFile.OpenRead(w.At("app/.da-monorepo/packages/Acme.Core.3.0.0.nupkg"));
        using var assembly = new MemoryStream();
        using (var entry = zip.Entries.Single(e => e.Name == "Acme.Core.dll").Open()) entry.CopyTo(assembly);
        Assert.Contains("core-new", System.Text.Encoding.Unicode.GetString(assembly.ToArray(), (int)(assembly.Length % 2), (int)(assembly.Length / 2 * 2)) + System.Text.Encoding.Unicode.GetString(assembly.ToArray(), 1, (int)((assembly.Length - 1) / 2 * 2)));
    }

    [Fact]
    public void A_project_reference_is_no_proof_of_a_package()
    {
        using var w = PackChain.Create(feed);
        w.WriteApp("System.Console.WriteLine(Acme.Core.Name);", "Acme.Mix");
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace("<PackageReference Include=\"Acme.Mix\" Version=\"2.0.0\" />", "<ProjectReference Include=\"../../core/Acme.Core/Acme.Core.csproj\" />"));
        Assert.Contains("Acme.Core 3.0.0 was packed, and no consumer took it. Name a consumer that references it as a package", w.ToolFails(1, "app", "pack", "App"));
    }

    [Fact]
    public void A_version_for_a_repository_is_for_all_its_packages_when_one_has_its_name()
    {
        using var w = PackChain.Create(feed);
        // One repository, acme/Acme.Core, with Acme.Core and Acme.Lib.
        Directory.Move(w.At("lib/Acme.Lib"), w.At("core/Acme.Lib"));
        w.Write("core/Acme.Lib/Acme.Lib.csproj", w.Read("core/Acme.Lib/Acme.Lib.csproj").Replace("Version=\"3.0.0\"", "Version=\"4.0.0\""));
        w.Git("core", "init", "-q");
        w.Git("core", "remote", "add", "origin", "https://example.com/acme/Acme.Core.git");
        w.Tool("app", "remove", "../lib", "--at", ".");
        w.Tool("app", "sync", "--at", ".");

        var said = w.Tool("app", "pack", "App", "--version", "Acme.Core=4.0.0");

        Assert.Contains("Acme.Core 4.0.0 packed", said);
        Assert.Contains("Acme.Lib 4.0.0 packed", said);
    }

    [Fact]
    public void A_pack_that_a_pack_started_does_not_wait_for_itself()
    {
        using var w = PackChain.Create(feed);
        w.Set("DA_MonoRepoPackRuns", w.At("app/.da-monorepo"));
        Assert.Contains("would wait for itself", w.ToolFails(1, "app", "pack", "App"));
    }

    [Fact]
    public async Task A_second_pack_deletes_nothing_while_the_first_works_and_says_what_it_deletes_then()
    {
        using var w = PackChain.Create(feed);
        w.Write("app/.da-monorepo/packages/Acme.Old.1.0.0.nupkg", "");
        w.Write("app/.da-monorepo/pack.lock", "");
        var held = Git.Hold(w.At("app/.da-monorepo/packages"), TimeSpan.FromSeconds(5), () => { });
        var second = Task.Run(() => w.Tool("app", "pack", "App"), TestContext.Current.CancellationToken);
        Assert.NotSame(second, await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken)));
        Assert.True(File.Exists(w.At("app/.da-monorepo/packages/Acme.Old.1.0.0.nupkg")));
        await held.DisposeAsync();
        var said = await second;
        Assert.Contains("made by the last run: Acme.Old.1.0.0.nupkg", said);
        Assert.False(File.Exists(w.At("app/.da-monorepo/pack.lock")));
    }
}
