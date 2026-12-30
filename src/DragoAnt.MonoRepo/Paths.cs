namespace DragoAnt.MonoRepo;

/// <summary>A problem the user can fix; its message is all they see.</summary>
internal class ToolException(string message) : Exception(message);

/// <summary>A checkout without a .NET project.</summary>
internal sealed class NoProjectException(string message) : ToolException(message);

/// <summary>No package was found in a checkout, and a project that was not listed before cannot be read.</summary>
internal sealed class UnreadException(string message) : ToolException(message);

internal static class Files
{
    /// <summary>The empty file that 0.1.0 held, and left.</summary>
    public static void DeleteLeftover(string path)
    {
        try { if (new FileInfo(path) is { Exists: true, Length: 0 }) File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* a 0.1.0 works right now */ }
    }

    /// <summary>Tries again while another process has the file. Anything else that is in the way gets two seconds. <paramref name="denied"/>: here "access denied" says it too.</summary>
    public static T Retry<T>(Func<T> action, TimeSpan limit, Action? waiting = null, bool denied = false)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var used = TimeSpan.Zero;
        while (true)
        {
            try { return action(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && e is not (FileNotFoundException or DirectoryNotFoundException) && (InUse(e) ? watch.Elapsed < limit : watch.Elapsed - used < TimeSpan.FromSeconds(2)))
            {
                if (InUse(e)) used = watch.Elapsed;
                if (InUse(e) && watch.Elapsed > TimeSpan.FromSeconds(1)) { waiting?.Invoke(); waiting = null; }
                Thread.Sleep(50);
            }
        }

        // Windows: a sharing or lock violation. Linux and macOS: EWOULDBLOCK.
        bool InUse(Exception e) => denied && e is UnauthorizedAccessException || e.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021) or 11 or 35;
    }
}

internal static class Paths
{
    static readonly StringComparison Comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    public static bool Same(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), Comparison);

    public static bool Contains(string directory, string path)
    {
        var parent = Path.GetFullPath(directory);
        // The root of a drive keeps its separator.
        if (!Path.EndsInDirectorySeparator(parent)) parent += Path.DirectorySeparatorChar;
        return Same(directory, path) || Path.GetFullPath(path).StartsWith(parent, Comparison);
    }

    /// <summary>With forward slashes. Stays absolute when the two are on different drives.</summary>
    public static string Relative(string from, string to) => Path.GetRelativePath(from, to).Replace('\\', '/');
}
