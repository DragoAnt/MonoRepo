using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace DragoAnt.MonoRepo;

/// <summary>Solutions for an IDE: an original one plus the source projects, or several checkouts in one. No original file is touched.</summary>
internal static class IdeSolution
{
    public static async Task<(string Path, int Added)> Write(string solution, IEnumerable<PoolPackage> packages)
    {
        solution = Path.GetFullPath(solution);
        var model = await Open(solution);
        var directory = Path.GetDirectoryName(solution)!;
        // Beside the original solution, a plain dotnet build would find two and take none.
        var target = Path.Combine(directory, LevelFile.LocalFolder, Path.GetFileNameWithoutExtension(solution) + ".da-monorepo.slnx");
        // Every path in the solution is relative to its folder, which is another one now.
        string Moved(string path) => Paths.Relative(Path.GetDirectoryName(target)!, Path.GetFullPath(path.Replace('\\', '/'), directory));
        foreach (var project in model.SolutionProjects) project.FilePath = Moved(project.FilePath);
        foreach (var each in model.SolutionFolders)
            foreach (var file in each.Files?.ToList() ?? [])
            {
                each.RemoveFile(file);
                each.AddFile(Moved(file));
            }
        var known = model.SolutionProjects.Select(p => Path.GetFullPath(p.FilePath, Path.GetDirectoryName(target)!)).ToList();
        var added = 0;
        var sources = packages.Where(p => p.Keep.Length == 0 && File.Exists(p.Project)).Select(p => (p.Project, p.Source)).ToList();
        foreach (var (project, source) in sources) Add(project, source);
        // An IDE builds only what is in the solution, so what the source projects reference and nobody packs is needed too.
        for (var next = sources; next.Count > 0;)
        {
            var references = MsBuild.References(next.Select(n => n.Project).ToList());
            next = references.Where(r => r.Kind == "Project").Select(r => (Project: Path.GetFullPath(r.Name), next.First(n => Paths.Same(n.Project, r.Of)).Source))
                .Where(r => File.Exists(r.Project) && IsProject(r.Project)).DistinctBy(r => r.Project).Where(r => Add(r.Project, r.Source)).ToList();
        }
        Git.HiddenFolder(Path.GetDirectoryName(target)!);
        await SolutionSerializers.SlnXml.SaveAsync(target, model, CancellationToken.None);
        return (target, added);

        bool Add(string project, string source)
        {
            if (known.Any(k => Paths.Same(k, project))) return false;
            known.Add(project);
            model.AddProject(Moved(project), null, FreeFolder(model, $"/{LevelFile.LocalFolder}/{(source.Length > 0 ? source : "other")}/", project));
            added++;
            return true;
        }
    }

    /// <summary>One solution for several checkouts: each with its own solution folders, tests and files, below a folder of its name.</summary>
    public static async Task<(string Path, IReadOnlyList<string> Notes)> Merge(string level, IReadOnlyList<string> checkouts)
    {
        var target = Path.Combine(level, LevelFile.LocalFolder, new DirectoryInfo(level).Name.TrimEnd(':', '\\') + ".da-monorepo.slnx");
        var merged = new SolutionModel();
        var notes = new List<string>();
        // Two solutions can hold one project; it stays where it came first.
        var known = new List<string>();
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var checkout in checkouts.Select(c => Path.TrimEndingDirectorySeparator(Path.GetFullPath(c))).Distinct())
        {
            var folderName = new DirectoryInfo(checkout) is { Parent.Name: var parent, Name: var own } && checkouts.Any(c => !Paths.Same(c, checkout) && Path.GetFileName(Path.TrimEndingDirectorySeparator(c)).Equals(own, StringComparison.OrdinalIgnoreCase))
                ? $"{own} ({parent.TrimEnd(':', '\\')})" : new DirectoryInfo(checkout).Name;
            for (var (name, i) = (folderName, 2); !roots.Add(folderName); i++) folderName = $"{name} {i}";
            var root = $"/{folderName}/";
            var solutions = Solutions(checkout);
            if (solutions.Count == 0)
            {
                foreach (var project in SourceScan.Find(checkout)) Add(project, null, root);
                continue;
            }
            // Several at the root: the one with the most projects holds the others in practice.
            var models = new List<(string File, SolutionModel Model)>();
            foreach (var file in solutions)
                try { models.Add((file, await Open(file))); }
                catch (ToolException e) { notes.Add(e.Message); }
            if (models.Count == 0)
            {
                foreach (var project in SourceScan.Find(checkout)) Add(project, null, root);
                continue;
            }
            var (solution, model) = models.MaxBy(m => m.Model.SolutionProjects.Count);
            if (models.Count > 1) notes.Add($"{Path.GetFileName(checkout)} has {models.Count} solutions; {Path.GetFileName(solution)} is taken");
            var directory = Path.GetDirectoryName(solution)!;
            foreach (var folder in model.SolutionFolders)
            {
                var copy = Folder(root + folder.Path.TrimStart('/'));
                foreach (var file in folder.Files ?? []) copy.AddFile(FromTarget(Path.GetFullPath(file.Replace('\\', '/'), directory)));
            }
            foreach (var project in model.SolutionProjects)
                Add(Path.GetFullPath(project.FilePath.Replace('\\', '/'), directory), project.Type, root + project.Parent?.Path.TrimStart('/'));
        }
        Git.HiddenFolder(Path.GetDirectoryName(target)!);
        await SolutionSerializers.SlnXml.SaveAsync(target, merged, CancellationToken.None);
        return (target, notes);

        string FromTarget(string path) => Paths.Relative(Path.GetDirectoryName(target)!, path);
        SolutionFolderModel Folder(string path) => merged.FindFolder(path) ?? merged.AddFolder(path);

        void Add(string project, string? type, string folder)
        {
            if (!File.Exists(project))
            {
                notes.Add($"{project} {(Directory.Exists(project) ? "is a folder, not a project file," : "does not exist")} and is left out");
                return;
            }
            if (known.Any(k => Paths.Same(k, project))) return;
            known.Add(project);
            // .csproj and its kind need no type; the extension of another one may not say it.
            try { merged.AddProject(FromTarget(project), IsProject(project) || string.IsNullOrEmpty(type) ? null : type, FreeFolder(merged, folder, project)); }
            catch (SolutionException e) { notes.Add($"{project} is left out: {e.Message}"); }
        }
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
