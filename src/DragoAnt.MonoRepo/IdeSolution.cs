using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace DragoAnt.MonoRepo;

/// <summary>A second solution for an IDE: the original one plus the source projects. The original file is not touched.</summary>
internal static class IdeSolution
{
    public static async Task<(string Path, int Added)> Write(string solution, IEnumerable<PoolPackage> packages)
    {
        solution = Path.GetFullPath(solution);
        var model = await Open(solution);
        var directory = Path.GetDirectoryName(solution)!;
        var known = model.SolutionProjects.Select(p => Path.GetFullPath(p.FilePath, directory)).ToList();
        var added = 0;
        foreach (var package in packages.Where(p => p.Keep.Length == 0 && File.Exists(p.Project) && !known.Any(k => Paths.Same(k, p.Project))))
        {
            var folder = $"/monorepo/{(package.Source.Length > 0 ? package.Source : "other")}/";
            model.AddProject(Paths.Relative(directory, package.Project), null, model.FindFolder(folder) ?? model.AddFolder(folder));
            added++;
        }
        var target = Path.Combine(directory, Path.GetFileNameWithoutExtension(solution) + ".monorepo.slnx");
        await SolutionSerializers.SlnXml.SaveAsync(target, model, CancellationToken.None);
        return (target, added);
    }

    /// <summary>The .NET projects of a solution; a project file is its own answer.</summary>
    public static async Task<IReadOnlyList<string>> Projects(string file)
    {
        if (IsProject(file)) return [file];
        return (await Open(file)).SolutionProjects.Select(p => Path.GetFullPath(p.FilePath.Replace('\\', '/'), Path.GetDirectoryName(file)!)).Where(IsProject).ToList();

        static bool IsProject(string path) => SourceScan.Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

    static async Task<SolutionModel> Open(string solution)
    {
        var serializer = SolutionSerializers.GetSerializerByMoniker(solution) ?? throw new ToolException($"{solution} is not a solution file");
        try { return await serializer.OpenAsync(solution, CancellationToken.None); }
        catch (Exception e) when (e is not IOException) { throw new ToolException($"{solution} cannot be read: {e.Message}"); }
    }
}
