using System.Text.Json;

namespace DragoAnt.MonoRepo;

/// <summary>Code is for programs and stays; Text is for people.</summary>
internal sealed record Problem(string Code, string Text);

internal sealed class Status(string current, TextWriter output)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static readonly string[] Variables = ["DA_MonoRepoEnabled", "DA_MonoRepoFile", "DA_MonoRepoGlobalFile", "AfterMicrosoftNETSdkTargets", "MSBuildUserExtensionsPath"];

    public int Show(string? target, bool json)
    {
        var path = Path.GetFullPath(target ?? ".", current);
        if (!Path.Exists(path)) throw new ToolException($"{path} does not exist");
        var project = File.Exists(path) ? path : null;
        var directory = project != null ? Path.GetDirectoryName(path)! : path;

        var files = Files(directory);
        var pool = MsBuild.PoolAt(directory);
        var off = MsBuild.PoolAt(directory, true).Packages.Where(p => !pool.Packages.Any(u => u.Id.Equals(p.Id, StringComparison.OrdinalIgnoreCase))).ToList();
        var problems = Problems(files).ToList();
        var swapped = project != null ? MsBuild.SwappedIn(project, current) : null;
        var plain = project != null ? MsBuild.SwappedIn(project, null) : null;
        var sdk = MsBuild.SdkVersion(directory);
        var variables = Variables.Where(v => Environment.GetEnvironmentVariable(v) is { Length: > 0 }).Select(v => $"{v}={Environment.GetEnvironmentVariable(v)}").ToList();
        var hook = Hook.State;
        if (hook == "outdated") problems.Add(new("install-outdated", $"the installed switch is of version {Hook.InstalledVersion}, this tool is {Program.Version}: run da-monorepo install"));
        else if (hook == "installed" && MsBuild.Check(directory) is { Loaded: false } check) problems.Add(new("install-not-loaded", $"the .NET SDK {check.Sdk} does not load the installed switch; da-monorepo dotnet works without it"));
        if (pool.Enabled && hook == "not installed") problems.Add(new("install-missing", "a file switches it on, but a plain dotnet build does not see it: run da-monorepo install"));

        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(new
            {
                Format = 1,
                Folder = directory,
                EnabledByFile = pool.Enabled,
                Install = hook,
                InstalledVersion = Hook.InstalledVersion,
                ToolVersion = Program.Version,
                Files = files.Select(f => f.Path),
                Packages = pool.Packages.Select(p => new { p.Id, p.Project, p.Source, Analyzer = p.Kind == "Analyzer", Keep = p.Keep.Length > 0 ? p.Keep : null, p.File }),
                Off = off.Select(p => new { p.Id, p.Source }),
                Project = project,
                Swapped = swapped?.Select(p => new { p.Id, p.Project }),
                SwappedByPlainDotnet = plain?.Select(p => new { p.Id, p.Project }),
                DotnetSdk = sdk,
                Environment = variables,
                Problems = problems,
            }, Json));
            return problems.Count > 0 ? 1 : 0;
        }

        output.WriteLine($"Folder   {directory}");
        output.WriteLine($"Switch   {(pool.Enabled ? "on, by a file" : "not set by a file; da-monorepo dotnet or -p:DA_MonoRepoEnabled=true turns it on")}");
        output.WriteLine($"Install  {hook}{(hook == "not installed" ? " (only plain dotnet commands and an IDE need it)" : $" {Hook.InstalledVersion}")}");
        output.WriteLine($".NET SDK {sdk}");
        if (swapped != null) Section($"{Path.GetFileName(project)} uses from source, built with da-monorepo dotnet in {current}", swapped.Select(p => (p.Id, p.Project)), "nothing");
        if (plain != null) Section($"{Path.GetFileName(project)} uses from source, built with plain dotnet or an IDE", plain.Select(p => (p.Id, p.Project)), "nothing");
        if (project == null)
        {
            Section("Files, the last one wins", files.Select(f => (f.Path, f.Clear ? "ignores the packages of the ones before it" : "")), "none; da-monorepo add <checkout> writes one");
            if (pool.Packages.Count == 0) Section("Packages", [], "none");
            foreach (var source in pool.Packages.GroupBy(p => p.Source))
                Section(source.Key.Length > 0 ? $"Packages of {source.Key}" : "Packages", source.Select(p => (p.Id, p.Keep.Length > 0 ? $"stays a package: {p.Keep}" : p.Project)), "");
            if (off.Count > 0) Section("Listed, but packages here (only, skip)", off.GroupBy(p => p.Source).Select(s => (s.Key.Length > 0 ? s.Key : "no source", s.Count() is 1 ? s.First().Id : $"{s.Count()} packages")), "");
        }
        if (variables.Count > 0) Section("Environment variables that count", variables.Select(v => (v, "")), "");
        if (problems.Count > 0) Section("Problems", problems.Select(p => (p.Text, "")), "");
        return problems.Count > 0 ? 1 : 0;
    }

    void Section(string title, IEnumerable<(string Name, string Text)> rows, string empty)
    {
        output.WriteLine();
        output.WriteLine(title);
        var all = rows.ToList();
        var width = all.Where(r => r.Text.Length > 0).Select(r => r.Name.Length).DefaultIfEmpty().Max();
        foreach (var (name, text) in all) output.WriteLine(text.Length > 0 ? $"  {name.PadRight(width)}  {text}" : $"  {name}");
        if (all.Count == 0) output.WriteLine($"  {empty}");
    }

    /// <summary>In the order they count: the global one, then from the top down.</summary>
    internal static List<LevelFile> Files(string directory)
    {
        var files = new List<LevelFile>();
        for (var at = LevelFile.Nearest(directory); at != null; at = files[0].ReadsAbove && Path.GetDirectoryName(files[0].Level) is { } parent ? LevelFile.Nearest(parent) : null)
            files.Insert(0, LevelFile.Open(at));
        if (File.Exists(LevelFile.GlobalPath)) files.Insert(0, LevelFile.Open(LevelFile.GlobalPath));
        return files;
    }

    /// <summary>The files that count for a folder: from the last one that ignores those before it.</summary>
    internal static List<LevelFile> Counting(string directory) => Files(directory) is var files && files.FindLastIndex(f => f.Clear) is > 0 and var clear ? files[clear..] : files;

    static IEnumerable<Problem> Problems(List<LevelFile> files)
    {
        foreach (var file in files)
        {
            foreach (var source in file.Sources.Where(s => !Path.Exists(s))) yield return new("source-missing", $"{file.Path} lists {source}, which does not exist");
            var gone = file.Packages.Where(p => !File.Exists(p.Project)).Select(p => p.Id).ToList();
            if (gone.Count > 0) yield return new("project-missing", $"{file.Path} names projects that do not exist ({string.Join(", ", gone)}), so the packages are used: run da-monorepo sync");
        }
    }
}
