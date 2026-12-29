namespace DragoAnt.MonoRepo;

/// <summary>A project of a checkout that makes a package. Keep: why the package cannot be replaced by the project.</summary>
internal sealed record SourceProject(string PackageId, string Path, string Source, bool IsAnalyzer, string? Keep);

/// <summary>Finds the packages a checkout makes, by asking MSBuild about each of its projects.</summary>
internal static class SourceScan
{
    static readonly string[] Extensions = [".csproj", ".fsproj", ".vbproj"];

    public static (IReadOnlyList<SourceProject> Projects, IReadOnlyList<string> Notes) Run(string source)
    {
        var root = File.Exists(source) ? Path.GetDirectoryName(source)! : source;
        var files = File.Exists(source) ? [source] : Find(source).ToList();
        if (files.Count == 0) throw new ToolException($"{source} has no project");
        var name = Git.RepositoryName(root) ?? new DirectoryInfo(root).Name;

        var scratch = Directory.CreateTempSubdirectory("da-monorepo-");
        try
        {
            var list = Path.Combine(scratch.FullName, "projects");
            var result = Path.Combine(scratch.FullName, "described");
            File.WriteAllText(list, string.Join('\n', files));
            var (_, output, _) = MsBuild.Capture(root,
                ["msbuild", Path.Combine(MsBuild.Folder, "Scan.proj"), "-nologo", "-v:q", "-m", $"-p:ScanList={Escape(list)}", $"-p:ScanOut={Escape(result)}"],
                ("AfterMicrosoftNETSdkTargets", null), ("DA_MonoRepoEnabled", null));
            var described = File.Exists(result) ? File.ReadAllLines(result).Where(l => l.Length > 0).Select(l => l.Split('|')).ToList() : [];
            if (described.Count == 0) throw new ToolException($"MSBuild could not read the projects of {source}:{Environment.NewLine}{output.Trim()}");

            var notes = new List<string>();
            foreach (var file in files.Where(f => !described.Any(d => Paths.Same(d[0], f))))
                notes.Add($"{Paths.Relative(root, file)} is left out: MSBuild could not read it{FirstError(output, file)}");

            var projects = new List<SourceProject>();
            foreach (var d in described.OrderBy(d => d[0].Length).ThenBy(d => d[0], StringComparer.Ordinal))
            {
                if (d[1].Length == 0 || Is(d[2], false) || Is(d[3], true)) continue;
                if (projects.FirstOrDefault(p => p.PackageId.Equals(d[1], StringComparison.OrdinalIgnoreCase)) is { } first)
                {
                    notes.Add($"{Paths.Relative(root, d[0])} is left out: {Paths.Relative(root, first.Path)} makes {d[1]} too");
                    continue;
                }
                var analyzer = Is(d[6], true) || Is(d[5], false) && d[9] != "0";
                projects.Add(new SourceProject(d[1], Path.GetFullPath(d[0]), name, analyzer, Keep(d, analyzer)));
            }
            return (projects.OrderBy(p => p.PackageId, StringComparer.OrdinalIgnoreCase).ToList(), notes);
        }
        finally { scratch.Delete(true); }
    }

    static bool Is(string value, bool expected) => bool.TryParse(value, out var parsed) && parsed == expected;

    static string? Keep(string[] d, bool analyzer) =>
        d[4].Contains("MSBuildSdk", StringComparison.OrdinalIgnoreCase) ? "it is an MSBuild SDK"
        : d[7] != "0" ? "it brings build files, which a project reference does not"
        : d[8] != "0" ? "it brings content files, which a project reference does not"
        : d[10] != "0" ? "it brings native files, which a project reference does not"
        : d[9] != "0" && !Is(d[5], false) ? "it brings an analyzer beside its assembly, which a project reference does not"
        : Is(d[5], false) && !analyzer ? "it has no assembly of its own"
        : null;

    static string Escape(string path) => path.Replace("%", "%25").Replace(";", "%3B");

    static string FirstError(string output, string file) =>
        output.Split('\n').FirstOrDefault(l => l.Contains("error", StringComparison.Ordinal) && l.Contains(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)) is { } line
            ? $" ({line.Trim()})" : "";

    static IEnumerable<string> Find(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory).Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
            yield return Path.GetFullPath(file);
        foreach (var child in new DirectoryInfo(directory).EnumerateDirectories())
        {
            // A folder with its own .git is another checkout: a worktree, a submodule, a clone.
            if (child.Name is "bin" or "obj" or "node_modules" || child.Name.StartsWith('.') || child.LinkTarget != null || Path.Exists(Path.Combine(child.FullName, ".git"))) continue;
            foreach (var file in Find(child.FullName)) yield return file;
        }
    }
}
