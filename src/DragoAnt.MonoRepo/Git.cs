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
        return NameOf(address);
    }

    /// <summary>The whole path without the host: groups can have a repository of one name, and a clone can use https or ssh.</summary>
    static string NameOf(string address)
    {
        var remote = Regex.Match(address, @"^(?:[a-z+]+://(?:[^/@]*@)?(?<host>[^/]+)/|(?<host>[^/\\:]{2,}):(?!\\))(?<path>.+)$", RegexOptions.IgnoreCase);
        // A folder on this machine or a share: where it lies says nothing.
        if (!remote.Success || address.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return string.Join('/', address.Split('/', '\\', ':').Where(p => p.Length > 0).TakeLast(2));
        var host = remote.Groups["host"].Value;
        var parts = remote.Groups["path"].Value.Split('/').Where(p => p.Length > 0).ToList();
        // Bitbucket Server has scm/ for https only, Azure DevOps v3/ for ssh only.
        if (parts.Count > 2 && parts[0] is "scm" or "v3") parts.RemoveAt(0);
        if (parts.Contains("_git"))
        {
            if (host.EndsWith(".visualstudio.com", StringComparison.OrdinalIgnoreCase)) parts.Insert(0, host.Split('.')[0]);
            var collection = parts.Remove("DefaultCollection");
            // org/_git/name: the project has the name of the repository.
            if ((!collection || host.EndsWith(".visualstudio.com", StringComparison.OrdinalIgnoreCase)) && parts.IndexOf("_git") == 1 && parts.Count == 3) parts[1] = parts[2];
            parts.Remove("_git");
        }
        return string.Join('/', parts);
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
        if (!File.Exists(ignore)) File.WriteAllText(ignore, Ignored);
    }

    const string Ignored = "# Local files of da-monorepo\n*\n";

    /// <summary>
    /// Hides a folder and holds it until the result is disposed; another command that wants to hold it waits.
    /// What is held is the .gitignore: a file of its own would be left over, because another command can wait on a deleted one.
    /// </summary>
    public static FileStream Hold(string directory, TimeSpan limit, Action waiting) => Files.Retry(() =>
        {
            var ignore = Path.Combine(directory, ".gitignore");
            FileStream held;
            try
            {
                HiddenFolder(directory);
                // Git reads it meanwhile. Elsewhere than on Windows only None keeps another one out, and git does not ask.
                held = new FileStream(ignore, FileMode.Open, FileAccess.ReadWrite, OperatingSystem.IsWindows() ? FileShare.Read : FileShare.None);
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { throw new IOException($"{ignore} was deleted meanwhile", e); }
            // A command that failed can delete it, and one that is stopped can leave it empty.
            if (!File.Exists(ignore))
            {
                held.Dispose();
                throw new IOException($"{ignore} was deleted meanwhile");
            }
            if (held.Length > 0) return held;
            try
            {
                held.Write(System.Text.Encoding.UTF8.GetBytes(Ignored));
                held.Flush();
                return held;
            }
            catch
            {
                held.Dispose();
                throw;
            }
        },
        limit, waiting);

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
            // A checkout that belongs to somebody else, as a mounted folder in a container: to go on would take it for no checkout at all.
            if (process.ExitCode != 0 && error.Result.Contains("safe.directory")) throw new ToolException($"git does not read {directory}:\n{error.Result.Trim()}");
            return process.ExitCode == 0 && output.Length > 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }
}
