using System.Text.RegularExpressions;

namespace DragoAnt.MonoRepo;

/// <summary>The files in MSBuild's per-user folder that give every build on this machine the switch.</summary>
internal static class Hook
{
    const string HookFile = "DragoAnt.MonoRepo.Hook.props";
    static readonly string[] EngineFiles = ["DragoAnt.MonoRepo.targets", "DragoAnt.MonoRepo.Swap.targets"];

    static string Extensions => Environment.GetEnvironmentVariable("MSBuildUserExtensionsPath") is { Length: > 0 } path
        ? path : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "MSBuild");

    static string Engine => Path.Combine(Extensions, "DragoAnt.MonoRepo");

    public static string File => Path.Combine(Extensions, "Current", "Imports", "Microsoft.Common.props", "ImportAfter", "DragoAnt.MonoRepo.props");

    static string Own(string file) => System.IO.File.ReadAllText(Path.Combine(MsBuild.Folder, file)).Replace("__VERSION__", Program.Version);

    /// <summary>The version that installed the switch, or null.</summary>
    public static string? InstalledVersion =>
        System.IO.File.Exists(File) ? Regex.Match(System.IO.File.ReadAllText(File), "<DA_MonoRepoInstalled>([^<]*)<").Groups[1].Value : null;

    /// <summary>installed: the files are the ones of this tool. outdated: another version wrote them, or somebody changed them.</summary>
    public static string State =>
        InstalledVersion == null ? "not installed"
        : Same(File, HookFile) && EngineFiles.All(f => Same(Path.Combine(Engine, f), f)) ? "installed"
        : "outdated";

    static bool Same(string installed, string own) => System.IO.File.Exists(installed) && System.IO.File.ReadAllText(installed) == Own(own);

    public static void Install()
    {
        Directory.CreateDirectory(Engine);
        foreach (var file in EngineFiles) System.IO.File.WriteAllText(Path.Combine(Engine, file), Own(file));
        // Last: this file is what makes MSBuild read the others.
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, Own(HookFile));
    }

    public static bool Uninstall()
    {
        var was = System.IO.File.Exists(File);
        System.IO.File.Delete(File);
        foreach (var file in EngineFiles.Select(f => Path.Combine(Engine, f)).Where(System.IO.File.Exists)) System.IO.File.Delete(file);
        if (Directory.Exists(Engine) && !Directory.EnumerateFileSystemEntries(Engine).Any()) Directory.Delete(Engine);
        return was;
    }
}
