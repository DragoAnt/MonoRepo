using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace DragoAnt.MonoRepo;

/// <summary>Solutions for an IDE: an original one plus the source projects, or several checkouts in one. No original file is touched.</summary>
internal static class IdeSolution
{
    /// <summary>The solution with the source it needs. <paramref name="whole"/>: not only the needed projects, but the solutions of their checkouts, with folders, tests and files.</summary>
    public static async Task<(string Path, int Added, IReadOnlyList<string> Notes)> Write(string solution, bool whole)
    {
        solution = Path.GetFullPath(solution);
        var directory = Path.GetDirectoryName(solution)!;
        // Beside the original solution, a plain dotnet build would find two and take none.
        var target = Path.Combine(directory, LevelFile.LocalFolder, Path.GetFileNameWithoutExtension(solution) + ".da-monorepo.slnx");
        var model = await Open(solution);
        // Every path in the solution is relative to its folder, which is another one now.
        string Moved(string path) => Paths.Relative(Path.GetDirectoryName(target)!, Path.GetFullPath(path.Replace('\\', '/'), directory));
        foreach (var project in model.SolutionProjects) project.FilePath = Moved(project.FilePath);
        foreach (var each in model.SolutionFolders)
            foreach (var file in each.Files?.ToList() ?? [])
            {
                each.RemoveFile(file);
                each.AddFile(Moved(file));
            }
        var writer = new Writer(target, model);
        var listed = MsBuild.PoolAt(directory).Packages;
        // The references as the build has them: with the switch on, and with the list that counts for each project.
        var build = MsBuild.Environment(directory);
        var taken = new List<string>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // An IDE builds only what is in the solution: the source of the packages that its projects use, and what that source references itself.
        for (var next = writer.Projects.Where(p => IsProject(p) && File.Exists(p)).ToList(); next.Count > 0;)
        {
            visited.UnionWith(next);
            var needed = References(next, build, writer.Notes).Where(r => r.Kind == "Project").Select(r => Path.GetFullPath(r.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var start = writer.Projects.Count;
            foreach (var project in needed)
            {
                if (writer.Has(project) && !whole) continue;
                if (!File.Exists(project))
                {
                    writer.Add(project, null, "");
                    continue;
                }
                var checkout = Checkout(project);
                var source = listed.FirstOrDefault(p => p.Source.Length > 0 && Paths.Same(p.Project, project))?.Source
                    ?? listed.FirstOrDefault(p => p.Source.Length > 0 && Paths.Contains(checkout, p.Project))?.Source ?? Path.GetFileName(checkout);
                var folder = $"/{LevelFile.LocalFolder}/{source}/";
                if (whole && !Paths.Contains(checkout, solution) && !taken.Any(t => Paths.Same(t, checkout)))
                {
                    taken.Add(checkout);
                    await writer.Take(checkout, folder);
                }
                writer.Add(project, null, folder);
            }
            next = needed.Concat(writer.Projects.Skip(start)).Where(p => IsProject(p) && File.Exists(p) && !visited.Contains(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        if (listed.Count > 0 && !listed.Any(p => visited.Contains(p.Project))) writer.Notes.Add("the solution uses none of the listed packages directly. One that comes only through another package stays a package; da-monorepo status <project> says more");
        Git.HiddenFolder(Path.GetDirectoryName(target)!);
        await SolutionSerializers.SlnXml.SaveAsync(target, model, CancellationToken.None);
        return (target, writer.Added, writer.Notes.Distinct().ToList());
    }

    /// <summary>The folder with .git above a project, by the path the project has here: git itself would follow a symbolic link.</summary>
    static string Checkout(string project)
    {
        for (var at = Path.GetDirectoryName(project); at != null; at = Path.GetDirectoryName(at))
            if (Path.Exists(Path.Combine(at, ".git"))) return at;
        return Path.GetDirectoryName(project)!;
    }

    /// <summary>What projects reference. One that MSBuild cannot read is left out, with a note: the solution is for the others too.</summary>
    static IReadOnlyList<(string Of, string Kind, string Name)> References(IReadOnlyList<string> projects, (string Name, string? Value)[] build, List<string> notes)
    {
        try { return MsBuild.References(projects, true, build); }
        catch (ToolException) when (projects.Count > 1)
        {
            var half = projects.Count / 2;
            return [.. References(projects.Take(half).ToList(), build, notes), .. References(projects.Skip(half).ToList(), build, notes)];
        }
        catch (ToolException)
        {
            notes.Add($"{projects[0]} cannot be read now, so what it references may be missing");
            return [];
        }
    }

    /// <summary>The last part of the folder. The root of a drive, a share or a disk has its own name or none.</summary>
    internal static string NameFor(string level) =>
        (new DirectoryInfo(level).Name.Split('/', '\\', ':').LastOrDefault(p => p.Length > 0) ?? "all") + ".da-monorepo.slnx";

    /// <summary>One solution for several checkouts: each with its own solution folders, tests and files, below a folder of its name.</summary>
    public static async Task<(string Path, IReadOnlyList<string> Notes)> Merge(string level, IReadOnlyList<string> checkouts)
    {
        var target = Path.Combine(level, LevelFile.LocalFolder, NameFor(level));
        var merged = new SolutionModel();
        var writer = new Writer(target, merged);
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var checkout in checkouts.Select(c => Path.TrimEndingDirectorySeparator(Path.GetFullPath(c))).Distinct())
        {
            var folderName = new DirectoryInfo(checkout) is { Parent.Name: var parent, Name: var own } && checkouts.Any(c => !Paths.Same(c, checkout) && Path.GetFileName(Path.TrimEndingDirectorySeparator(c)).Equals(own, StringComparison.OrdinalIgnoreCase))
                ? $"{own} ({parent.TrimEnd(':', '\\')})" : new DirectoryInfo(checkout).Name;
            for (var (name, i) = (folderName, 2); !roots.Add(folderName); i++) folderName = $"{name} {i}";
            await writer.Take(checkout, $"/{folderName}/");
        }
        Git.HiddenFolder(Path.GetDirectoryName(target)!);
        await SolutionSerializers.SlnXml.SaveAsync(target, merged, CancellationToken.None);
        return (target, writer.Notes);
    }

    /// <summary>Adds projects and whole checkouts to a solution that is written to another folder.</summary>
    sealed class Writer(string target, SolutionModel model)
    {
        public List<string> Notes { get; } = [];
        /// <summary>Two solutions can hold one project; it stays where it came first.</summary>
        public List<string> Projects { get; } = model.SolutionProjects.Select(p => Path.GetFullPath(p.FilePath, Path.GetDirectoryName(target)!)).ToList();

        public int Added { get; private set; }

        public bool Has(string project) => Projects.Any(p => Paths.Same(p, project));

        /// <summary>The solution of a checkout, below a folder; without one, its projects.</summary>
        public async Task Take(string checkout, string root)
        {
            // Several at the root: the one with the most projects holds the others in practice.
            var models = new List<(string File, SolutionModel Model)>();
            foreach (var file in Solutions(checkout))
                try { models.Add((file, await Open(file))); }
                catch (ToolException e) { Notes.Add(e.Message); }
            if (models.Count == 0)
            {
                foreach (var project in SourceScan.Find(checkout)) Add(project, null, root);
                return;
            }
            var (solution, taken) = models.MaxBy(m => m.Model.SolutionProjects.Count);
            if (models.Count > 1) Notes.Add($"{Path.GetFileName(checkout)} has {models.Count} solutions; {Path.GetFileName(solution)} is taken");
            var directory = Path.GetDirectoryName(solution)!;
            foreach (var folder in taken.SolutionFolders)
            {
                var copy = Folder(root + folder.Path.TrimStart('/'));
                foreach (var file in folder.Files ?? []) copy.AddFile(FromTarget(Path.GetFullPath(file.Replace('\\', '/'), directory)));
            }
            foreach (var project in taken.SolutionProjects)
                Add(Path.GetFullPath(project.FilePath.Replace('\\', '/'), directory), project.Type, root + project.Parent?.Path.TrimStart('/'));
        }

        public void Add(string project, string? type, string folder)
        {
            if (!File.Exists(project))
            {
                Notes.Add($"{project} {(Directory.Exists(project) ? "is a folder, not a project file," : "does not exist")} and is left out");
                return;
            }
            if (Has(project)) return;
            Projects.Add(project);
            // .csproj and its kind need no type; the extension of another one may not say it.
            try { model.AddProject(FromTarget(project), IsProject(project) || string.IsNullOrEmpty(type) ? null : type, FreeFolder(model, folder, project)); Added++; }
            catch (Exception e) when (e is SolutionException or ArgumentException) { Notes.Add($"{project} is left out: {e.Message}"); }
        }

        string FromTarget(string path) => Paths.Relative(Path.GetDirectoryName(target)!, path);
        SolutionFolderModel Folder(string path) => model.FindFolder(path) ?? model.AddFolder(path);
    }

    /// <summary>A solution folder for a project. A folder cannot hold two of one name, so the second one gets a folder of its own below, named as its folders on the disk.</summary>
    static SolutionFolderModel FreeFolder(SolutionModel model, string folder, string project)
    {
        for (var at = new FileInfo(project).Directory; at != null && Taken(); at = at.Parent) folder += $"{at.Name.TrimEnd(':', '\\')}/";
        return model.FindFolder(folder) ?? model.AddFolder(folder);

        bool Taken() => model.SolutionProjects.Any(p => p.Parent?.Path == folder && Path.GetFileNameWithoutExtension(p.FilePath).Equals(Path.GetFileNameWithoutExtension(project), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The solutions at the root of a checkout, without the ones for a part of it.</summary>
    public static IReadOnlyList<string> Solutions(string checkout) =>
        Directory.GetFiles(checkout).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".sln" or ".slnx").Order(StringComparer.OrdinalIgnoreCase).ToList();

    static bool IsProject(string path) => SourceScan.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>The .NET projects of a solution; a project file is its own answer.</summary>
    public static async Task<IReadOnlyList<string>> Projects(string file)
    {
        if (IsProject(file)) return [file];
        return (await Open(file)).SolutionProjects.Select(p => Path.GetFullPath(p.FilePath.Replace('\\', '/'), Path.GetDirectoryName(file)!)).Where(IsProject).ToList();
    }

    static async Task<SolutionModel> Open(string solution)
    {
        var serializer = SolutionSerializers.GetSerializerByMoniker(solution) ?? throw new ToolException($"{solution} is not a solution file");
        try { return await serializer.OpenAsync(solution, CancellationToken.None); }
        catch (Exception e) when (e is not IOException) { throw new ToolException($"{solution} cannot be read: {e.Message}"); }
    }
}
