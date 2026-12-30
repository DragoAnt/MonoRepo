namespace DragoAnt.MonoRepo.Tests;

/// <summary>What a repository looks like from inside: a library that gets a listed package only through another project of it.</summary>
public sealed class LeakTests(Feed feed)
{
    Workspace Repository(string client = "")
    {
        var w = new Workspace(feed);
        w.Write("shop/Inner/Inner.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include=\"Acme.Core\" Version=\"{Feed.Version}\" /></ItemGroup></Project>");
        w.Write("shop/Inner/Inner.cs", "public static class Inner { public static string Name => Acme.Core.Name; }");
        w.Write("shop/Client/Client.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFrameworks>net$(NETCoreAppMaximumVersion)</TargetFrameworks>{client}</PropertyGroup><ItemGroup><ProjectReference Include=\"../Inner/Inner.csproj\" /></ItemGroup></Project>");
        w.Write("shop/Client/Client.cs", "public static class Client { public static string Name => Acme.Core.Name + Inner.Name; }");
        w.Write("shop/Alone/Alone.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework></PropertyGroup></Project>");
        w.Tool(".", "add", "core", "--at", ".");
        return w;
    }

    [Fact]
    public void A_library_that_gets_the_source_through_another_project_is_not_packed()
    {
        using var w = Repository();

        Assert.Contains("error DAMR004", w.ToolFails(1, "shop", "dotnet", "pack", "Client", "-o", "../out"));
        Assert.False(Directory.Exists(w.At("out")) && Directory.GetFiles(w.At("out")).Length > 0);

        w.Tool("shop", "dotnet", "pack", "Alone", "-o", "../out");
        w.Dotnet("shop", "pack", "Client", "-o", "../out");
        Assert.True(File.Exists(w.At("out/Client.1.0.0.nupkg")));
    }

    [Fact]
    public void Such_a_library_that_packs_on_build_builds_without_the_package()
    {
        using var w = Repository("<GeneratePackageOnBuild>true</GeneratePackageOnBuild>");

        w.Tool("shop", "dotnet", "build", "Client");
        Assert.Empty(Directory.GetFiles(w.At("shop/Client/bin"), "*.nupkg", SearchOption.AllDirectories));

        w.Dotnet("shop", "build", "Client");
        Assert.Single(Directory.GetFiles(w.At("shop/Client/bin"), "*.nupkg", SearchOption.AllDirectories));
    }

    [Fact]
    public void Two_lists_that_disagree_stop_the_build_instead_of_the_program()
    {
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine(Acme.Lib.Name + Acme.Core.Name);", "Acme.Lib;Acme.Core");
        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool("app", "skip", "Acme.Core", "--at", ".");

        var said = w.ToolFails(1, ".", "dotnet", "build", "app/App");
        Assert.Contains("error DAMR006", said);
        Assert.Contains("takes the package Acme.Core, and Acme.Lib.csproj was built with its source project", said);

        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-packagecore-package", w.RunApp());
    }

    [Fact]
    public void A_project_that_says_no_is_named()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/Directory.Build.props", "<Project><PropertyGroup><DA_MonoRepoEnabled>false</DA_MonoRepoEnabled></PropertyGroup></Project>");
        w.Tool(".", "add", "core", "lib", "--at", ".");

        Assert.Contains("MonoRepo: App is built with packages: DA_MonoRepoEnabled is false", w.Tool("app", "dotnet", "build", "App", "-tl:off"));
    }
}
