namespace DragoAnt.MonoRepo;

/// <summary>The files in MSBuild's per-user folder that give every build on this machine the switch.</summary>
internal static class Hook
{
    static string Extensions => Environment.GetEnvironmentVariable("MSBuildUserExtensionsPath") is { Length: > 0 } path
        ? path : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "MSBuild");

    static string Engine => Path.Combine(Extensions, "DragoAnt.MonoRepo");
    const string HookFile = "DragoAnt.MonoRepo.Hook.props";
    static readonly string[] EngineFiles = ["DragoAnt.MonoRepo.targets", "DragoAnt.MonoRepo.Swap.targets"];

    public static string File => Path.Combine(Extensions, "Current", "Imports", "Microsoft.Common.props", "ImportAfter", "DragoAnt.MonoRepo.props");

    public static string State =>
        !System.IO.File.Exists(File) ? "not installed"
        : Same(File, HookFile) && EngineFiles.All(f => Same(Path.Combine(Engine, f), f)) ? "installed"
        : "outdated";

    static bool Same(string installed, string own) =>
        System.IO.File.Exists(installed) && System.IO.File.ReadAllText(installed) == System.IO.File.ReadAllText(Path.Combine(MsBuild.Folder, own));

    public static void Install()
    {
        Directory.CreateDirectory(Engine);
        foreach (var file in EngineFiles) System.IO.File.Copy(Path.Combine(MsBuild.Folder, file), Path.Combine(Engine, file), true);
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.Copy(Path.Combine(MsBuild.Folder, HookFile), File, true);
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
