namespace DragoAnt.MonoRepo;

/// <summary>The commands that change one list.</summary>
internal sealed class Commands(string current, TextWriter output, bool global, string? at)
{
    string FilePath => global ? LevelFile.GlobalPath
        : LevelFile.Of(at != null ? Path.GetFullPath(at, current) : Git.Root(current) ?? current);

    LevelFile Existing() => File.Exists(FilePath) ? LevelFile.Open(FilePath)
        : throw new ToolException($"{FilePath} does not exist. da-monorepo add <checkout> writes it; --at <dir> and --global name another one");

    public static int Dotnet(string[] arguments, string current, TextWriter error)
    {
        if (LevelFile.Nearest(current) == null && !File.Exists(LevelFile.GlobalPath))
            error.WriteLine($"da-monorepo: no {LevelFile.LocalFolder}/{LevelFile.FileName} from {current} up and no global one. Only projects below that have a file of their own are switched; run it in their folder to switch the whole chain");
        return MsBuild.Pass(current, arguments, MsBuild.Environment(current));
    }

    public int Add(IReadOnlyList<string> checkouts)
    {
        var file = LevelFile.Open(FilePath);
        foreach (var checkout in checkouts)
        {
            var path = checkout.Trim().Length > 0 ? Path.GetFullPath(checkout, current) : throw new ToolException("a checkout has an empty name");
            if (!Path.Exists(path)) throw new ToolException($"{path} does not exist");
            file.AddSource(path);
        }
        Read(file, checkouts.Select(c => Path.GetFullPath(c, current)).ToList());
        return 0;
    }

    /// <summary>Every git checkout directly in the folder of the list that makes a package.</summary>
    public int AddAll()
    {
        var file = LevelFile.Open(FilePath);
        var checkouts = Directory.GetDirectories(file.Level).Where(d => Path.Exists(Path.Combine(d, ".git"))).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (checkouts.Count == 0) throw new ToolException($"{file.Level} has no git checkout directly in it");
        foreach (var checkout in checkouts) file.AddSource(checkout);
        Read(file, dropEmpty: checkouts);
        return 0;
    }

    public int Remove(IReadOnlyList<string> checkouts)
    {
        var file = Existing();
        foreach (var checkout in checkouts)
            if (!file.RemoveSource(Path.GetFullPath(checkout, current))) throw new ToolException($"{file.Path} does not list {checkout}");
        Read(file);
        return 0;
    }

    public int Sync()
    {
        Read(Existing());
        return 0;
    }

    void Read(LevelFile file, IReadOnlyList<string>? added = null, IReadOnlyList<string>? dropEmpty = null)
    {
        // MSBuild reads these in a path, and would find no list or another one.
        if (new[] { ";", "@(" }.FirstOrDefault(file.Level.Contains) is { } sign)
            throw new ToolException($"MSBuild cannot use a list below a folder with '{sign}' in its name: {file.Level}");
        var projects = new List<SourceProject>();
        var notes = new List<string>();
        var sources = file.Sources;
        var scans = new (IReadOnlyList<SourceProject> Projects, IReadOnlyList<string> Notes, ToolException? Problem)[sources.Count];
        // MSBuild uses the processors by itself; a few at a time only fill its pauses.
        Parallel.For(0, sources.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            if (!Path.Exists(sources[i])) return;
            try { scans[i] = (SourceScan.Run(sources[i]) is var (projects, notes) ? projects : [], notes, null); }
            catch (ToolException e) { scans[i] = ([], [], e); }
        });
        for (var i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            if (!Path.Exists(source))
            {
                notes.Add($"{source} does not exist any more; its packages are dropped. da-monorepo remove takes it out");
                continue;
            }
            var (found, said, problem) = scans[i];
            if (found.Count == 0 && dropEmpty?.Any(d => Paths.Same(d, source)) == true)
            {
                file.RemoveSource(source);
                continue;
            }
            if (problem != null)
            {
                if (added?.Any(a => Paths.Same(a, source)) == true) throw problem;
                // One that was listed before must not stand in the way of the others.
                notes.Add($"{problem.Message}; its packages are dropped. da-monorepo sync reads it again");
                continue;
            }
            notes.AddRange(said);
            if (found.Count == 0) notes.Add($"{Paths.Relative(file.Level, source)} makes no package: no project there is packable");
            foreach (var project in found)
                if (projects.FirstOrDefault(p => p.PackageId.Equals(project.PackageId, StringComparison.OrdinalIgnoreCase)) is { } first)
                    notes.Add($"{project.Path} is left out: {first.Path} makes {project.PackageId} too");
                else projects.Add(project);
        }
        file.SetPackages(projects);
        file.Save();
        output.WriteLine(file.Path);
        var width = projects.Select(p => p.Source.Length).DefaultIfEmpty().Max();
        foreach (var source in projects.GroupBy(p => p.Source))
        {
            var taken = source.Where(p => p.Keep == null).Select(p => p.IsAnalyzer ? $"{p.PackageId} (analyzer)" : p.PackageId).ToList();
            output.WriteLine($"  {source.Key.PadRight(width)}  {(taken.Count is > 0 and <= 5 ? string.Join(", ", taken) : $"{taken.Count} packages")} from source");
        }
        foreach (var p in projects.Where(p => p.Keep != null)) notes.Add($"{p.PackageId} stays a package: {p.Keep}. da-monorepo use {p.PackageId} takes the project all the same");
        var outside = global ? [] : file.Sources.Where(s => !Paths.Contains(file.Level, s)).ToList();
        if (outside.Count > 0)
            notes.Add($"outside this folder: {string.Join(", ", outside.Select(s => Paths.Relative(file.Level, s)))}. Their own references follow this list with da-monorepo dotnet and in the solution that da-monorepo slnx writes; for any other plain dotnet build, write the list above all of them: --at <common folder>");
        foreach (var note in notes) output.WriteLine($"Note: {note}");
    }

    public int Skip(IReadOnlyList<string> names)
    {
        var file = LevelFile.Open(FilePath);
        var pool = Listed(file);
        foreach (var name in names)
        {
            if (file.Skips(name)) continue;
            var (found, isSource) = Find(pool, name);
            file.Skip(found, isSource);
            output.WriteLine($"{name} stays a package under {file.Level}");
        }
        file.Save();
        return 0;
    }

    public int Only(IReadOnlyList<string> names)
    {
        var file = names.Count > 0 ? LevelFile.Open(FilePath) : Existing();
        var pool = Listed(file);
        var chosen = names.Select(n => Find(pool, n)).Distinct().ToList();
        file.Only(chosen);
        file.Save();
        output.WriteLine(chosen.Count > 0 ? $"From source under {file.Level}: only {string.Join(", ", chosen.Select(c => c.Name))}" : $"From source under {file.Level}: everything that is listed");
        return 0;
    }

    /// <summary>Everything listed for a folder, also what is switched off there.</summary>
    IReadOnlyList<PoolPackage> Listed(LevelFile file) => MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current, true).Packages;

    /// <summary>A package by its id, or a source by its name, owner/name, or the last part of it.</summary>
    static (string Name, bool IsSource) Find(IReadOnlyList<PoolPackage> pool, string name) =>
        pool.FirstOrDefault(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } package ? (package.Id, false)
        : pool.Select(p => p.Source).FirstOrDefault(s => s.Equals(name, StringComparison.OrdinalIgnoreCase) || s.EndsWith('/' + name, StringComparison.OrdinalIgnoreCase)) is { Length: > 0 } source ? (source, true)
        : throw new ToolException($"no file lists a package or a source '{name}'. Sources: {string.Join(", ", pool.Select(p => p.Source).Distinct())}");

    public int Unskip(IReadOnlyList<string> names)
    {
        var file = Existing();
        foreach (var name in names)
            if (!file.Unskip(name)) throw new ToolException($"{file.Path} does not skip {name}");
        file.Save();
        output.WriteLine($"{string.Join(", ", names)}: no longer skipped");
        return 0;
    }

    public int Use(IReadOnlyList<string> names, bool use)
    {
        var file = use ? LevelFile.Open(FilePath) : Existing();
        var pool = use ? MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current).Packages : [];
        foreach (var name in names)
            if (!use) { if (!file.Unuse(name)) throw new ToolException($"{file.Path} does not use {name}"); }
            else if (pool.Any(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase))) file.Use(name);
            else throw new ToolException($"no file lists a package '{name}' (see da-monorepo status)");
        file.Save();
        output.WriteLine(use ? $"{string.Join(", ", names)}: from source, without the build or content files of the package" : $"{string.Join(", ", names)}: back to the default");
        return 0;
    }

    public int Clear(bool clear)
    {
        var file = clear ? LevelFile.Open(FilePath) : Existing();
        file.Clear = clear;
        file.Save();
        output.WriteLine(clear ? $"{file.Path} ignores the packages listed above it, the global ones too" : $"{file.Path} adds to the files above it");
        return 0;
    }

    public int Attach(string package, string project, bool attach)
    {
        var file = attach ? LevelFile.Open(FilePath) : Existing();
        if (Path.GetExtension(project).ToLowerInvariant() is ".csproj" or ".fsproj" or ".vbproj") project = Path.GetFileNameWithoutExtension(project);
        if (attach && !MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current).Packages.Any(p => p.Id.Equals(package, StringComparison.OrdinalIgnoreCase)))
            throw new ToolException($"no file lists a package '{package}' (see da-monorepo status)");
        if (attach) file.Attach(package, project);
        else if (!file.Detach(package, project)) throw new ToolException($"{file.Path} does not attach {package} to {project}");
        file.Save();
        output.WriteLine(attach ? $"{project} references the source of {package}" : $"{project} no longer references the source of {package}");
        return 0;
    }

    public int Enable(bool enable)
    {
        var file = LevelFile.Open(FilePath);
        file.Enabled = enable;
        file.Save();
        output.WriteLine($"DA_MonoRepoEnabled is {(enable ? "true" : "false")} under {(global ? "every folder" : file.Level)}");
        if (enable && Hook.State != "installed") output.WriteLine("Note: a plain dotnet build and an IDE see it after da-monorepo install");
        return 0;
    }

    public async Task<int> Solution(string solution)
    {
        solution = Path.GetFullPath(solution, current);
        if (!File.Exists(solution)) throw new ToolException($"{solution} does not exist");
        var (path, added) = await IdeSolution.Write(solution, MsBuild.PoolAt(Path.GetDirectoryName(solution)!).Packages);
        output.WriteLine($"{path}: {added} source project{(added == 1 ? "" : "s")} added");
        output.WriteLine("Open it to work with the source; the original solution uses the packages");
        if (Hook.State != "installed") output.WriteLine("Note: an IDE and a plain dotnet build switch it after da-monorepo install");
        return 0;
    }
}
