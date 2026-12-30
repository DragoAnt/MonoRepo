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
        foreach (var package in packages.Where(p => p.Keep.Length == 0 && File.Exists(p.Project) && !known.Any(k => Paths.Same(k, p.Project))))
        {
            var folder = $"/{LevelFile.LocalFolder}/{(package.Source.Length > 0 ? package.Source : "other")}/";
            model.AddProject(Moved(package.Project), null, model.FindFolder(folder) ?? model.AddFolder(folder));
            added++;
        }
        Git.HiddenFolder(Path.GetDirectoryName(target)!);
        await SolutionSerializers.SlnXml.SaveAsync(target, model, CancellationToken.None);
        return (target, added);
    }

    /// <summary>One solution for several checkouts: each with its own solution folders, tests and files, below a folder of its name.</summary>
    public static async Task<(string Path, IReadOnlyList<string> Notes)> Merge(string level, IReadOnlyList<string> checkouts)
    {
        var target = Path.Combine(level, LevelFile.LocalFolder, new DirectoryInfo(level).Name.TrimEnd(':', '\\') + ".da-monorepo.slnx");
        var merged = new SolutionModel();
        var notes = new List<string>();
        foreach (var checkout in checkouts)
        {
            var root = $"/{new DirectoryInfo(checkout).Name}/";
            var solutions = Solutions(checkout);
            if (solutions.Count == 0)
            {
                foreach (var project in SourceScan.Find(checkout)) Add(project, null, root);
                continue;
            }
            // Several at the root: the one with the most projects holds the others in practice.
            var models = new List<(string File, SolutionModel Model)>();
            foreach (var file in solutions) models.Add((file, await Open(file)));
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
                notes.Add($"{project} does not exist and is left out");
                return;
            }
            // .csproj and its kind need no type; the extension of another one may not say it.
            try { merged.AddProject(FromTarget(project), IsProject(project) || string.IsNullOrEmpty(type) ? null : type, Folder(folder)); }
            catch (SolutionException e) { notes.Add($"{project} is left out: {e.Message}"); }
        }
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
