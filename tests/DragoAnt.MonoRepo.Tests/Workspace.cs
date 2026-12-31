using System.Diagnostics;

[assembly: AssemblyFixture(typeof(DragoAnt.MonoRepo.Tests.Feed))]

namespace DragoAnt.MonoRepo.Tests;

/// <summary>
/// The packages of four small checkouts, made once: Acme.Lib uses Acme.Core, Acme.Generator is a source generator and
/// Acme.Build brings build files. A package says "package" at run time, a source project says "source".
/// </summary>
public sealed class Feed : IDisposable
{
    public const string Version = "2.0.0";
    const string Framework = "<TargetFrameworks>net$(NETCoreAppMaximumVersion)</TargetFrameworks>";

    public string Root { get; } = Paths.Physical(Directory.CreateTempSubdirectory("da-monorepo-feed-").FullName);

    public Feed() : this(null) { }

    internal Feed(string? sdk)
    {
        if (sdk != null) Write(Root, "global.json", $$"""{ "sdk": { "version": "{{sdk}}", "rollForward": "disable" } }""");
        Write(Root, "nuget.config", $"""
            <configuration>
              <packageSources><clear /><add key="feed" value="{Path.Combine(Root, "feed")}" /></packageSources>
              <config><add key="globalPackagesFolder" value="{Path.Combine(Root, "packages")}" /></config>
            </configuration>
            """);
        // One node: tiny builds side by side are faster without helper processes.
        Write(Root, "Directory.Build.rsp", "-m:1");
        Directory.CreateDirectory(Path.Combine(Root, "feed"));
        WriteCheckouts(Root, "package");
        foreach (var (checkout, name) in new[] { ("core", "Acme.Core"), ("lib", "Acme.Lib"), ("tools", "Acme.Generator"), ("tools", "Acme.Build"), ("mix", "Acme.Mix") })
        {
            var (exit, output) = Workspace.Start(Root, "dotnet", ["pack", Path.Combine(checkout, name), "-o", "feed", $"-p:Version={Version}", "--nologo"], []);
            Assert.True(exit == 0, output);
        }
    }

    public static void WriteCheckouts(string root, string origin)
    {
        // No version in the projects: a checkout builds as 1.0.0, lower than its package, as most do.
        Write(root, "core/Acme.Core/Acme.Core.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Framework}</PropertyGroup></Project>");
        Write(root, "core/Acme.Core/Core.cs", $$"""namespace Acme; public static class Core { public static string Name => "core-{{origin}}"; }""");
        Write(root, "lib/Acme.Lib/Acme.Lib.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{Framework}</PropertyGroup>
            <ItemGroup><PackageReference Include="Acme.Core" Version="{Version}" /></ItemGroup></Project>
            """);
        Write(root, "lib/Acme.Lib/Lib.cs", $$"""namespace Acme; public static class Lib { public static string Name => "lib-{{origin}}+" + Core.Name; }""");
        Write(root, "tools/Acme.Generator/Acme.Generator.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{Framework}<IncludeBuildOutput>false</IncludeBuildOutput><SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking><NoWarn>NU5128</NoWarn></PropertyGroup>
            <ItemGroup><Reference Include="$(RoslynTargetsPath)/bincore/Microsoft.CodeAnalysis.dll;$(RoslynTargetsPath)/bincore/Microsoft.CodeAnalysis.CSharp.dll" Private="false" />
            <None Include="$(MSBuildProjectDirectory)/bin/$(Configuration)/net$(NETCoreAppMaximumVersion)/Acme.Generator.dll" Pack="true" PackagePath="analyzers/dotnet/cs" Visible="false" /></ItemGroup></Project>
            """);
        Write(root, "tools/Acme.Generator/Generator.cs", $$"""
            using Microsoft.CodeAnalysis;
            [Generator] public class Generator : IIncrementalGenerator
            { public void Initialize(IncrementalGeneratorInitializationContext c) => c.RegisterPostInitializationOutput(o =>
                o.AddSource("g.cs", "namespace Acme; static class Generated { public static string Name => \"generator-{{origin}}\"; }")); }
            """);
        Write(root, "tools/Acme.Build/Acme.Build.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{Framework}</PropertyGroup>
            <ItemGroup><None Include="Acme.Build.props" Pack="true" PackagePath="build;buildTransitive" /><Compile Remove="src/**" /><None Include="src/Extra.cs" Pack="true" PackagePath="code/Extra.cs" /></ItemGroup></Project>
            """);
        Write(root, "tools/Acme.Build/Acme.Build.props", $"""<Project><PropertyGroup><AcmeOrigin>{origin}</AcmeOrigin></PropertyGroup><ItemGroup><Compile Include="$(MSBuildThisFileDirectory)../code/Extra.cs" /></ItemGroup></Project>""");
        Write(root, "tools/Acme.Build/src/Extra.cs", $$"""namespace Acme; static class Extra { public static string Name => "extra-{{origin}}"; }""");
        // A library with a generator that needs a helper: the three assemblies of one package.
        Write(root, "mix/Helper/Helper.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Framework}<IsPackable>false</IsPackable></PropertyGroup></Project>");
        Write(root, "mix/Helper/Helper.cs", $$"""public static class Helper { public static string Name => "mix-{{origin}}"; }""");
        Write(root, "mix/Gen/Gen.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{Framework}<IsPackable>false</IsPackable></PropertyGroup>
            <ItemGroup><ProjectReference Include="../Helper/Helper.csproj" /><Reference Include="$(RoslynTargetsPath)/bincore/Microsoft.CodeAnalysis.dll;$(RoslynTargetsPath)/bincore/Microsoft.CodeAnalysis.CSharp.dll" Private="false" /></ItemGroup></Project>
            """);
        Write(root, "mix/Gen/Gen.cs", """
            using Microsoft.CodeAnalysis;
            [Generator] public class Gen : IIncrementalGenerator
            { public void Initialize(IncrementalGeneratorInitializationContext c) => c.RegisterPostInitializationOutput(o =>
                o.AddSource("m.cs", "namespace Acme; static class Mixed { public static string Name => \"" + Helper.Name + "\"; }")); }
            """);
        Write(root, "mix/Acme.Mix/Acme.Mix.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>{Framework}</PropertyGroup>
            <ItemGroup><ProjectReference Include="../Gen/Gen.csproj" ReferenceOutputAssembly="false" PrivateAssets="all" />
            <None Include="$(MSBuildProjectDirectory)/../Gen/bin/$(Configuration)/net$(NETCoreAppMaximumVersion)/Gen.dll;$(MSBuildProjectDirectory)/../Gen/bin/$(Configuration)/net$(NETCoreAppMaximumVersion)/Helper.dll" Pack="true" PackagePath="analyzers/dotnet/cs" Visible="false" /></ItemGroup></Project>
            """);
        Write(root, "mix/Acme.Mix/Mix.cs", $$"""namespace Acme; public static class Mix { public static string Name => "lib-{{origin}}"; }""");
    }

    public static void Write(string root, string file, string text)
    {
        var path = Path.Combine(root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public void Dispose() => Workspace.Delete(Root);

    static class Paths
    {
        // macOS: /var is a link to /private/var, and MSBuild prints the target.
        public static string Physical(string path) => OperatingSystem.IsMacOS() && path.StartsWith("/var/") ? "/private" + path : path;
    }
}

/// <summary>One test's folder: the checkouts in their source state, an app, and a per-user MSBuild folder and global file of its own.</summary>
public sealed class Workspace : IDisposable
{
    readonly Dictionary<string, string?> _environment;

    public Workspace(Feed feed)
    {
        Root = Path.Combine(feed.Root, "tests", Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Root);
        Feed.WriteCheckouts(Root, "source");
        _environment = new()
        {
            ["MSBuildUserExtensionsPath"] = Path.Combine(Root, "user"),
            ["DA_MonoRepoGlobalFile"] = GlobalFile,
            ["DA_MonoRepoEnabled"] = null,
            ["DA_MonoRepoFile"] = null,
            ["AfterMicrosoftNETSdkTargets"] = null,
            ["DOTNET_CLI_UI_LANGUAGE"] = "en",
            // The folder for temporary files can be in a repository of its own.
            ["GIT_CEILING_DIRECTORIES"] = Path.GetDirectoryName(Root),
        };
        // Several builds at once: now and then one ends without a word there. See the troubleshooting page.
        if (OperatingSystem.IsMacOS()) _environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "false";
    }

    public string Root { get; }
    public string GlobalFile => Path.Combine(Root, "home", LevelFile.FileName);
    public void Set(string variable, string value) => _environment[variable] = value;
    public string At(string path) => Path.GetFullPath(path, Root);
    public void Write(string file, string text) => Feed.Write(Root, file, text);
    public string Read(string file) => File.ReadAllText(At(file));

    /// <summary>An app in its own checkout that prints what it was built with.</summary>
    public void WriteApp(string code = "System.Console.WriteLine(Acme.Lib.Name);", string packages = "Acme.Lib", string properties = "", string folder = "app")
    {
        var references = string.Concat(packages.Split(';').Select(p => $"<PackageReference Include=\"{p}\" Version=\"{Feed.Version}\" />"));
        Write($"{folder}/App/App.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework>{properties}</PropertyGroup><ItemGroup>{references}</ItemGroup></Project>");
        Write($"{folder}/App/Program.cs", code);
    }

    public string RunApp(string folder = "app", string configuration = "Debug")
    {
        var dll = Directory.GetFiles(At($"{folder}/App/bin/{configuration}"), "App.dll", SearchOption.AllDirectories).Single();
        var (exit, output) = Start(Root, "dotnet", [dll], _environment);
        return exit == 0 ? output.Trim() : $"exit {exit}: {output}";
    }

    public string Tool(string folder, params string[] arguments) => Expect(0, folder, ["exec", typeof(LevelFile).Assembly.Location, .. arguments]);
    /// <summary>The packages that status says come from source in a folder, without the ones that are listed and switched off.</summary>
    public string Taken(string folder)
    {
        using var json = System.Text.Json.JsonDocument.Parse(Tool(folder, "status", "--json"));
        return string.Join(' ', json.RootElement.GetProperty("packages").EnumerateArray().Select(p => p.GetProperty("id").GetString()));
    }

    public string ToolFails(int exit, string folder, params string[] arguments) => Expect(exit, folder, ["exec", typeof(LevelFile).Assembly.Location, .. arguments]);
    public string Dotnet(string folder, params string[] arguments) => Expect(0, folder, arguments);
    public string DotnetFails(string folder, params string[] arguments) => Expect(1, folder, arguments);

    public string Git(string folder, params string[] arguments)
    {
        Directory.CreateDirectory(At(folder));
        var (exit, output) = Start(At(folder), "git", ["-c", "user.name=t", "-c", "user.email=t@example.com", "-c", "core.autocrlf=false", .. arguments], _environment);
        Assert.True(exit == 0, output);
        return output.Trim();
    }

    string Expect(int expected, string folder, string[] arguments)
    {
        var (exit, output) = Start(At(folder), "dotnet", arguments, _environment);
        Assert.True(exit == expected, $"exit {exit}, expected {expected}: dotnet {string.Join(' ', arguments)}\n{output}");
        return output;
    }

    internal static (int Exit, string Output) Start(string directory, string file, string[] arguments, Dictionary<string, string?> environment)
    {
        var info = new ProcessStartInfo(file, arguments) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8, UseShellExecute = false };
        foreach (var name in new[] { "MSBuildSDKsPath", "MSBUILD_EXE_PATH", "MSBuildExtensionsPath", "MSBuildLoadMicrosoftTargetsReadOnly",
            // A CI sets these for its own build; here MSBuild and NuGet would read them as this build's.
            "NUGET_PACKAGES", "VERSION", "CONFIGURATION", "PLATFORM", "BUILD_PROPS", "SOLUTION" }) info.Environment.Remove(name);
        foreach (var (name, value) in environment)
            if (value == null) info.Environment.Remove(name);
            else info.Environment[name] = value;
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    public static void Delete(string directory)
    {
        foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories)) file.Attributes = FileAttributes.Normal;
        try { Directory.Delete(directory, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* a build server may still hold a file; the system's temp folder is cleaned anyway */ }
    }

    public void Dispose() => Delete(Root);
}
