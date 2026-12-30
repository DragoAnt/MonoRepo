using System.Xml.Linq;

namespace DragoAnt.MonoRepo;

/// <summary>One .da-monorepo/Directory.MonoRepo.props, or the global one. The tool owns the labelled groups; everything else in the file is the reader's.</summary>
internal sealed class LevelFile
{
    public const string FileName = "Directory.MonoRepo.props";
    /// <summary>For everything local of a folder: the list, the second solution, packages. It hides itself from git.</summary>
    public const string LocalFolder = ".da-monorepo";
    const string Package = "DA_MonoRepoPackage";
    const string Switch = "DA_MonoRepoEnabled";
    static readonly string[] GroupOrder = ["Clear", "Sources", "Packages", "Use", "Only", "Skip", "Attach"];

    readonly XDocument _document;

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

    public static LevelFile Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        if (File.Exists(path))
        {
            try { return new LevelFile(path, XDocument.Load(path)); }
            catch (System.Xml.XmlException e) { throw new ToolException($"{path} is not valid XML: {e.Message}"); }
        }
        var root = new XElement("Project",
            new XComment(" Local, for this machine. Written by da-monorepo (https://github.com/DragoAnt/MonoRepo): it owns the labelled groups. "));
        // The engine refuses a higher Format: a file outlives the tool that wrote it.
        root.Add(new XElement("ItemGroup", new XAttribute("Label", "File"), new XElement("DA_MonoRepoRead", new XAttribute("Include", "$(MSBuildThisFileFullPath)"), new XAttribute("Format", "1"))));
        if (!Paths.Same(path, GlobalPath))
        {
            const string above = "_DA_MonoRepoAbove";
            root.Add(new XElement("PropertyGroup", new XAttribute("Label", "Above"),
                new XElement(above, $"$([MSBuild]::GetDirectoryNameOfFileAbove('$(MSBuildThisFileDirectory)../..', '{LocalFolder}/{FileName}'))"),
                new XElement(above, new XAttribute("Condition", $"'$({above})'!=''"), $"$([MSBuild]::NormalizePath('$({above})', '{LocalFolder}/{FileName}'))"),
                new XElement(above, new XAttribute("Condition", $"'$({above})'=='$(DA_MonoRepoGlobalFile)'"), "$(_DA_MonoRepoOverGlobal)")));
            root.Add(new XElement("Import", new XAttribute("Project", $"$({above})"), new XAttribute("Condition", $"'$({above})'!=''")));
        }
        return new LevelFile(path, new XDocument(root));
    }

    public void Save()
    {
        if (Paths.Same(Path, GlobalPath)) System.IO.Directory.CreateDirectory(Directory);
        else Git.HiddenFolder(Directory);
        foreach (var empty in Root.Elements("ItemGroup").Where(g => g.Attribute("Label") != null && !g.HasElements).ToList()) empty.Remove();
        // A > needs no escape in an attribute, and people read these lines.
        // Whole or not at all: every build below reads it.
        File.WriteAllText(Path + ".new", _document.ToString().Replace("-&gt;", "->") + Environment.NewLine);
        File.Move(Path + ".new", Path, true);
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

    public void SetPackages(IReadOnlyList<SourceProject> projects)
    {
        Existing("Packages")?.Remove();
        if (projects.Count == 0) return;
        var group = Group("Packages");
        // Another checkout of the same repository, listed above, gives way as a whole.
        foreach (var source in projects.Where(p => p.IsWholeCheckout).Select(p => p.Source).Distinct(StringComparer.OrdinalIgnoreCase))
            group.Add(new XElement(Package, new XAttribute("Remove", BySource(source))));
        group.Add(new XElement(Package, new XAttribute("Remove", string.Join(";", projects.Select(p => p.PackageId)))));
        foreach (var project in projects)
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
            group.Add(item);
        }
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
        const string chosen = "_DA_MonoRepoOnly", others = "_DA_MonoRepoNotChosen";
        var group = Group("Only");
        group.Add(new XElement(chosen, new XAttribute("Remove", $"@({chosen})")));
        foreach (var (name, isSource) in names) group.Add(new XElement(chosen, new XAttribute("Include", isSource ? BySource(name) : name)));
        group.Add(new XElement(others, new XAttribute("Remove", $"@({others})")),
            new XElement(others, new XAttribute("Include", $"@({Package})"), new XAttribute("Exclude", $"@({chosen})")),
            new XElement(Package, new XAttribute("Remove", $"@({others})")));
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
