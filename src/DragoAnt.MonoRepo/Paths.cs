namespace DragoAnt.MonoRepo;

/// <summary>A problem the user can fix; its message is all they see.</summary>
internal sealed class ToolException(string message) : Exception(message);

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
