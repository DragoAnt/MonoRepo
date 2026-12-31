using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DragoAnt.MonoRepo;

/// <summary>Runs dotnet. MSBuild itself answers what is switched, so the tool never has a second opinion.</summary>
internal static class MsBuild
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "msbuild");
    public static string Engine => Path.Combine(Folder, "DragoAnt.MonoRepo.targets");
    public static string PackedEngine => Path.Combine(Folder, "DragoAnt.MonoRepo.Packed.targets");

    public static (int Exit, string Output, string Error) Capture(string directory, IEnumerable<string> arguments, params (string Name, string? Value)[] environment)
    {
        var info = Start(directory, arguments, [WithoutServer, .. environment]);
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardOutputEncoding = info.StandardErrorEncoding = System.Text.Encoding.UTF8;
        using var process = Process.Start(info) ?? throw new ToolException("dotnet did not start");
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error.Result);
    }

    /// <summary>For the tool's own questions and proofs: several of them run at once, and with the MSBuild server, on by default since .NET 11, one ended now and then without a word on macOS. It makes them no faster.</summary>
    public static readonly (string Name, string? Value) WithoutServer = ("DOTNET_CLI_USE_MSBUILD_SERVER", "false");

    /// <summary>Runs dotnet on the caller's own console.</summary>
    public static int Pass(string directory, IEnumerable<string> arguments, params (string Name, string? Value)[] environment)
    {
        // Ctrl+C reaches dotnet by itself; this process waits for its end.
        ConsoleCancelEventHandler wait = (_, e) => e.Cancel = Stopped = true;
        Console.CancelKeyPress += wait;
        try
        {
            using var process = Process.Start(Start(directory, arguments, environment)) ?? throw new ToolException("dotnet did not start");
            using var stop = OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(PosixSignal.SIGTERM, signal =>
            {
                signal.Cancel = Stopped = true;
                // A server ends by itself when it is asked to; ASP.NET takes up to 30 seconds.
                kill(process.Id, 15);
                Task.Delay(TimeSpan.FromSeconds(40)).ContinueWith(_ => { try { process.Kill(true); } catch (InvalidOperationException) { /* it has ended */ } });
            });
            process.WaitForExit();
            return process.ExitCode;
        }
        finally { Console.CancelKeyPress -= wait; }
    }

    /// <summary>Whether somebody stopped the command, so its exit code says nothing about the build.</summary>
    public static bool Stopped { get; private set; }

    [DllImport("libc")]
    static extern int kill(int process, int signal);

    static ProcessStartInfo Start(string directory, IEnumerable<string> arguments, (string Name, string? Value)[] environment)
    {
        var info = new ProcessStartInfo("dotnet", arguments) { WorkingDirectory = directory, UseShellExecute = false };
        // A dotnet command that started this process leaves its own SDK here, and the folder's global.json may ask for another.
        foreach (var name in new[] { "MSBuildSDKsPath", "MSBUILD_EXE_PATH", "MSBuildExtensionsPath", "MSBuildLoadMicrosoftTargetsReadOnly", "DOTNET_HOST_PATH" })
            info.Environment.Remove(name);
        foreach (var (name, value) in environment)
            if (value == null) info.Environment.Remove(name);
            else info.Environment[name] = value;
        return info;
    }

    /// <summary>The variables that put the switch into the builds of one command. The file of the start folder also serves projects outside it.</summary>
    public static (string Name, string? Value)[] Environment(string start) =>
    [
        ("DA_MonoRepoEnabled", "true"),
        ("DA_MonoRepoFile", Escape(LevelFile.Nearest(start))),
        ("DA_MonoRepoGlobalFile", Escape(LevelFile.GlobalPath)),
        .. Load(Engine),
    ];

    /// <summary>For a path in an environment variable: MSBuild reads %20 in one as a space.</summary>
    public static string? Escape(string? path) => path?.Replace("%", "%25");

    /// <summary>The variables that make every project of a build import a file at its end.</summary>
    public static (string Name, string? Value)[] Load(string engine)
    {
        var others = System.Environment.GetEnvironmentVariable("AfterMicrosoftNETSdkTargets");
        engine = Escape(engine)!;
        return
        [
            ("CustomAfterMicrosoftCommonCrossTargetingTargets", System.Environment.GetEnvironmentVariable("CustomAfterMicrosoftCommonCrossTargetingTargets") is { Length: > 0 } own ? own : engine),
            ("AfterMicrosoftNETSdkTargets", string.IsNullOrEmpty(others) || others.Contains("DragoAnt.MonoRepo.targets") ? engine : $"{others};{engine}"),
        ];
    }

    /// <summary>The variable that makes a list give everything, also what only and skip take out.</summary>
    public const string ListAll = "DA_MonoRepoListAll";

    /// <summary>What a folder's files and the global one add up to.</summary>
    public static Pool PoolAt(string directory, bool all = false)
    {
        // Probe.proj lies outside every folder in question, so DA_MonoRepoFile decides.
        var (exit, output, error) = Capture(directory,
            ["msbuild", Path.Combine(Folder, "Probe.proj"), "-nologo", "-getItem:DA_MonoRepoPackage", "-getProperty:DA_MonoRepoEnabled"],
            ("DA_MonoRepoEnabled", null), ("DA_MonoRepoFile", Escape(LevelFile.Nearest(directory) ?? Path.Combine(Folder, "none", "none", "none"))), ("DA_MonoRepoGlobalFile", Escape(LevelFile.GlobalPath)), (ListAll, all ? "true" : null));
        using var json = Parse(exit, output, error);
        return new Pool(
            string.Equals(json.RootElement.GetProperty("Properties").GetProperty("DA_MonoRepoEnabled").GetString(), "true", StringComparison.OrdinalIgnoreCase),
            Items(json, "DA_MonoRepoPackage").Select(i => new PoolPackage(
                Text(i, "Identity"), Text(i, "Path") is { Length: > 0 } path ? Path.GetFullPath(path) : throw new ToolException($"{Text(i, "DefiningProjectFullPath")}: {Text(i, "Identity")} has no Path, the project that makes the package"), Text(i, "Source"), Text(i, "Kind"), Text(i, "Keep"), Text(i, "DefiningProjectFullPath"))).ToList());
    }

    /// <summary>The packages a project takes from source in any of its target frameworks: with da-monorepo dotnet started in a folder, or, without one, with plain dotnet.</summary>
    public static IReadOnlyList<PoolPackage> SwappedIn(string project, string? start)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(project))!;
        var environment = start == null ? [] : Environment(start);
        var (exit, output, error) = Capture(directory, ["msbuild", project, "-nologo", "-getProperty:TargetFrameworks", "-getProperty:TargetFramework"], environment);
        var frameworks = new List<string> { "" };
        using (var json = Parse(exit, output, error))
        {
            var properties = json.RootElement.GetProperty("Properties");
            if (properties.GetProperty("TargetFramework").GetString() is "" or null)
                frameworks = (properties.GetProperty("TargetFrameworks").GetString() ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }
        var found = new List<PoolPackage>();
        foreach (var framework in frameworks)
        {
            string[] of = framework.Length == 0 ? [] : [$"-p:TargetFramework={framework}"];
            (exit, output, error) = Capture(directory, ["msbuild", project, "-nologo", "-getItem:DA_MonoRepoSwapped", .. of], environment);
            using var swapped = Parse(exit, output, error);
            found.AddRange(Items(swapped, "DA_MonoRepoSwapped").Select(i => new PoolPackage(
                Text(i, "Identity"), Path.GetFullPath(Text(i, "DA_MonoRepoProject")), "", Text(i, "DA_MonoRepoKind"), "", "")));
        }
        return found.DistinctBy(p => p.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Whether the .NET SDK of a folder loads the installed switch, and that SDK's version.</summary>
    public static (bool Loaded, string Sdk) Check(string directory)
    {
        var (exit, output, error) = Capture(directory, ["msbuild", Path.Combine(Folder, "Check.proj"), "-nologo", "-getProperty:DA_MonoRepoLoaded", "-getProperty:NETCoreSdkVersion"],
            ("AfterMicrosoftNETSdkTargets", null), ("DA_MonoRepoEnabled", "false"));
        using var json = Parse(exit, output, error);
        var properties = json.RootElement.GetProperty("Properties");
        return (properties.GetProperty("DA_MonoRepoLoaded").GetString() == "true", properties.GetProperty("NETCoreSdkVersion").GetString() ?? "");
    }

    public static string SdkVersion(string directory) => Capture(directory, ["--version"]) is { Exit: 0 } said ? said.Output.Trim() : "none that global.json accepts";

    /// <summary>What projects reference: a Package by its id, a Project by its path; Test says that the project itself has tests. <paramref name="switched"/>: as with source projects, not as with packages.</summary>
    public static IReadOnlyList<(string Of, string Kind, string Name)> References(IReadOnlyList<string> projects, bool switched = false, params (string Name, string? Value)[] environment)
    {
        var scratch = Directory.CreateTempSubdirectory("da-monorepo-");
        try
        {
            string list = Path.Combine(scratch.FullName, "projects"), result = Path.Combine(scratch.FullName, "references");
            File.WriteAllText(list, string.Join('\n', projects));
            var (exit, output, error) = Capture(Path.GetDirectoryName(projects[0])!,
                ["msbuild", Path.Combine(Folder, "References.proj"), "-nologo", "-v:q", "-m", $"-p:ScanList={SourceScan.Escape(list)}", $"-p:ScanOut={SourceScan.Escape(result)}", $"-p:ScanSwitched={(switched ? "true" : "false")}"], environment);
            if (exit != 0) throw new ToolException($"MSBuild failed with exit code {exit}:\n{(output + error).Trim()}");
            return File.ReadAllLines(result).Where(l => l.Length > 0).Select(l => l.Split('|')).Select(l => (Path.GetFullPath(l[0]), l[1], l[2])).ToList();
        }
        finally { scratch.Delete(true); }
    }

    /// <summary>Whether a package source of a folder has this version. Null: not every source answered, and the others do not have it.</summary>
    public static bool? IsPublished(string id, string version, string directory)
    {
        var (exit, output, _) = Capture(directory, ["package", "search", id, "--exact-match", "--prerelease", "--format", "json"]);
        if (exit != 0 || output.IndexOf('{') is var first && first < 0) return null;
        using var json = JsonDocument.Parse(output[first..]);
        var sources = json.RootElement.GetProperty("searchResult").EnumerateArray().ToList();
        if (sources.SelectMany(s => s.TryGetProperty("packages", out var found) ? found.EnumerateArray() : [])
            .Any(p => string.Equals(Text(p, "id"), id, StringComparison.OrdinalIgnoreCase) && string.Equals(Text(p, "version"), version, StringComparison.OrdinalIgnoreCase))) return true;
        return json.RootElement.GetProperty("problems").GetArrayLength() > 0 || sources.Any(s => s.TryGetProperty("problems", out var problems) && problems.GetArrayLength() > 0) ? null : false;
    }

    /// <summary>The folder NuGet unpacks packages into.</summary>
    public static string? PackageCache(string directory) =>
        Capture(directory, ["nuget", "locals", "global-packages", "--list"], ("DOTNET_CLI_UI_LANGUAGE", "en")) is { Exit: 0 } said && said.Output.IndexOf("global-packages:", StringComparison.Ordinal) is >= 0 and var at
            ? said.Output[(at + "global-packages:".Length)..].Trim() : null;

    /// <summary>global.json chooses the test runner, and dotnet test takes other arguments for each.</summary>
    public static bool UsesTestingPlatform(string directory)
    {
        for (var at = new DirectoryInfo(directory); at != null; at = at.Parent)
            if (Path.Combine(at.FullName, "global.json") is var file && File.Exists(file)) return File.ReadAllText(file).Contains("Microsoft.Testing.Platform", StringComparison.Ordinal);
        return false;
    }

    static JsonDocument Parse(int exit, string output, string error)
    {
        if (exit != 0) throw new ToolException($"MSBuild failed with exit code {exit}:\n{(output + error).Trim()}");
        // Warnings of the evaluation can stand before and after the JSON.
        int first = output.IndexOf('{'), last = output.LastIndexOf('}');
        try { return JsonDocument.Parse(output[first..(last + 1)]); }
        catch (Exception e) when (e is JsonException or ArgumentOutOfRangeException) { throw new ToolException($"MSBuild answered with something else than JSON:\n{output.Trim()}"); }
    }

    static IEnumerable<JsonElement> Items(JsonDocument json, string name) =>
        json.RootElement.GetProperty("Items").TryGetProperty(name, out var items) ? items.EnumerateArray() : [];

    static string Text(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";
}

internal sealed record Pool(bool Enabled, IReadOnlyList<PoolPackage> Packages);

internal sealed record PoolPackage(string Id, string Project, string Source, string Kind, string Keep, string File);
