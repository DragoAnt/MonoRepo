using System.Diagnostics;
using System.Text.Json;

namespace DragoAnt.MonoRepo;

/// <summary>Runs dotnet. MSBuild itself answers what is switched, so the tool never has a second opinion.</summary>
internal static class MsBuild
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "msbuild");
    public static string Engine => Path.Combine(Folder, "DragoAnt.MonoRepo.targets");

    public static (int Exit, string Output, string Error) Capture(string directory, IEnumerable<string> arguments, params (string Name, string? Value)[] environment)
    {
        var info = Start(directory, arguments, environment);
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardOutputEncoding = info.StandardErrorEncoding = System.Text.Encoding.UTF8;
        using var process = Process.Start(info) ?? throw new ToolException("dotnet did not start");
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output, error.Result);
    }

    /// <summary>Runs dotnet on the caller's own console.</summary>
    public static int Pass(string directory, IEnumerable<string> arguments, params (string Name, string? Value)[] environment)
    {
        using var process = Process.Start(Start(directory, arguments, environment)) ?? throw new ToolException("dotnet did not start");
        process.WaitForExit();
        return process.ExitCode;
    }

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
    public static (string Name, string? Value)[] Environment(string start)
    {
        var others = System.Environment.GetEnvironmentVariable("AfterMicrosoftNETSdkTargets");
        return
        [
            ("DA_MonoRepoEnabled", "true"),
            ("DA_MonoRepoFile", LevelFile.Nearest(start)),
            ("DA_MonoRepoGlobalFile", LevelFile.GlobalPath),
            ("CustomAfterMicrosoftCommonCrossTargetingTargets", System.Environment.GetEnvironmentVariable("CustomAfterMicrosoftCommonCrossTargetingTargets") is { Length: > 0 } own ? own : Engine),
            ("AfterMicrosoftNETSdkTargets", string.IsNullOrEmpty(others) || others.Contains("DragoAnt.MonoRepo.targets") ? Engine : $"{others};{Engine}"),
        ];
    }

    /// <summary>What a folder's files and the global one add up to.</summary>
    public static Pool PoolAt(string directory)
    {
        // Probe.proj lies outside every folder in question, so DA_MonoRepoFile decides.
        var (exit, output, error) = Capture(directory,
            ["msbuild", Path.Combine(Folder, "Probe.proj"), "-nologo", "-getItem:DA_MonoRepoPackage", "-getProperty:DA_MonoRepoEnabled"],
            ("DA_MonoRepoEnabled", null), ("DA_MonoRepoFile", LevelFile.Nearest(directory) ?? Path.Combine(Folder, "none", "none")), ("DA_MonoRepoGlobalFile", LevelFile.GlobalPath));
        using var json = Parse(exit, output, error);
        return new Pool(
            string.Equals(json.RootElement.GetProperty("Properties").GetProperty("DA_MonoRepoEnabled").GetString(), "true", StringComparison.OrdinalIgnoreCase),
            Items(json, "DA_MonoRepoPackage").Select(i => new PoolPackage(
                Text(i, "Identity"), Path.GetFullPath(Text(i, "Path")), Text(i, "Source"), Text(i, "Kind"), Text(i, "Keep"), Text(i, "DefiningProjectFullPath"))).ToList());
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

    static JsonDocument Parse(int exit, string output, string error)
    {
        if (exit != 0) throw new ToolException($"MSBuild failed:\n{(output + error).Trim()}");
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
