using System.Text.RegularExpressions;

namespace DragoAnt.MonoRepo;

/// <summary>A project of a checkout that makes a package. Keep: why the package cannot be replaced by the project.</summary>
internal sealed record SourceProject(string PackageId, string Path, string Source, bool IsAnalyzer, string? Keep, string Frameworks = "", bool HasBuildFiles = false, bool HasAnalyzers = false, bool IsWholeCheckout = true);

/// <summary>Finds the packages a checkout makes, by asking MSBuild about each of its projects.</summary>
internal static class SourceScan
{
    internal static readonly string[] Extensions = [".csproj", ".fsproj", ".vbproj"];

    /// <summary>Unread: the projects MSBuild could not read.</summary>
    public static (IReadOnlyList<SourceProject> Projects, IReadOnlyList<string> Notes, IReadOnlyList<string> Unread) Run(string source)
    {
        var root = File.Exists(source) ? Path.GetDirectoryName(source)! : source;
        var files = File.Exists(source) ? [source] : Find(source).ToList();
        if (files.Count == 0) throw new NoProjectException($"{source} has no project");
        var name = Git.RepositoryName(root) ?? new DirectoryInfo(root).Name;

        var scratch = Directory.CreateTempSubdirectory("da-monorepo-");
        try
        {
            var (output, described) = Describe(false);
            if (described.Count < files.Count) (output, described) = Describe(true);
            if (described.Count == 0) throw new ToolException($"MSBuild could not read the projects of {source}:{Environment.NewLine}{output.Trim()}");

            var notes = new List<string>();
            var unread = files.Where(f => !described.Any(d => Paths.Same(d[0], f))).ToList();
            foreach (var file in unread)
                notes.Add($"{Paths.Relative(root, file)} is left out: MSBuild could not read it{FirstError(output, file)}");

            var projects = new List<SourceProject>();
            foreach (var d in described.OrderBy(d => d[0].Length).ThenBy(d => d[0], StringComparer.Ordinal))
            {
                if (d[1].Length == 0 || Is(d[2], false) || Is(d[3], true) || d[16] != "0") continue;
                if (projects.FirstOrDefault(p => p.PackageId.Equals(d[1], StringComparison.OrdinalIgnoreCase)) is { } first)
                {
                    notes.Add($"{Paths.Relative(root, d[0])} is left out: {Paths.Relative(root, first.Path)} makes {d[1]} too");
                    continue;
                }
                var analyzer = Is(d[6], true) || Is(d[5], false) && d[9] != "0";
                projects.Add(new SourceProject(d[1], Path.GetFullPath(d[0]), name, analyzer, Keep(d, analyzer), analyzer ? "" : LowestFrameworks(d[11]), d[7] != "0", !analyzer && d[9] != "0", !File.Exists(source)));
                if (d[15].Length > 0 && projects[^1].Keep == null)
                    notes.Add($"{d[1]} adds files to its package while it is packed; what is more than its assembly, analyzers and build files is missing from source");
            }
            return (projects.OrderBy(p => p.PackageId, StringComparer.OrdinalIgnoreCase).ToList(), notes, unread);
        }
        finally { scratch.Delete(true); }

        (string Output, List<string[]> Described) Describe(bool oneByOne)
        {
            var list = Path.Combine(scratch.FullName, "projects");
            var result = Path.Combine(scratch.FullName, "described");
            File.WriteAllText(list, string.Join('\n', files));
            File.Delete(result);
            var (_, said, error) = MsBuild.Capture(root,
                ["msbuild", Path.Combine(MsBuild.Folder, "Scan.proj"), "-nologo", "-v:q", "-m", $"-p:ScanList={Escape(list)}", $"-p:ScanOut={Escape(result)}", $"-p:ScanOneByOne={oneByOne}"],
                ("AfterMicrosoftNETSdkTargets", null), ("DA_MonoRepoEnabled", null));
            return (said + error, File.Exists(result) ? File.ReadAllLines(result).Where(l => l.Length > 0).Select(l => l.Split('|')).ToList() : []);
        }
    }

    /// <summary>
    /// The lowest framework of each family; whoever can use a higher one of the family is compatible with it or needs none.
    /// Empty, which means "always fits", when a framework is not one of these plain names.
    /// </summary>
    internal static string LowestFrameworks(string list)
    {
        var lowest = new Dictionary<string, (Version Version, string Name)>();
        var names = list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        foreach (var name in names)
        {
            // net10.0-windows beside net10.0 or lower: whoever can use it can use the plain one.
            if (Regex.Match(name, @"^net(\d+\.\d+)-") is { Success: true } platform
                && names.Any(n => Regex.Match(n, @"^net(\d+\.\d+)$") is { Success: true } plain && Version.Parse(plain.Groups[1].Value) <= Version.Parse(platform.Groups[1].Value))) continue;
            var match = Regex.Match(name, @"^(netstandard|netcoreapp|net)(\d+\.\d+|\d{2,3})$");
            if (!match.Success) return "";
            var number = match.Groups[2].Value;
            // net48 is .NET Framework, net8.0 is .NET.
            var version = number.Contains('.') ? Version.Parse(number) : Version.Parse(string.Join('.', number.ToCharArray()));
            var family = match.Groups[1].Value == "net" && !number.Contains('.') ? "framework" : match.Groups[1].Value == "netstandard" ? "standard" : "core";
            if (!lowest.TryGetValue(family, out var known) || version < known.Version) lowest[family] = (version, name);
        }
        return string.Join(';', lowest.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => l.Value.Name));
    }

    static bool Is(string value, bool expected) => bool.TryParse(value, out var parsed) && parsed == expected;

    static string? Keep(string[] d, bool analyzer) =>
        d[4].Contains("MSBuildSdk", StringComparison.OrdinalIgnoreCase) ? "it is an MSBuild SDK"
        : d[12] != "0" ? "it brings build files per target framework, which only NuGet can choose"
        : d[14].Length > 0 ? "a .nuspec file says what is in it, which a project reference does not follow"
        : d[13] != "0" ? "it brings more assemblies than its own"
        : d[8] != "0" ? "it brings content files, which a project reference does not"
        : d[10] != "0" ? "it brings native files, which a project reference does not"
        : Is(d[5], false) && !analyzer && d[7] == "0" ? "it has no assembly of its own"
        : null;

    internal static string Escape(string path) => path.Replace("%", "%25").Replace(";", "%3B").Replace(",", "%2C");

    static string FirstError(string output, string file) =>
        output.Split('\n').FirstOrDefault(l => l.Contains("error", StringComparison.Ordinal) && l.Contains(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)) is { } line
            ? $" ({line.Trim()})" : "";

    /// <summary>The projects below a folder. <paramref name="readable"/>: without the folders that this user may not read.</summary>
    internal static IEnumerable<string> Find(string directory, bool readable = false)
    {
        var options = new EnumerationOptions { IgnoreInaccessible = readable, AttributesToSkip = 0 };
        foreach (var file in Directory.EnumerateFiles(directory, "*", options).Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
            yield return Path.GetFullPath(file);
        foreach (var child in new DirectoryInfo(directory).EnumerateDirectories("*", options))
        {
            // A folder with its own .git is another checkout: a worktree, a submodule, a clone.
            if (child.Name is "bin" or "obj" or "node_modules" || child.Name.StartsWith('.') || child.LinkTarget != null || Path.Exists(Path.Combine(child.FullName, ".git"))) continue;
            foreach (var file in Find(child.FullName, readable)) yield return file;
        }
    }
}
