namespace DragoAnt.MonoRepo.Tests;

/// <summary>Packages that are more than an assembly.</summary>
public sealed class PackageKindTests(Feed feed)
{
    [Fact]
    public void What_only_NuGet_can_choose_keeps_the_package()
    {
        using var w = new Workspace(feed);
        foreach (var (name, folder) in new[] { ("Acme.PerFramework", "build/net8.0"), ("Acme.Native", "Runtimes/win-x64/native") })
            w.Write($"other/{name}/{name}.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework></PropertyGroup><ItemGroup><None Include=\"x.bin\" Pack=\"true\" PackagePath=\"{folder}\" /></ItemGroup></Project>");
        var added = w.Tool(".", "add", "other", "--at", ".");
        Assert.Contains("Acme.PerFramework stays a package: it brings build files per target framework", added);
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
    public void Build_files_a_generator_and_its_helper_come_from_source_and_go_again()
    {
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine($\"{Acme.Generated.Name} {Acme.Extra.Name} {Acme.Mix.Name} {Acme.Mixed.Name}\");", "Acme.Generator;Acme.Build;Acme.Mix");
        Assert.DoesNotContain("stays a package", w.Tool("app", "add", "../tools", "../mix", "--at", "."));
        const string package = "generator-package extra-package lib-package mix-package", source = "generator-source extra-source lib-source mix-source";
        w.Dotnet("app", "build", "App");
        Assert.Equal(package, w.RunApp());

        Assert.DoesNotContain("warning", w.Tool("app", "dotnet", "build", "App"));
        Assert.Equal(source, w.RunApp());
        Assert.Contains("source", w.Tool("app", "dotnet", "msbuild", "App", "-getProperty:AcmeOrigin"));

        // The helper of a rebuilt generator is found, and a changed build file counts in the same build.
        w.Write("mix/Helper/Helper.cs", w.Read("mix/Helper/Helper.cs").Replace("mix-source", "mix-changed"));
        w.Write("tools/Acme.Build/src/Extra.cs", w.Read("tools/Acme.Build/src/Extra.cs").Replace("extra-source", "extra-changed"));
        Assert.DoesNotContain("warning", w.Tool("app", "dotnet", "build", "App"));
        Assert.Equal(source.Replace("extra-source", "extra-changed").Replace("mix-source", "mix-changed"), w.RunApp());

        w.Dotnet("app", "build", "App");
        Assert.Equal(package, w.RunApp());
    }
}
