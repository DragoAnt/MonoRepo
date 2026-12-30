namespace DragoAnt.MonoRepo;

/// <summary>The commands that change one list.</summary>
internal sealed class Commands(string current, TextWriter output, bool global, string? at)
{
    string FilePath => global ? LevelFile.GlobalPath
        : LevelFile.Of(at != null ? Path.GetFullPath(at, current) : Git.Root(current) ?? current);

    /// <summary>The one that a command takes something out of or reads again: without an option also the nearest one above.</summary>
    LevelFile Existing() => File.Exists(FilePath) ? LevelFile.OpenToChange(FilePath)
        : at == null && !global && LevelFile.Nearest(current) is { } above ? LevelFile.OpenToChange(above)
        : throw new ToolException($"{FilePath} does not exist. da-monorepo add <checkout> writes it; --at <dir> and --global name another one");

    public static int Dotnet(string[] arguments, string current, TextWriter error)
    {
        Refresh(current, error);
        // A solution or project below can have a nearer list.
        var level = LevelFile.Nearest(current) is { } list ? Path.GetDirectoryName(Path.GetDirectoryName(list)!)! : null;
        foreach (var folder in arguments.Skip(1).TakeWhile(a => a != "--").Where(a => !a.StartsWith('-')).Select(a => Path.GetFullPath(a, current)).Where(Path.Exists).Select(p => File.Exists(p) ? Path.GetDirectoryName(p)! : p).Distinct().Where(f => (level == null || Paths.Contains(level, f)) && LevelFile.Nearest(f) != LevelFile.Nearest(current)))
            Refresh(folder, error);
        if (LevelFile.Nearest(current) == null && !File.Exists(LevelFile.GlobalPath))
            error.WriteLine($"da-monorepo: no {LevelFile.LocalFolder}/{LevelFile.FileName} from {current} up and no global one. Only projects below that have a file of their own are switched; run it in their folder to switch the whole chain");
        var exit = MsBuild.Pass(current, arguments, MsBuild.Environment(current));
        // A program or a check that fails by itself is no reason to look at the checkouts.
        if (exit != 0 && !MsBuild.Stopped && arguments is ["build" or "test" or "pack" or "publish" or "msbuild", ..]) foreach (var hint in Hints(current)) error.WriteLine($"da-monorepo: {hint}");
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
        var files = Status.Counting(directory);
        // The nearest choice decides what is built from source; the others can wait. What a list below it adds is not part of the choice.
        var last = files.FindLastIndex(f => f.Chosen != null);
        for (var i = 0; i < files.Count; i++)
        {
            var chosen = i <= last ? files[last].Chosen : null;
            if (files[i].Changed(chosen).Count == 0) continue;
            try { Again(files[i].Path, chosen); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { output.WriteLine($"da-monorepo: {files[i].Path} is out of date and cannot be written: {e.Message}"); }
        }

        void Again(string path, IReadOnlySet<string>? chosen)
        {
            using var file = LevelFile.OpenToChange(path);
            // Another command may have done it meanwhile.
            var changed = file.Changed(chosen);
            if (changed.Count == 0) return;
            var before = file.Packages.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var problems = new Commands(directory, TextWriter.Null, Paths.Same(file.Path, LevelFile.GlobalPath), file.Level).Read(file, again: changed);
            foreach (var problem in problems) output.WriteLine($"da-monorepo: {problem}");
            var after = file.Packages.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (changed.Count > problems.Count)
                output.WriteLine($"da-monorepo: read again, because a solution or project changed: {string.Join(", ", changed.Select(Path.GetFileName))}{Said("new", after.Except(before))}{Said("gone", before.Except(after))}");
        }

        static string Said(string what, IEnumerable<string> ids) => ids.Order(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } some ? $"; {what}: {string.Join(", ", some)}" : "";
    }

    public int Add(IReadOnlyList<string> checkouts, bool clear)
    {
        using var file = LevelFile.OpenToChange(FilePath);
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
        using var file = LevelFile.OpenToChange(FilePath);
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
        using var file = Existing();
        foreach (var checkout in checkouts)
            if (!file.RemoveSource(Path.GetFullPath(checkout, current))) throw new ToolException($"{file.Path} does not list {checkout}");
        Read(file);
        return 0;
    }

    public int Sync()
    {
        using var file = Existing();
        return Read(file).Count > 0 ? 1 : 0;
    }

    /// <summary>Asks the checkouts for their packages and writes the file. Returns what is wrong with those that could not be read; their packages stay as they were.</summary>
    IReadOnlyList<string> Read(LevelFile file, IReadOnlyList<string>? added = null, IReadOnlyList<string>? dropEmpty = null, IReadOnlyList<string>? again = null)
    {
        // MSBuild reads these in a path, and would find no list or another one.
        if (new[] { ";", "@(" }.FirstOrDefault(file.Level.Contains) is { } sign)
            throw new ToolException($"MSBuild cannot use a list below a folder with '{sign}' in its name: {file.Level}");
        var read = DateTime.UtcNow;
        var projects = new List<SourceProject>();
        var notes = new List<string>();
        var problems = new List<string>();
        var sources = again ?? file.Sources;
        var scans = Scan(sources);
        if (again != null)
        {
            // A package that is gone here may be made by another checkout of the repository, which gave way until now.
            var lost = sources.Where((s, i) => scans[i].Problem == null && file.PackagesOf(s).Any(p => !scans[i].Projects.Any(f => f.PackageId.Equals(p.Id, StringComparison.OrdinalIgnoreCase))))
                .Select(Git.RepositoryName).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            var others = lost.Count == 0 ? [] : file.Sources.Where(s => !sources.Contains(s) && Directory.Exists(s) && Git.RepositoryName(s) is { } name && lost.Contains(name)).ToList();
            scans = [.. scans, .. Scan(others)];
            sources = [.. sources, .. others];
        }
        var keep = file.Sources.Where(s => !sources.Contains(s)).ToList();
        var twice = new List<(string Source, string First)>();
        foreach (var (source, scan) in sources.Zip(scans).OrderBy(s => file.Sources.ToList().IndexOf(s.First)).ToList())
        {
            if (!Path.Exists(source))
            {
                notes.Add($"{source} does not exist any more; its packages are dropped. da-monorepo remove takes it out");
                continue;
            }
            var (found, said, problem) = scan;
            if (found.Count == 0 && problem is null or NoProjectException && dropEmpty?.Any(d => Paths.Same(d, source)) == true)
            {
                file.RemoveSource(source);
                continue;
            }
            if (problem != null)
            {
                if (problem is not UnreadException && added?.Any(a => Paths.Same(a, source)) == true) throw problem;
                // One that was listed before must not stand in the way of the others.
                if (problem is NoProjectException) notes.Add($"{problem.Message}; its packages are dropped. da-monorepo sync reads it again");
                else
                {
                    var has = problem is not UnreadException && file.PackagesOf(source).Count > 0;
                    if (has) keep.Add(source);
                    problems.Add($"{Path.GetFileName(source)} cannot be read now, {(has ? "so its packages stay listed as they were" : "so it gives no package; da-monorepo sync reads it again")}. {problem.Message}");
                }
                continue;
            }
            notes.AddRange(said);
            if (found.Count == 0) notes.Add($"{Paths.Relative(file.Level, source)} makes no package: no project there is packable");
            foreach (var project in found)
                if (projects.FirstOrDefault(p => p.PackageId.Equals(project.PackageId, StringComparison.OrdinalIgnoreCase)) is not { } first) projects.Add(project);
                else if (dropEmpty == null) notes.Add($"{project.Path} is left out: {first.Path} makes {project.PackageId} too");
                else twice.Add((source, file.Sources.Where(s => Paths.Contains(s, first.Path)).MaxBy(s => s.Length)!));
        }
        file.SetPackages(projects, keep, read);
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
            foreach (var pair in twice.GroupBy(t => t))
                notes.Add($"{Paths.Relative(file.Level, pair.Key.Source)} is left out for {(pair.Count() == 1 ? "a package" : $"{pair.Count()} packages")}: {Paths.Relative(file.Level, pair.Key.First)} is listed before it and makes the same. da-monorepo remove {Paths.Relative(file.Level, pair.Key.First)} takes the other one");
            var kept = projects.Where(p => p.Keep != null).GroupBy(p => p.Source).Select(g => $"{g.Key} {g.Count()}").ToList();
            if (kept.Count > 0) notes.Add($"stay packages, because a project cannot bring everything they have: {string.Join(", ", kept)}. da-monorepo status says why for each");
        }
        else foreach (var p in projects.Where(p => p.Keep != null)) notes.Add($"{p.PackageId} stays a package: {p.Keep}. da-monorepo use {p.PackageId} takes the project all the same");
        var outside = global ? [] : file.Sources.Where(s => !Paths.Contains(file.Level, s)).ToList();
        if (outside.Count > 0)
            notes.Add($"outside this folder: {string.Join(", ", outside.Select(s => Paths.Relative(file.Level, s)))}. Their own references follow this list with da-monorepo dotnet and in the solution that da-monorepo slnx writes; for any other plain dotnet build, write the list above all of them: --at <common folder>");
        if (again == null && Status.Counting(file.Level).Any(f => f.Chosen != null) && MsBuild.PoolAt(file.Level) is var pool)
        {
            var off = projects.Where(p => p.Keep == null && !pool.Packages.Any(t => t.Id.Equals(p.PackageId, StringComparison.OrdinalIgnoreCase))).Select(p => p.Source).Distinct().ToList();
            if (off.Count > 0) notes.Add($"listed, but not from source now, because an only or a skip leaves them out: {string.Join(", ", off)}");
        }
        foreach (var note in problems.Concat(notes)) output.WriteLine($"Note: {note}");
        return problems;

        (IReadOnlyList<SourceProject> Projects, IReadOnlyList<string> Notes, ToolException? Problem)[] Scan(IReadOnlyList<string> some)
        {
            var scans = new (IReadOnlyList<SourceProject> Projects, IReadOnlyList<string> Notes, ToolException? Problem)[some.Count];
            // MSBuild uses the processors by itself; a few at a time only fill its pauses.
            Parallel.For(0, some.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                scans[i] = ([], [], null);
                if (!Path.Exists(some[i])) return;
                if (some.Count > 3 && !Console.IsErrorRedirected) Console.Error.WriteLine($"reading {Path.GetFileName(some[i])}");
                try
                {
                    var (found, said, unread) = SourceScan.Run(some[i]);
                    // Half a checkout would drop the packages of the other half.
                    var broken = unread.Where(u => file.PackagesOf(some[i]).Any(p => Paths.Same(p.Project, u))).ToList();
                    scans[i] = (found, said, broken.Count > 0 ? new ToolException(Why(broken)) : found.Count == 0 && unread.Count > 0 ? new UnreadException(Why(unread)) : null);

                    string Why(IReadOnlyList<string> projects) => string.Join("; ", said.Where(n => projects.Any(p => n.StartsWith(Paths.Relative(some[i], p), StringComparison.Ordinal))).DefaultIfEmpty($"MSBuild could not read {string.Join(", ", projects)}"));
                }
                catch (ToolException e) { scans[i] = ([], [], e); }
                // One checkout with something unforeseen must not stop the others.
                catch (Exception e) { scans[i] = ([], [], new ToolException($"{some[i]}: {e.Message}")); }
            });
            return scans;
        }
    }

    public int Skip(IReadOnlyList<string> names)
    {
        using var file = LevelFile.OpenToChange(FilePath);
        var pool = Listed(file);
        foreach (var name in names)
        {
            var (found, isSource) = Find(pool, name);
            file.Skip(found, isSource);
            output.WriteLine($"{name} stays a package under {file.Level}");
        }
        file.Save();
        return 0;
    }

    public int Only(IReadOnlyList<string> names)
    {
        using var file = names.Count > 0 ? LevelFile.OpenToChange(FilePath) : Existing();
        var pool = Listed(file);
        var chosen = names.Select(n => Find(pool, n)).Distinct().ToList();
        file.Only(chosen);
        file.Save();
        foreach (var old in MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current).Packages.Where(p => p.Keep.Length == 0).Select(p => Git.Root(Path.GetDirectoryName(p.Project)!)).OfType<string>().Distinct().Take(chosen.Count > 0 ? 20 : 0).Select(Old).OfType<string>())
            output.WriteLine($"Note: {old}");
        if (chosen.Count == 0)
        {
            var above = Status.Counting(file.Level).LastOrDefault(f => f.Chosen != null);
            output.WriteLine($"From source under {file.Level}: {(above == null ? "everything that is listed" : $"what the only in {above.Path} chooses")}");
            return 0;
        }
        output.WriteLine($"From source under {file.Level}: only {string.Join(", ", chosen.Select(c => c.Name))}");
        var taken = MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current).Packages;
        foreach (var (name, isSource) in chosen)
        {
            var of = taken.Where(p => (isSource ? p.Source : p.Id).Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            var skip = Status.Counting(file.Level).LastOrDefault(f => f.Skips(name));
            if (of.Count == 0) output.WriteLine($"Note: {name} stays a package: a skip{(skip == null ? "" : $" in {skip.Path}")} leaves it out");
            else if (of.All(p => p.Keep.Length > 0)) output.WriteLine($"Note: {name} stays a package: {of[0].Keep}. da-monorepo use {of[0].Id} takes the project all the same");
        }
        return 0;
    }

    /// <summary>Everything listed for a folder, also what is switched off there.</summary>
    IReadOnlyList<PoolPackage> Listed(LevelFile file) => MsBuild.PoolAt(Directory.Exists(file.Level) ? file.Level : current, true).Packages;

    /// <summary>A package by its id, or a source by its name, owner/name, or the last part of it.</summary>
    static (string Name, bool IsSource) Find(IReadOnlyList<PoolPackage> pool, string name) =>
        pool.FirstOrDefault(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } package ? (package.Id, false)
        : pool.Select(p => p.Source).FirstOrDefault(s => s.Length > 0 && s.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } whole ? (whole, true)
        : pool.Select(p => p.Source).Where(s => s.EndsWith('/' + name, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } found
            ? found.Count == 1 ? (found[0], true) : throw new ToolException($"'{name}' can be {string.Join(" or ", found)}; write it with its owner")
        : throw new ToolException($"no list has a package or a repository '{name}'. Repositories: {string.Join(", ", pool.Select(p => p.Source).Distinct())}");

    public int Unskip(IReadOnlyList<string> names)
    {
        using var file = Existing();
        foreach (var name in names)
            if (!file.Unskip(name)) throw new ToolException($"{file.Path} does not skip {name}");
        file.Save();
        output.WriteLine($"{string.Join(", ", names)}: no longer skipped");
        return 0;
    }

    public int Use(IReadOnlyList<string> names, bool use)
    {
        using var file = use ? LevelFile.OpenToChange(FilePath) : Existing();
        var pool = use ? Listed(file) : [];
        foreach (var name in names)
            if (!use) { if (!file.Unuse(name)) throw new ToolException($"{file.Path} does not use {name}"); }
            else if (pool.Any(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase))) file.Use(name);
            else throw new ToolException($"no list has a package '{name}' (see da-monorepo status)");
        file.Save();
        output.WriteLine(use ? $"{string.Join(", ", names)}: from source, without the build or content files of the package" : $"{string.Join(", ", names)}: back to the default");
        return 0;
    }

    public int Clear(bool clear)
    {
        using var file = clear ? LevelFile.OpenToChange(FilePath) : Existing();
        file.Clear = clear;
        file.Save();
        output.WriteLine(clear ? $"{file.Path} ignores the packages listed above it, the global ones too" : $"{file.Path} adds to the files above it");
        return 0;
    }

    public int Attach(string package, string project, bool attach)
    {
        using var file = attach ? LevelFile.OpenToChange(FilePath) : Existing();
        if (Path.GetExtension(project).ToLowerInvariant() is ".csproj" or ".fsproj" or ".vbproj") project = Path.GetFileNameWithoutExtension(project);
        if (attach && !Listed(file).Any(p => p.Id.Equals(package, StringComparison.OrdinalIgnoreCase)))
            throw new ToolException($"no list has a package '{package}' (see da-monorepo status)");
        if (attach) file.Attach(package, project);
        else if (!file.Detach(package, project)) throw new ToolException($"{file.Path} does not attach {package} to {project}");
        file.Save();
        output.WriteLine(attach ? $"{project} references the source of {package}" : $"{project} no longer references the source of {package}");
        return 0;
    }

    public int Enable(bool enable)
    {
        using var file = LevelFile.OpenToChange(FilePath);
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
        if (paths is [var solution] && File.Exists(solution))
        {
            Refresh(Path.GetDirectoryName(solution)!, output);
            (path, var added, var notes) = await IdeSolution.Write(solution, MsBuild.PoolAt(Path.GetDirectoryName(solution)!), all);
            output.WriteLine($"{path}: {added} source project{(added == 1 ? "" : "s")} added{(all ? ", with the whole solutions they are in" : "")}");
            foreach (var note in notes) output.WriteLine($"Note: {note}");
            NoList(Path.GetDirectoryName(solution)!);
        }
        else if (all && paths.Count > 0) throw new ToolException("slnx --all takes one solution file, or no name for every checkout of a folder");
        else
        {
            var level = Path.GetFullPath(at ?? ".", current);
            var (checkouts, off) = all ? Here(level) : (paths.Select(p => File.Exists(p) ? Path.GetDirectoryName(p)! : p).ToList(), []);
            if (checkouts.Count == 0) throw new ToolException($"{level} has no git checkout directly in it{(all ? " that is chosen" : "")}");
            (path, var notes) = await IdeSolution.Merge(level, checkouts);
            output.WriteLine($"{path}: {string.Join(", ", checkouts.Select(Path.GetFileName))}, each with its solution folders and tests");
            foreach (var note in notes) output.WriteLine($"Note: {note}");
            if (off.Count > 0) output.WriteLine($"Note: left out, as every package of them is by an only or a skip: {string.Join(", ", off.Select(Path.GetFileName))}. da-monorepo slnx <checkout>... takes the ones you name");
            NoList(level);
        }
        output.WriteLine("Open it to work with the source; the original solutions use the packages");
        if (Hook.State != "installed") output.WriteLine("Note: an IDE and a plain dotnet build switch it after da-monorepo install");
        return 0;

        void NoList(string folder)
        {
            if (Status.Files(folder).Count == 0) output.WriteLine($"Note: no list counts for {folder}, so everything stays a package. da-monorepo add <checkout> --at {folder} writes one");
        }

        // The checkouts of the folder with a .NET project, without those that an only or a skip leaves out as a whole. One that makes no package uses the others.
        static (List<string> Checkouts, List<string> Off) Here(string level)
        {
            var checkouts = Directory.GetDirectories(level).Where(d => Path.Exists(Path.Combine(d, ".git"))).Order(StringComparer.OrdinalIgnoreCase)
                .Where(d => IdeSolution.Solutions(d).Count > 0 || SourceScan.Find(d, true).Any()).ToList();
            if (Status.Files(level).Count == 0) return (checkouts, []);
            var taken = MsBuild.PoolAt(level).Packages;
            var off = MsBuild.PoolAt(level, true).Packages.Where(p => !taken.Any(t => t.Id.Equals(p.Id, StringComparison.OrdinalIgnoreCase))).ToList();
            var without = checkouts.Where(c => off.Any(p => Paths.Contains(c, p.Project)) && !taken.Any(p => Paths.Contains(c, p.Project))).ToList();
            return (checkouts.Except(without).ToList(), without);
        }
    }
}
