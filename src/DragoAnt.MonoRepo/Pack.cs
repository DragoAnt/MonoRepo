using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Xml.Linq;

namespace DragoAnt.MonoRepo;

/// <summary>
/// The step from source to packages: packs the listed packages that some consumers use, lowest first, and builds and tests
/// the consumers against exactly these files. It chooses no version, pushes nothing and changes no file of a repository.
/// </summary>
internal sealed class Pack(string current, TextWriter output, IReadOnlyList<string> versions)
{
    /// <summary>What a source build gives an assembly; see DA_MonoRepoAssemblyVersion.</summary>
    static readonly Version FromSource = new(9999, 0, 0, 0);

    readonly List<(string Id, string Version, string File)> _made = [];
    readonly List<(string Id, string Version)> _published = [];
    /// <summary>For each package of the chain, the listed packages its project uses.</summary>
    readonly Dictionary<string, HashSet<string>> _needs = new(StringComparer.OrdinalIgnoreCase);
    string _folder = "", _cache = "", _fallback = "";

    public async Task<int> Run(IReadOnlyList<string> names, string? folder)
    {
        Commands.Refresh(current, output);
        var consumers = (names.Count > 0 ? names : ["."]).Select(n => Consumer(Path.GetFullPath(n, current))).ToList();
        var projects = new List<string>();
        foreach (var consumer in consumers) projects.AddRange(await IdeSolution.Projects(consumer));

        var pool = MsBuild.PoolAt(current).Packages;
        var chain = Chain(projects, pool);
        if (chain.Count == 0) throw new ToolException($"{string.Join(", ", consumers.Select(Path.GetFileName))} uses no package of a listed checkout (see da-monorepo status)");
        var given = versions.Select(Given).ToList();
        using var alone = Alone();
        Prepare(folder);

        foreach (var package in chain) Make(package, given.LastOrDefault(g => g.Of(package)).Version);
        if (_made.Count == 0)
        {
            Summary();
            output.WriteLine("Nothing to publish: every version exists already. Raise the version of what you changed");
            return 1;
        }

        var asked = Path.Combine(_cache, "versions.props");
        new XDocument(new XElement("Project", new XElement("ItemGroup", _made.Select(m =>
            new XElement("DA_MonoRepoNewVersion", new XAttribute("Include", m.Id), new XAttribute("Version", m.Version)))))).Save(asked);
        foreach (var consumer in consumers)
            if (await Prove(consumer, asked) is var (what, exit) && (exit != 0 || MsBuild.Stopped))
            {
                output.WriteLine(MsBuild.Stopped ? "da-monorepo: stopped, nothing is proved" : $"da-monorepo: {what} fails with the packages. Do not publish them");
                return 1;
            }
        var unproved = Unproved(projects, chain);
        if (unproved.Count > 0)
        {
            foreach (var (id, version) in unproved)
                output.WriteLine($"da-monorepo: {id} {version} was packed, and no consumer took it. {Bringers(id)}");
            return 1;
        }
        Summary();
        output.WriteLine($"Proved with these files: {string.Join(", ", consumers.Select(Path.GetFileName))}");
        return 0;

        // The published package asks for the version of before, whatever its checkout says now.
        string Bringers(string id) => _published.Where(p => _needs[p.Id].Contains(id)).Select(p => $"{p.Id} {p.Version}").ToList() is { Count: > 0 } bring
            ? $"{string.Join(", ", bring)} is published already and asks for an older one: raise its version" : "Name a consumer that references it as a package, not as a project";

        // A source by its name or the last part of it, or a package.
        (Func<PoolPackage, bool> Of, string? Version) Given(string text)
        {
            var parts = text.Split('=', 2);
            if (parts.Length < 2 || parts[1].Length == 0) throw new ToolException($"--version needs <checkout or package>=<version>, not '{text}'");
            bool Whole(PoolPackage p) => p.Source.Equals(parts[0], StringComparison.OrdinalIgnoreCase);
            // A package can have the name of its repository; then the version is for all of that repository.
            bool Of(PoolPackage p) => Whole(p) || p.Id.Equals(parts[0], StringComparison.OrdinalIgnoreCase) || !chain.Any(Whole) && p.Source.EndsWith('/' + parts[0], StringComparison.OrdinalIgnoreCase);
            return chain.Any(Of) ? (Of, parts[1]) : throw new ToolException($"--version: no package that is packed here is '{parts[0]}' or comes from it. There are: {string.Join(", ", chain.Select(p => p.Source).Distinct())}");
        }
    }

    /// <summary>
    /// The packed packages that nothing tested has used: neither the restore of a consumer took them, nor the build of a
    /// packed package that was used, as with a generator that stays private to it.
    /// </summary>
    List<(string Id, string Version)> Unproved(IReadOnlyList<string> projects, List<PoolPackage> chain)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var assets in MsBuild.References(projects, false, Environment(Path.Combine(_cache, "versions.props"))).Where(r => r.Kind == "Assets").Select(r => r.Name).Distinct().Where(File.Exists))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(assets));
            foreach (var library in json.RootElement.GetProperty("libraries").EnumerateObject().Where(l => l.Value.GetProperty("type").GetString() == "package")) taken.Add(library.Name);
        }
        var proved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The highest first: what a proved package was built with is proved too.
        foreach (var package in Enumerable.Reverse(chain))
        {
            var made = _made.FirstOrDefault(m => m.Id == package.Id);
            if (made.Id != null && (proved.Contains(package.Id) || taken.Contains($"{made.Id}/{made.Version}")))
                proved.UnionWith([package.Id, .. _needs[package.Id]]);
        }
        return _made.Where(m => !proved.Contains(m.Id)).Select(m => (m.Id, m.Version)).ToList();
    }

    static string Consumer(string path)
    {
        if (File.Exists(path)) return path;
        if (!Directory.Exists(path)) throw new ToolException($"{path} does not exist");
        // As dotnet does: the solution of the folder, else its project.
        foreach (var kind in new[] { new[] { ".slnx", ".sln" }, SourceScan.Extensions })
        {
            var found = Directory.GetFiles(path).Where(f => kind.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)).ToList();
            if (found.Count == 1) return found[0];
            if (found.Count > 1) throw new ToolException($"{path} has several: {string.Join(", ", found.Select(Path.GetFileName))}. Name one");
        }
        throw new ToolException($"{path} has no solution and no project");
    }

    /// <summary>The listed packages the projects use, directly or through each other; what a package needs stands before it.</summary>
    List<PoolPackage> Chain(IReadOnlyList<string> projects, IReadOnlyList<PoolPackage> pool)
    {
        var known = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        for (var next = projects.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); next.Count > 0;)
        {
            foreach (var project in next) known[project] = [];
            foreach (var (of, kind, name) in MsBuild.References(next))
                if (kind == "Project") known[of].Add(Path.GetFullPath(name));
                else if (kind == "Package" && pool.FirstOrDefault(p => p.Id.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } package) known[of].Add(package.Project);
            next = known.Values.SelectMany(r => r).Where(r => !known.ContainsKey(r) && File.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        var chain = new List<PoolPackage>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in projects) Visit(project);
        return chain;

        void Visit(string project)
        {
            if (!known.TryGetValue(project, out var references) || !seen.Add(project)) return;
            foreach (var reference in references) Visit(reference);
            if (pool.FirstOrDefault(p => Paths.Same(p.Project, project)) is not { } package) return;
            chain.Add(package);
            _needs[package.Id] = new(StringComparer.OrdinalIgnoreCase);
            var through = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { project };
            for (var next = new Queue<string>(references); next.TryDequeue(out var reference);)
                if (!through.Add(reference)) continue;
                else if (pool.FirstOrDefault(p => Paths.Same(p.Project, reference)) is { } needed) _needs[package.Id].Add(needed.Id);
                else if (known.TryGetValue(reference, out var further)) foreach (var each in further) next.Enqueue(each);
        }
    }

    /// <summary>Beside the list that names the checkouts.</summary>
    string Local => LevelFile.Nearest(current) is { } list ? Path.GetDirectoryName(list)! : Path.Combine(current, LevelFile.LocalFolder);

    /// <summary>Tells a pack that a tested program starts which lists are taken.</summary>
    const string Running = "DA_MonoRepoPackRuns";

    /// <summary>Two runs would delete each other's packages.</summary>
    FileStream Alone()
    {
        if (System.Environment.GetEnvironmentVariable(Running) is { Length: > 0 } outer && Paths.Same(outer, Local))
            throw new ToolException($"a pack of {Local} started this one, and would wait for itself");
        Git.HiddenFolder(Local);
        Files.DeleteLeftover(Path.Combine(Local, "pack.lock"));
        return Git.Hold(Path.Combine(Local, "packages"), TimeSpan.FromHours(1), () => Console.Error.WriteLine($"da-monorepo: another pack works in {Local}; waiting for it"));
    }

    void Prepare(string? folder)
    {
        var own = Path.Combine(Local, "packages");
        if (folder == null || Paths.Same(Path.GetFullPath(folder, current), own))
        {
            Directory.CreateDirectory(_folder = own);
            var last = Directory.GetFiles(own, "*.*nupkg");
            if (last.Length > 0) output.WriteLine($"Deleted from {own}, made by the last run: {string.Join(", ", last.Select(Path.GetFileName))}");
            foreach (var file in last) File.Delete(file);
        }
        else
        {
            // Nothing is ever deleted there: it is the user's.
            _folder = Path.GetFullPath(folder, current);
            if (Directory.Exists(_folder) && Directory.EnumerateFileSystemEntries(_folder).Any())
                throw new ToolException($"{_folder} is not empty. Name an empty or a new folder, so that what is pushed is what was tested");
            Directory.CreateDirectory(_folder);
        }

        // A new cache each time: NuGet never reads a version again that it has. A build server can hold a file of an old one.
        var caches = Path.Combine(own, "cache");
        if (Directory.Exists(caches))
            foreach (var before in Directory.GetDirectories(caches))
                try { Directory.Delete(before, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* the next run tries again */ }
        _cache = Path.Combine(caches, DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(_cache);
        _fallback = MsBuild.PackageCache(current) is { } users && Directory.Exists(users) ? users : "";
    }

    void Make(PoolPackage package, string? release)
    {
        var made = Path.Combine(_cache, "new", package.Id);
        var directory = Path.GetDirectoryName(package.Project)!;
        var (exit, said, error) = MsBuild.Capture(directory, ["pack", package.Project, "-c", "Release", $"-p:PackageOutputPath={SourceScan.Escape(made)}", "--nologo", "-tl:off", "-p:DA_MonoRepoEnabled=false", "-p:GeneratePackageOnBuild=false", .. release == null ? Array.Empty<string>() : [$"-p:Version={release}"]], Environment(null));
        if (exit != 0)
            throw new ToolException($"{package.Id} does not pack. It is built with the package versions it asks for: raise them if it needs something new.\n{(said + error).Trim()}");
        var file = Directory.GetFiles(made, "*.nupkg").Where(f => !f.EndsWith(".symbols.nupkg", StringComparison.OrdinalIgnoreCase)).ToList() is [var one] ? one
            : throw new ToolException($"{package.Project} did not make one package in {made}");
        var version = VersionOf(file);
        // The version of a developer's build, where the release tag gives the real one.
        if (version.StartsWith("9999.", StringComparison.Ordinal))
            throw new ToolException($"{package.Id} is packed as {version}, a version that is never published. Say which one you will release: --version {package.Source.Split('/')[^1]}=<version>");
        if (MsBuild.IsPublished(package.Id, version, current) is not { } published)
        {
            output.WriteLine($"Note: no answer from every package source whether {package.Id} {version} exists already");
            published = false;
        }
        if (published)
        {
            _published.Add((package.Id, version));
            output.WriteLine($"{package.Id} {version} is published already; the published one is used. If you changed it, raise its version");
            return;
        }
        Check(package.Id, file);
        // The user's cache would win over the new file.
        if (_fallback.Length > 0 && Directory.Exists(Path.Combine(_fallback, package.Id.ToLowerInvariant(), version.ToLowerInvariant()))) _fallback = "";
        foreach (var each in Directory.GetFiles(made)) File.Move(each, Path.Combine(_folder, Path.GetFileName(each)));
        _made.Add((package.Id, version, Path.Combine(_folder, Path.GetFileName(file))));
        output.WriteLine($"{package.Id} {version} packed");

        void Check(string id, string path)
        {
            using var zip = ZipFile.OpenRead(path);
            using var nuspec = zip.Entries.Single(e => !e.FullName.Contains('/') && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)).Open();
            foreach (var dependency in XDocument.Load(nuspec).Descendants().Where(e => e.Name.LocalName == "dependency"))
            {
                var asked = ((string?)dependency.Attribute("version") ?? "").Trim('[', '(', ']', ')').Split(',')[0].Trim();
                if (_made.FirstOrDefault(m => m.Id.Equals((string?)dependency.Attribute("id"), StringComparison.OrdinalIgnoreCase)) is { Id: { } needs, Version: var version } && !version.Equals(asked, StringComparison.OrdinalIgnoreCase))
                    throw new ToolException($"{id} asks for {needs} {asked}, and the checkout makes {version}. NuGet would take {asked}, without your change. Raise the version of {needs} in {Path.GetFileName(package.Project)} or its Directory.Packages.props");
            }
            foreach (var entry in zip.Entries.Where(e => e.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                if (AssemblyVersion(entry) == FromSource)
                    throw new ToolException($"{entry.FullName} in the package {id} is left over from a build with source projects. Run dotnet clean -c Release in {directory}, then pack again");
        }
    }

    static string VersionOf(string package)
    {
        using var zip = ZipFile.OpenRead(package);
        using var nuspec = zip.Entries.Single(e => !e.FullName.Contains('/') && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)).Open();
        return XDocument.Load(nuspec).Descendants().First(e => e.Name.LocalName == "version").Value.Split('+')[0];
    }

    static Version? AssemblyVersion(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        try
        {
            using var file = new PEReader(copy);
            return file.HasMetadata && file.GetMetadataReader() is { IsAssembly: true } reader ? reader.GetAssemblyDefinition().Version : null;
        }
        catch (BadImageFormatException) { return null; }
    }

    async Task<(string What, int Exit)> Prove(string consumer, string versions)
    {
        var name = Path.GetFileName(consumer);
        var directory = Path.GetDirectoryName(consumer)!;
        var environment = Environment(versions);
        output.WriteLine($"Building {name} with the packages");
        output.Flush();
        if (MsBuild.Pass(directory, ["build", consumer, "--nologo", "-v:quiet", "-tl:off", "-p:DA_MonoRepoEnabled=false"], environment) is var built and not 0) return ($"the build of {name}", built);
        var projects = await IdeSolution.Projects(consumer);
        if (!MsBuild.References(projects, false, environment).Any(r => r.Kind == "Test"))
        {
            output.WriteLine($"{name} has no test project; it was only built");
            return (name, 0);
        }
        // Only options that dotnet test knows: the testing platform hands the others to the test program.
        string[] target = MsBuild.UsesTestingPlatform(directory) ? [SourceScan.Extensions.Contains(Path.GetExtension(consumer), StringComparer.OrdinalIgnoreCase) ? "--project" : "--solution", consumer] : [consumer];
        return ($"a test of {name}", MsBuild.Pass(directory, ["test", .. target, "--no-build", "-p:DA_MonoRepoEnabled=false"], environment));
    }

    void Summary()
    {
        output.WriteLine();
        if (_made.Count > 0) output.WriteLine($"Push in this order, from {_folder}");
        foreach (var (_, _, file) in _made) output.WriteLine($"  {Path.GetFileName(file)}");
        if (_published.Count > 0) output.WriteLine($"Published already: {string.Join(", ", _published.Select(p => $"{p.Id} {p.Version}"))}");
        if (_made.Count > 0) output.WriteLine($"Then ask for them in the consumers: {string.Join(", ", _made.Select(m => $"{m.Id} {m.Version}"))}");
    }

    (string Name, string? Value)[] Environment(string? versions) =>
    [
        .. MsBuild.Load(MsBuild.PackedEngine), MsBuild.WithoutServer, (Running, Local),
        ("DA_MonoRepoPacked", MsBuild.Escape(_folder)), ("DA_MonoRepoPackedCache", MsBuild.Escape(_cache)), ("DA_MonoRepoPackedFallback", MsBuild.Escape(_fallback)), ("DA_MonoRepoPackedVersions", MsBuild.Escape(versions)),
    ];
}
