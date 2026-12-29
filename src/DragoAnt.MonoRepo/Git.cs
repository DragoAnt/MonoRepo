using System.Diagnostics;

namespace DragoAnt.MonoRepo;

internal static class Git
{
    /// <summary>The root of the checkout a folder is in, or null.</summary>
    public static string? Root(string directory) => Ask(directory, "rev-parse", "--show-toplevel") is { } root ? Path.GetFullPath(root) : null;

    /// <summary>The name in the origin's address: the same for every clone and worktree of a repository.</summary>
    public static string? RepositoryName(string directory)
    {
        if (Root(directory) is not { } root) return null;
        if (Ask(directory, "remote", "get-url", "origin")?.TrimEnd('/') is not { } address) return new DirectoryInfo(root).Name;
        if (address.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) address = address[..^4];
        // Owner and name: two owners can have a repository of one name.
        return string.Join('/', address.Split('/', ':', '\\').Where(p => p.Length > 0 && p != "_git").TakeLast(2));
    }

    /// <summary>Creates a folder for local files that hides itself: its .gitignore ignores everything, the .gitignore too.</summary>
    public static void HiddenFolder(string directory)
    {
        Directory.CreateDirectory(directory);
        var ignore = Path.Combine(directory, ".gitignore");
        if (!File.Exists(ignore)) File.WriteAllText(ignore, "# Local files of da-monorepo\n*\n");
    }

    static string? Ask(string directory, params string[] arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("git", arguments)
            { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, UseShellExecute = false })!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            _ = error.Result;
            return process.ExitCode == 0 && output.Length > 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }
}
