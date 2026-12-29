namespace DragoAnt.MonoRepo.Tests;

/// <summary>Packages that are more than an assembly.</summary>
public sealed class PackageKindTests(Feed feed)
{
    [Fact]
    public void Analyzers_and_native_files_beside_an_assembly_keep_the_package()
    {
        using var w = new Workspace(feed);
        foreach (var (name, folder) in new[] { ("Acme.Mix", "analyzers/dotnet/cs"), ("Acme.Native", "Runtimes/win-x64/native") })
            w.Write($"mix/{name}/{name}.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework></PropertyGroup><ItemGroup><None Include=\"x.bin\" Pack=\"true\" PackagePath=\"{folder}\" /></ItemGroup></Project>");
        var added = w.Tool(".", "add", "mix", "--at", ".");
        Assert.Contains("Acme.Mix stays a package: it brings an analyzer", added);
        Assert.Contains("Acme.Native stays a package: it brings native files", added);
    }

    [Fact]
    public void Runtime_assets_that_are_excluded_are_not_copied()
    {
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine(1);", "Acme.Core");
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace("Include=\"Acme.Core\"", "Include=\"Acme.Core\" ExcludeAssets=\"runtime\""));
        w.Tool("app", "add", "../core", "--at", ".");
        Assert.Contains("MonoRepo:", w.Tool("app", "dotnet", "build", "App"));
        Assert.Empty(Directory.GetFiles(w.At("app/App/bin"), "Acme.Core.dll", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_source_generator_runs_from_source_and_a_package_with_build_files_stays()
    {
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine(Acme.Generated.Name);", "Acme.Generator;Acme.Build");
        var added = w.Tool("app", "add", "../tools", "--at", ".");
        Assert.Contains("Acme.Generator (analyzer)", added);
        Assert.Contains("stays a package: it brings build files", added);
        w.Dotnet("app", "build", "App");
        Assert.Equal("generator-package", w.RunApp());
        var output = w.Tool("app", "dotnet", "build", "App");
        Assert.DoesNotContain("DAMR", output);
        Assert.DoesNotContain("Acme.Build ->", output);
        Assert.Equal("generator-source", w.RunApp());

        w.Tool("app", "use", "Acme.Build", "--at", ".");
        Assert.Contains("Acme.Build ->", w.Tool("app", "dotnet", "build", "App"));
        w.Tool("app", "unuse", "Acme.Build", "--at", ".");
        Assert.DoesNotContain("Acme.Build ->", w.Tool("app", "dotnet", "build", "App"));
    }
}
