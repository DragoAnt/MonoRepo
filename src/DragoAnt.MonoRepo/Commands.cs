namespace DragoAnt.MonoRepo;

/// <summary>The commands that change one list.</summary>
internal sealed class Commands(string current, TextWriter output, bool global, string? at)
{
    string FilePath => global ? LevelFile.GlobalPath
        : LevelFile.Of(at != null ? Path.GetFullPath(at, current) : Git.Root(current) ?? current);

    /// <summary>The one that a command takes something out of or reads again: without an option also the nearest one above.</summary>
    LevelFile Existing() => File.Exists(FilePath) ? LevelFile.Open(FilePath)
        : at == null && !global && LevelFile.Nearest(current) is { } above ? LevelFile.Open(above)
        : throw new ToolException($"{FilePath} does not exist. da-monorepo add <checkout> writes it; --at <dir> and --global name another one");

    public static int Dotnet(string[] arguments, string current, TextWriter error)
    {
        Refresh(current, error);
        if (LevelFile.Nearest(current) == null && !File.Exists(LevelFile.GlobalPath))
            error.WriteLine($"da-monorepo: no {LevelFile.LocalFolder}/{LevelFile.FileName} from {current} up and no global one. Only projects below that have a file of their own are switched; run it in their folder to switch the whole chain");
        var exit = MsBuild.Pass(current, arguments, MsBuild.Environment(current));
        if (exit != 0) foreach (var hint in Hints(current)) error.WriteLine($"da-monorepo: {hint}");
        return exit;
    }

    /// <summary>What often stands behind a build that fails from source only: the checkout is old, or the .NET SDK is.</summary>
    static IEnumerable<string> Hints(string directory)
    {
        IReadOnlyList<PoolPackage> pool;
        try { pool = MsBuild.PoolAt(directory).Packages; }
        catch (ToolException) { yield break; }
        var checkouts = pool.Where(p => p.Keep.Length == 0 && File.Exists(p.Project)).Select(p => Git.Root(Path.GetDirectoryName(p.Project)!)).OfType<string>().Distinct().ToList();
        // With many of them each hint would be noise, and take its time.
        if (checkouts.Count is 0 or > 8) yield break;
        var here = MsBuild.SdkVersion(directory);
        foreach (var checkout in checkouts.Where(c => !Paths.Contains(c, directory)))
        {
            if (Old(checkout) is { } old) yield return $"{old}. A member that is missing may be there";
            var theirs = MsBuild.SdkVersion(checkout);
            if (int.TryParse(here.Split('.')[0], out var mine) && int.TryParse(theirs.Split('.')[0], out var needed) && needed > mine)
                yield return $"{Path.GetFileName(checkout)} is built with the .NET SDK {here} of this folder, and by itself uses {theirs}. Errors in its code can come from that; start the build in the folder of the list to use a newer one";
        }
    }

    static string? Old(string checkout) =>
        Git.Behind(checkout) is var (commits, branch) ? $"{Path.GetFileName(checkout)} is {commits} commit{(commits == 1 ? "" : "s")} behind {branch}, as fetched last" : null;

    /// <summary>Reads the checkouts again whose solution or projects changed, in every list that counts for a folder.</summary>
    public static void Refresh(string directory, TextWriter output)
    {
        var files = Status.Files(directory);
        // The nearest choice decides what is built from source; the others can wait.
        var chosen = files.LastOrDefault(f => f.Chosen != null)?.Chosen;
        foreach (var file in files)
        {
            var changed = file.Changed(chosen);
            if (changed.Count == 0) continue;
            var before = file.Packages.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            new Commands(directory, TextWriter.Null, Paths.Same(file.Path, LevelFile.GlobalPath), file.Level).Read(file, again: changed);
            var after = file.Packages.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            output.WriteLine($"da-monorepo: read again, because a solution or project changed: {string.Join(", ", changed.Select(Path.GetFileName))}{Said("new", after.Except(before))}{Said("gone", before.Except(after))}");
        }

        static string Said(string what, IEnumerable<string> ids) => ids.Order(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } some ? $"; {what}: {string.Join(", ", some)}" : "";
    }

    public int Add(IReadOnlyList<string> checkouts, bool clear)
    {
        var file = LevelFile.Open(FilePath);
        if (clear) file.Clear = true;
        foreach (var checkout in checkouts)
        {
            var path = checkout.Trim().Length > 0 ? Path.GetFullPath(checkout, current) : throw new ToolException("a checkout has an empty name");
            if (!Path.Exists(path)) throw new ToolException($"{path} does not exist");
            file.AddSource(path);
        }
        Read(file, checkouts.Select(c => Path.GetFullPath(c, current)).ToList());
        return 0;
    }

    /// <summary>Every git checkout directly in a folder, by default the one of the list, that makes a package.</summary>
    public int AddAll(string? folder, bool clear)
    {
        var file = LevelFile.Open(FilePath);
        if (clear) file.Clear = true;
        folder = folder == null ? file.Level : Path.GetFullPath(folder, current);
        if (!Directory.Exists(folder)) throw new ToolException($"{folder} does not exist");
        var checkouts = Directory.GetDirectories(folder).Where(d => Path.Exists(Path.Combine(d, ".git"))).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (checkouts.Count == 0) throw new ToolException($"{folder} has no git checkout directly in it");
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

    void Read(LevelFile file, IReadOnlyList<string>? added = null, IReadOnlyList<string>? dropEmpty = null, IReadOnlyList<string>? again = null)
    {
        // MSBuild reads these in a path, and would find no list or another one.
        if (new[] { ";", "@(" }.FirstOrDefault(file.Level.Contains) is { } sign)
            throw new ToolException($"MSBuild cannot use a list below a folder with '{sign}' in its name: {file.Level}");
        var projects = new List<SourceProject>();
        var notes = new List<string>();
        var keep = again == null ? null : file.Sources.Where(s => !again.Contains(s)).ToList();
        var sources = again ?? file.Sources;
        var scans = new (IReadOnlyList<SourceProject> Projects, IReadOnlyList<string> Notes, ToolException? Problem)[sources.Count];
        // MSBuild uses the processors by itself; a few at a time only fill its pauses.
        Parallel.For(0, sources.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            if (!Path.Exists(sources[i])) return;
            if (sources.Count > 3 && !Console.IsErrorRedirected) Console.Error.WriteLine($"reading {Path.GetFileName(sources[i])}");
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
        file.SetPackages(projects, keep);
        file.Save();
        output.WriteLine(file.Path);
        var width = projects.Select(p => p.Source.Length).DefaultIfEmpty().Max();
        foreach (var source in projects.GroupBy(p => p.Source))
        {
            var taken = source.Where(p => p.Keep == null).Select(p => p.IsAnalyzer ? $"{p.PackageId} (analyzer)" : p.PackageId).ToList();
            output.WriteLine($"  {source.Key.PadRight(width)}  {(taken.Count is > 0 and <= 5 ? string.Join(", ", taken) : $"{taken.Count} packages")} from source");
        }
        // Of a whole folder nobody reads a line per package; status has them.
        if (dropEmpty != null)
        {
            notes.RemoveAll(n => n.Contains(" is left out: ", StringComparison.Ordinal) && n.Contains(" makes ", StringComparison.Ordinal) || n.Contains(" adds files to its package ", StringComparison.Ordinal));
            var kept = projects.Where(p => p.Keep != null).GroupBy(p => p.Source).Select(g => $"{g.Key} {g.Count()}").ToList();
            if (kept.Count > 0) notes.Add($"stay packages, because a project cannot bring everything they have: {string.Join(", ", kept)}. da-monorepo status says why for each");
        }
        else foreach (var p in projects.Where(p => p.Keep != null)) notes.Add($"{p.PackageId} stays a package: {p.Keep}. da-monorepo use {p.PackageId} takes the project all the same");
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
        foreach (var old in MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current).Packages.Where(p => p.Keep.Length == 0).Select(p => Git.Root(Path.GetDirectoryName(p.Project)!)).OfType<string>().Distinct().Take(chosen.Count > 0 ? 20 : 0).Select(Old).OfType<string>())
            output.WriteLine($"Note: {old}");
        output.WriteLine(chosen.Count > 0 ? $"From source under {file.Level}: only {string.Join(", ", chosen.Select(c => c.Name))}" : $"From source under {file.Level}: everything that is listed");
        return 0;
    }

    /// <summary>Everything listed for a folder, also what is switched off there.</summary>
    IReadOnlyList<PoolPackage> Listed(LevelFile file) => MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current, true).Packages;

    /// <summary>A package by its id, or a source by its name, owner/name, or the last part of it.</summary>
    static (string Name, bool IsSource) Find(IReadOnlyList<PoolPackage> pool, string name) =>
        pool.FirstOrDefault(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } package ? (package.Id, false)
        : pool.Select(p => p.Source).FirstOrDefault(s => s.Equals(name, StringComparison.OrdinalIgnoreCase) || s.EndsWith('/' + name, StringComparison.OrdinalIgnoreCase)) is { Length: > 0 } source ? (source, true)
        : throw new ToolException($"no list has a package or a repository '{name}'. Repositories: {string.Join(", ", pool.Select(p => p.Source).Distinct())}");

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

    public async Task<int> Solution(IReadOnlyList<string> names, bool all)
    {
        var paths = names.Select(n => Path.GetFullPath(n, current)).ToList();
        if (paths.FirstOrDefault(p => !Path.Exists(p)) is { } missing) throw new ToolException($"{missing} does not exist");
        string path;
        if (!all && paths is [var solution] && File.Exists(solution))
        {
            Refresh(Path.GetDirectoryName(solution)!, output);
            (path, var added) = await IdeSolution.Write(solution, MsBuild.PoolAt(Path.GetDirectoryName(solution)!).Packages);
            output.WriteLine($"{path}: {added} source project{(added == 1 ? "" : "s")} added");
        }
        else
        {
            var level = Path.GetFullPath(at ?? ".", current);
            var checkouts = all ? Here(level) : paths.Select(p => File.Exists(p) ? Path.GetDirectoryName(p)! : p).ToList();
            if (checkouts.Count == 0) throw new ToolException($"{level} has no git checkout directly in it{(all ? " that is chosen" : "")}");
            (path, var notes) = await IdeSolution.Merge(level, checkouts);
            output.WriteLine($"{path}: {string.Join(", ", checkouts.Select(Path.GetFileName))}, each with its solution folders and tests");
            foreach (var note in notes) output.WriteLine($"Note: {note}");
        }
        output.WriteLine("Open it to work with the source; the original solutions use the packages");
        if (Hook.State != "installed") output.WriteLine("Note: an IDE and a plain dotnet build switch it after da-monorepo install");
        return 0;

        // The checkouts of the folder; after an only, those it names.
        static List<string> Here(string level)
        {
            var checkouts = Directory.GetDirectories(level).Where(d => Path.Exists(Path.Combine(d, ".git"))).Order(StringComparer.OrdinalIgnoreCase).ToList();
            var chosen = Status.Files(level).Any(f => f.Chosen != null) ? MsBuild.PoolAt(level).Packages : null;
            return chosen == null ? checkouts : checkouts.Where(c => chosen.Any(p => Paths.Contains(c, p.Project))).ToList();
        }
    }
}
