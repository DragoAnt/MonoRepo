using System.Diagnostics;
using System.Text.RegularExpressions;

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
        // The whole path without the host: groups can have a repository of one name, and a clone can use https or ssh.
        var remote = Regex.Match(address, @"^(?:[a-z+]+://(?:[^/@]*@)?[^/]+/|[^/\\:]{2,}:(?!\\))(?:v3/)?(.+)$", RegexOptions.IgnoreCase);
        var parts = (remote.Success && !address.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? remote.Groups[1].Value : address).Split('/', ':', '\\').Where(p => p.Length > 0 && p != "_git");
        return string.Join('/', remote.Success && !address.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? parts : parts.TakeLast(2));
    }

    /// <summary>How many commits of the remote's main branch, as it was fetched last, a checkout does not have. Null: none, or not known.</summary>
    public static (int Commits, string Branch)? Behind(string directory)
    {
        var branch = Ask(directory, "rev-parse", "--abbrev-ref", "origin/HEAD") is { } head && head != "origin/HEAD" ? head
            : new[] { "origin/main", "origin/master" }.FirstOrDefault(b => Ask(directory, "rev-parse", "--verify", "-q", b) != null);
        return branch != null && int.TryParse(Ask(directory, "rev-list", "--count", $"HEAD..{branch}"), out var commits) && commits > 0 ? (commits, branch) : null;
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
            var info = new ProcessStartInfo("git", arguments)
            { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, UseShellExecute = false };
            // In a git hook these name the repository of the hook, whatever the folder is.
            foreach (var name in new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_PREFIX" }) info.Environment.Remove(name);
            using var process = Process.Start(info)!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            _ = error.Result;
            return process.ExitCode == 0 && output.Length > 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }
}
