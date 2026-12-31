using System.Xml.Linq;

namespace DragoAnt.MonoRepo;

/// <summary>One .da-monorepo/Directory.MonoRepo.props, or the global one. The tool owns the labelled groups; everything else in the file is the reader's.</summary>
internal sealed class LevelFile : IDisposable
{
    public const string FileName = "Directory.MonoRepo.props";
    /// <summary>For everything local of a folder: the list, the second solution, packages. It hides itself from git.</summary>
    public const string LocalFolder = ".da-monorepo";
    const string Package = "DA_MonoRepoPackage";
    const string Switch = "DA_MonoRepoEnabled";
    const string Off = "Off";
    static readonly string[] GroupOrder = ["Clear", "Sources", "Packages", "Use", "Only", "Skip", "Attach"];

    readonly XDocument _document;
    FileStream? _lock;

    LevelFile(string path, XDocument document) => (Path, _document) = (path, document);

    public string Path { get; }
    public string Directory => System.IO.Path.GetDirectoryName(Path)!;
    /// <summary>The folder whose projects the file serves.</summary>
    public string Level => Paths.Same(Path, GlobalPath) ? Directory : System.IO.Path.GetDirectoryName(Directory)!;
    XElement Root => _document.Root!;

    public static string GlobalPath =>
        Environment.GetEnvironmentVariable("DA_MonoRepoGlobalFile") is { Length: > 0 } path
            ? System.IO.Path.GetFullPath(path)
            : Of(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify));

    /// <summary>The file nearest to a folder, looking up as nuget.config does.</summary>
    public static string? Nearest(string directory)
    {
        for (var at = new DirectoryInfo(directory); at != null; at = at.Parent)
            // A folder below the global list, as the one for temporary files: that list is read anyway.
            if (File.Exists(Of(at.FullName)) && !Paths.Same(Of(at.FullName), GlobalPath)) return Of(at.FullName);
        return null;
    }

    /// <summary>Where the file of a folder is.</summary>
    public static string Of(string level) => System.IO.Path.Combine(level, LocalFolder, FileName);

    /// <summary>Opens a file to write it again. Until it is disposed, another da-monorepo that wants to change it waits.</summary>
    public static LevelFile OpenToChange(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        // Beside the list: whoever can change that one can lock it, whatever its folder for temporary files is.
        var directory = System.IO.Path.GetDirectoryName(path)!;
        void Waiting() => Console.Error.WriteLine($"da-monorepo: another one changes {path}; waiting for it");
        // DA_MonoRepoGlobalFile can name a file in a folder of the user, which is not ours to hide or to clean.
        var held = IsLocal(directory) ? Git.Hold(directory, TimeSpan.FromMinutes(10), Waiting) : Files.Retry(() =>
            {
                System.IO.Directory.CreateDirectory(directory);
                return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            },
            TimeSpan.FromMinutes(10), Waiting);
        try
        {
            if (IsLocal(directory)) Files.DeleteLeftover(System.IO.Path.Combine(directory, "lock"));
            var file = Open(path);
            file._lock = held;
            return file;
        }
        catch
        {
            Release(held);
            throw;
        }
    }

    public void Dispose()
    {
        if (_lock != null) Release(_lock);
    }

    static bool IsLocal(string directory) => System.IO.Path.GetFileName(directory).Equals(LocalFolder, StringComparison.OrdinalIgnoreCase);

    /// <summary>A command that failed before it wrote a list leaves no folder behind.</summary>
    static void Release(FileStream held)
    {
        using var last = held;
        var directory = System.IO.Path.GetDirectoryName(held.Name)!;
        try
        {
            if (!IsLocal(directory) || System.IO.Directory.EnumerateFileSystemEntries(directory).Any(f => System.IO.Path.GetFileName(f) != ".gitignore")) return;
            // Windows deletes no file that is held. Elsewhere it goes first, so that who gets it next sees that it is gone.
            if (OperatingSystem.IsWindows()) held.Dispose();
            File.Delete(held.Name);
            System.IO.Directory.Delete(directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* another command has it by now */ }
    }

    public static LevelFile Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        if (File.Exists(path))
        {
            try
            {
                var known = new LevelFile(path, Files.Retry(() => XDocument.Load(path), TimeSpan.FromSeconds(5)));
                // To write it again would lose what this version does not know.
                if (known.Root.Descendants("DA_MonoRepoRead").Select(e => (string?)e.Attribute("Format")).FirstOrDefault(f => f is not (null or "" or "1")) is { } format)
                    throw new ToolException($"DAMR005: {path} was written by a newer da-monorepo (format {format}). Update this one: dotnet tool update --global DragoAnt.MonoRepo");
                return known;
            }
            catch (System.Xml.XmlException e) { throw new ToolException($"{path} is not valid XML: {e.Message}"); }
        }
        var root = new XElement("Project",
            new XComment(" Local, for this machine. Written by da-monorepo (https://github.com/DragoAnt/MonoRepo): it owns the labelled groups. "));
        // The engine refuses a higher Format: a file outlives the tool that wrote it.
        root.Add(new XElement("ItemGroup", new XAttribute("Label", "File"), new XElement("DA_MonoRepoRead", new XAttribute("Include", "$(MSBuildThisFileFullPath)"), new XAttribute("Format", "1"))));
        if (!Paths.Same(path, GlobalPath))
        {
            root.Add(AboveGroup());
            const string above = "_DA_MonoRepoAbove";
            root.Add(new XElement("Import", new XAttribute("Project", $"$({above})"), new XAttribute("Condition", $"'$({above})'!=''")));
        }
        return new LevelFile(path, new XDocument(root));
    }

    /// <summary>How the file finds the one above it.</summary>
    static XElement AboveGroup()
    {
        const string above = "_DA_MonoRepoAbove";
        return new XElement("PropertyGroup", new XAttribute("Label", "Above"),
            new XElement(above, $"$([MSBuild]::GetDirectoryNameOfFileAbove('$(MSBuildThisFileDirectory)../..', '{LocalFolder}/{FileName}'))"),
            new XElement(above, new XAttribute("Condition", $"'$({above})'!=''"), $"$([MSBuild]::NormalizePath('$({above})', '{LocalFolder}/{FileName}'))"),
            new XElement(above, new XAttribute("Condition", $"'$({above})'=='$(DA_MonoRepoGlobalFile)'"), "$(_DA_MonoRepoOverGlobal)"),
            // In the root of a drive the search ends where it began.
            new XElement(above, new XAttribute("Condition", $"'$({above})'=='$(MSBuildThisFileFullPath)'"), ""));
    }

    public void Save()
    {
        if (Paths.Same(Path, GlobalPath)) System.IO.Directory.CreateDirectory(Directory);
        else Git.HiddenFolder(Directory);
        // Written again each time, so that a list of today follows a later version.
        Root.Elements("PropertyGroup").FirstOrDefault(g => (string?)g.Attribute("Label") == "Above")?.ReplaceWith(AboveGroup());
        foreach (var empty in Root.Elements("ItemGroup").Where(g => g.Attribute("Label") != null && !g.HasElements).ToList()) empty.Remove();
        // A > needs no escape in an attribute, and people read these lines.
        // Whole or not at all: every build below reads it.
        var fresh = $"{Path}.{Environment.ProcessId}.new";
        try
        {
            File.WriteAllText(fresh, _document.ToString().Replace("-&gt;", "->") + Environment.NewLine);
            // Windows refuses it while a build reads the old one.
            Files.Retry(() => { File.Move(fresh, Path, true); return true; }, TimeSpan.FromSeconds(10), denied: OperatingSystem.IsWindows());
        }
        finally { File.Delete(fresh); }
    }

    XElement Group(string label)
    {
        if (Existing(label) is { } found) return found;
        var group = new XElement("ItemGroup", new XAttribute("Label", label));
        // So that the tool can ask for everything that is listed.
        if (label is "Only" or "Skip") group.Add(new XAttribute("Condition", $"'$({MsBuild.ListAll})'!='true'"));
        // The order counts: Clear drops what came from above, Packages adds, Skip removes again.
        var before = GroupOrder.TakeWhile(l => l != label).Reverse().Select(Existing).FirstOrDefault(g => g != null);
        var after = GroupOrder.SkipWhile(l => l != label).Skip(1).Select(Existing).FirstOrDefault(g => g != null);
        if (before != null) before.AddAfterSelf(group);
        else if (after != null) after.AddBeforeSelf(group);
        else Root.Add(group);
        return group;
    }

    XElement? Existing(string label) => Root.Elements("ItemGroup").FirstOrDefault(g => (string?)g.Attribute("Label") == label);

    public bool? Enabled
    {
        set
        {
            Root.Elements("PropertyGroup").Elements(Switch).Remove();
            Root.Elements("PropertyGroup").Where(g => !g.HasElements).Remove();
            if (value == null) return;
            var group = new XElement("PropertyGroup", new XElement(Switch, value.Value ? "true" : "false"));
            if (Root.Elements("Import").FirstOrDefault() is { } import) import.AddAfterSelf(group);
            else Root.AddFirst(group);
        }
    }

    public bool Clear
    {
        get => Existing("Clear") != null;
        set
        {
            Existing("Clear")?.Remove();
            if (value)
                Group("Clear").Add(new XElement(Package, new XAttribute("Remove", $"@({Package})")), new XElement("DA_MonoRepoAttach", new XAttribute("Remove", "@(DA_MonoRepoAttach)")));
        }
    }

    /// <summary>The checkouts this file lists, as full paths.</summary>
    public IReadOnlyList<string> Sources =>
        Existing("Sources")?.Elements().Where(e => e.Attribute("Include") != null).Select(e => System.IO.Path.GetFullPath((string)e.Attribute("Include")!, Directory)).ToList() ?? [];

    public void AddSource(string path)
    {
        if (!Sources.Any(s => Paths.Same(s, path)))
            Group("Sources").Add(new XElement("DA_MonoRepoSource", new XAttribute("Include", Paths.Relative(Directory, path))));
    }

    public bool RemoveSource(string path)
    {
        var found = Existing("Sources")?.Elements().Where(e => e.Attribute("Include") != null && Paths.Same(System.IO.Path.GetFullPath((string)e.Attribute("Include")!, Directory), path)).ToList() ?? [];
        found.Remove();
        return found.Count > 0;
    }

    /// <summary>
    /// What was read from a checkout, as it was then: see <see cref="Changed"/>. Every project of the solution counts, also one that makes no package now.
    /// A file that changed after <paramref name="read"/> began gets a stamp that never fits, so it is read again.
    /// </summary>
    static string Stamp(string source, IEnumerable<string> projects, DateTime? read = null)
    {
        var root = File.Exists(source) ? System.IO.Path.GetDirectoryName(source)! : source;
        var solutions = File.Exists(source) ? [] : IdeSolution.Solutions(root);
        var files = solutions.Append(source).Where(File.Exists).Concat(projects).Concat(new[] { "Directory.Build.props", "Directory.Build.targets" }.Select(f => System.IO.Path.Combine(root, f)));
        // Without a solution only the folders tell about a new project; to walk through all of them takes seconds in a large checkout.
        if (!File.Exists(source)) files = files.Concat(solutions.Count == 0 ? SourceScan.Find(root, true) : solutions.SelectMany(InSolution));
        var text = string.Join('\n', files.Distinct().Order(StringComparer.Ordinal).Select(f => $"{Paths.Relative(root, f)} {(File.Exists(f) ? File.GetLastWriteTimeUtc(f) is var at && at >= read && at <= DateTime.UtcNow ? -1 : at.Ticks : 0)}"));
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16];

        static IReadOnlyList<string> InSolution(string solution)
        {
            try { return IdeSolution.Projects(solution).GetAwaiter().GetResult(); }
            // Half written, or of another tool.
            catch (Exception e) when (e is ToolException or IOException or UnauthorizedAccessException) { return []; }
        }
    }

    static string SourceOf(XElement package) => Uri.UnescapeDataString((string?)package.Attribute("Source") ?? "");

    IEnumerable<(XElement Element, string Path)> Listed =>
        Existing("Packages")?.Elements().Where(e => e.Attribute("Include") != null && e.Attribute("Path") != null)
            .Select(e => (e, System.IO.Path.GetFullPath(Uri.UnescapeDataString(((string)e.Attribute("Path")!).Replace("$(MSBuildThisFileDirectory)", "")), Directory))) ?? [];

    /// <summary>The listed checkout a project belongs to; of two inside each other, the inner one.</summary>
    string? Owner(string project) => Sources.Where(s => Paths.Contains(s, project)).MaxBy(s => s.Length);

    bool IsFrom(string source, string project) => Owner(project) is { } owner && Paths.Same(owner, source);

    /// <summary>The packages listed from one checkout, with the project of each.</summary>
    public IReadOnlyList<(string Id, string Project)> PackagesOf(string source) => Packages.Where(p => IsFrom(source, p.Project)).ToList();

    /// <summary>The checkouts whose solution or projects changed after they were read. A checkout that is switched off by <paramref name="chosen"/> does not count.</summary>
    public IReadOnlyList<string> Changed(IReadOnlySet<string>? chosen) =>
        (Existing("Sources")?.Elements().Where(e => e.Attribute("Include") != null) ?? []).Select(e => (Path: System.IO.Path.GetFullPath((string)e.Attribute("Include")!, Directory), Stamp: (string?)e.Attribute("Stamp")))
            .Where(s => System.IO.Path.Exists(s.Path)).ToList()
            .Select(s => (s.Path, s.Stamp, Items: Listed.Where(l => IsFrom(s.Path, l.Path)).ToList()))
            .Where(s => chosen == null || s.Items.Count == 0 || s.Items.Any(i => chosen.Contains((string)i.Element.Attribute("Include")!) || chosen.Contains(BySource(SourceOf(i.Element)))))
            .Where(s => s.Stamp != Stamp(s.Path, s.Items.Select(i => i.Path)))
            .Select(s => s.Path).ToList();

    /// <summary>What only names in this file, as it is written there; null: no choice.</summary>
    public IReadOnlySet<string>? Chosen =>
        Existing("Only")?.Elements().Where(e => (string?)e.Attribute(Off) == "").Select(e => (string?)e.Attribute("Update")).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Writes the packages again. Those of the checkouts in <paramref name="keep"/> stay as they are. Of two with one id the checkout that is listed first gives it. <paramref name="read"/>: when reading began.</summary>
    public void SetPackages(IReadOnlyList<SourceProject> projects, IReadOnlyList<string>? keep = null, DateTime? read = null)
    {
        bool Stays(string source) => keep?.Any(k => Paths.Same(k, source)) == true;
        var old = Listed.Select(l => (l.Element, Owner: Owner(l.Path))).Where(l => l.Owner != null && Stays(l.Owner)).ToList();
        var wholeKept = Existing("Packages")?.Elements().Select(e => (string?)e.Attribute("Remove")).OfType<string>().Where(r => old.Any(k => r == BySource(SourceOf(k.Element)))).ToList() ?? [];
        var items = Sources.SelectMany(s => Stays(s) ? old.Where(o => Paths.Same(o.Owner!, s)).Select(o => o.Element) : projects.Where(p => IsFrom(s, p.Path)).Select(Item))
            .DistinctBy(e => (string)e.Attribute("Include")!, StringComparer.OrdinalIgnoreCase).ToList();
        Existing("Packages")?.Remove();
        if (items.Count > 0)
        {
            var group = Group("Packages");
            // Another checkout of the same repository, listed above, gives way as a whole.
            foreach (var remove in projects.Where(p => p.IsWholeCheckout).Select(p => BySource(p.Source)).Concat(wholeKept).Distinct(StringComparer.OrdinalIgnoreCase))
                group.Add(new XElement(Package, new XAttribute("Remove", remove)));
            group.Add(new XElement(Package, new XAttribute("Remove", string.Join(";", items.Select(i => (string)i.Attribute("Include")!)))));
            group.Add(items);
        }
        foreach (var source in Existing("Sources")?.Elements().Where(e => e.Attribute("Include") != null) ?? [])
        {
            var path = System.IO.Path.GetFullPath((string)source.Attribute("Include")!, Directory);
            // One that comes back is read again.
            if (!System.IO.Path.Exists(path)) source.SetAttributeValue("Stamp", null);
            else if (!Stays(path)) source.SetAttributeValue("Stamp", Stamp(path, PackagesOf(path).Select(p => p.Project), read));
        }
    }

    XElement Item(SourceProject project)
    {
        var relative = Paths.Relative(Directory, project.Path);
        var path = Escape(relative);
        if (!System.IO.Path.IsPathRooted(relative)) path = "$(MSBuildThisFileDirectory)" + path;
        var item = new XElement(Package, new XAttribute("Include", project.PackageId), new XAttribute("Path", path), new XAttribute("Source", Escape(project.Source)));
        if (project.IsAnalyzer || project.HasAnalyzers) item.Add(new XAttribute("Kind", project.IsAnalyzer ? "Analyzer" : "WithAnalyzer"));
        if (project.HasBuildFiles) item.Add(new XAttribute("Brings", "Build"));
        // One attribute per family, because MSBuild compares one pair of frameworks at a time.
        foreach (var framework in project.Frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries))
            item.Add(new XAttribute(framework.StartsWith("netstandard", StringComparison.Ordinal) ? "Standard" : framework.Contains('.') ? "Core" : "Framework", framework));
        if (project.Keep != null) item.Add(new XAttribute("Keep", project.Keep));
        item.Add(new XAttribute("Condition", $"Exists('{path}')"));
        return item;
    }

    /// <summary>The package ids this file lists, with the project each one points at.</summary>
    public IReadOnlyList<(string Id, string Project)> Packages =>
        Existing("Packages")?.Elements().Where(e => e.Attribute("Include") != null && e.Attribute("Path") != null)
            .Select(e => ((string)e.Attribute("Include")!, System.IO.Path.GetFullPath(Uri.UnescapeDataString(((string)e.Attribute("Path")!).Replace("$(MSBuildThisFileDirectory)", "")), Directory))).ToList() ?? [];

    static string BySource(string source) => $"@({Package}->WithMetadataValue('Source','{Escape(source)}'))";

    /// <summary>MSBuild reads these characters in a value; a folder can have them in its name.</summary>
    static string Escape(string value) =>
        value.Replace("%", "%25").Replace("'", "%27").Replace(";", "%3B").Replace("$", "%24").Replace("@", "%40").Replace("(", "%28").Replace(")", "%29");

    /// <summary>False: a file written by hand that ends the chain.</summary>
    public bool ReadsAbove => Root.Elements("Import").Any() || Paths.Same(Path, GlobalPath);

    /// <summary>Of everything listed here and above, only these count; none: all of it.</summary>
    public void Only(IReadOnlyList<(string Name, bool IsSource)> names)
    {
        Existing("Only")?.Remove();
        if (names.Count == 0) return;
        var group = Group("Only");
        // Marked, not removed: a list below this one can choose again.
        group.Add(new XElement(Package, new XAttribute("Update", $"@({Package})"), new XAttribute(Off, "true")));
        foreach (var (name, isSource) in names) group.Add(new XElement(Package, new XAttribute("Update", isSource ? BySource(name) : name), new XAttribute(Off, "")));
    }

    public IReadOnlyList<string> Skipped => Existing("Skip")?.Elements().Select(e => (string?)e.Attribute("Remove")).OfType<string>().ToList() ?? [];

    public void Skip(string name, bool isSource)
    {
        var remove = isSource ? BySource(name) : name;
        if (!Skipped.Contains(remove, StringComparer.OrdinalIgnoreCase)) Group("Skip").Add(new XElement(Package, new XAttribute("Remove", remove)));
    }

    public bool Skips(string name) => Skipped.Any(r => IsSkipOf(r, name));

    static bool IsSkipOf(string remove, string name) =>
        remove.Equals(name, StringComparison.OrdinalIgnoreCase) || remove.Equals(BySource(name), StringComparison.OrdinalIgnoreCase)
        || remove.StartsWith("@(", StringComparison.Ordinal) && remove.EndsWith($"/{Escape(name)}'))", StringComparison.OrdinalIgnoreCase);

    public bool Unskip(string name)
    {
        var found = Existing("Skip")?.Elements().Where(e => (string?)e.Attribute("Remove") is { } r && IsSkipOf(r, name)).ToList() ?? [];
        // A whole name wins over the ending of another one.
        if (found.Where(e => (string?)e.Attribute("Remove") is { } r && (r.Equals(name, StringComparison.OrdinalIgnoreCase) || r.Equals(BySource(name), StringComparison.OrdinalIgnoreCase))).ToList() is { Count: > 0 } whole) found = whole;
        found.Remove();
        return found.Count > 0;
    }

    /// <summary>Takes a package from source although it was kept: what it brings besides its assembly is missing then.</summary>
    public void Use(string id)
    {
        Unuse(id);
        Group("Use").Add(new XElement(Package, new XAttribute("Update", id), new XAttribute("Keep", "")));
    }

    public bool Unuse(string id)
    {
        var found = Existing("Use")?.Elements().Where(e => string.Equals((string?)e.Attribute("Update"), id, StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
        found.Remove();
        return found.Count > 0;
    }

    public void Attach(string id, string project)
    {
        Detach(id, project);
        Group("Attach").Add(new XElement("DA_MonoRepoAttach", new XAttribute("Include", id), new XAttribute("To", project)));
    }

    public bool Detach(string id, string project)
    {
        var found = Existing("Attach")?.Elements().Where(e => Is(e, "Include", id) && Is(e, "To", project)).ToList() ?? [];
        found.Remove();
        return found.Count > 0;

        static bool Is(XElement e, string name, string value) => string.Equals((string?)e.Attribute(name), value, StringComparison.OrdinalIgnoreCase);
    }
}
