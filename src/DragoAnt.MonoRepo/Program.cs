namespace DragoAnt.MonoRepo;

internal static class Program
{
    const string Usage = """
usage: da-monorepo add | remove <checkout>... [--at <dir> | --global]
       da-monorepo add --all [<dir>] [--clear] [--at <dir> | --global]
       da-monorepo sync [--at <dir> | --global]
       da-monorepo skip | unskip <package or repository>...
                                  [--at <dir> | --global]
       da-monorepo only <package or repository>... [--at <dir> | --global]
       da-monorepo only --undo [--at <dir> | --global]
       da-monorepo use | unuse <package>... [--at <dir> | --global]
       da-monorepo attach | detach <package> --to <project>
                                  [--at <dir> | --global]
       da-monorepo clear [--undo] [--at <dir>]
       da-monorepo enable | disable [--at <dir> | --global]
       da-monorepo status [<dir or project>] [--json]
       da-monorepo dotnet <arguments of dotnet>...
       da-monorepo pack [<consumer>...] [-o <dir>]
                        [--version <checkout or package>=<version>]...
       da-monorepo install | uninstall
       da-monorepo slnx <solution> [--all]
       da-monorepo slnx <checkout>... | --all [--at <dir>]
       da-monorepo skill
       da-monorepo --version

Builds .NET repositories against each other's source: the packages that listed
checkouts make become project references, during the build only. No repository
changes.

Example, with the repositories side by side:
  da-monorepo add Core Lib --at .    in the folder above them, once
  da-monorepo dotnet build           in the repository that uses them
  da-monorepo only Core --at .       above again: this task needs only Core

Which packages:
  add      lists the packages of a checkout, or of one project file. --all
           takes every git checkout that is directly in a folder; default:
           the one of the list. With --clear nothing listed above counts:
           a task folder that sees only its own worktrees.
  remove   takes a checkout out again.
  sync     reads the listed checkouts again. da-monorepo dotnet does it itself
           for one whose solution or projects changed.
  skip     keeps a package, or every package of a repository, as a package here.
  only     of everything listed, takes only these from source, until the next
           only. --undo takes all again. For one task after the other.
  use      takes a package from source although it brings native or content
           files; that part is missing then.
  attach   gives a project the source of a package that only another package
           brings.
  clear    ignores the packages listed above this folder, the global ones too.
           --undo reads them again. The switch itself is not changed.

Build:
  dotnet   runs dotnet with the switch on. Projects of other checkouts follow
           the file of the current folder. Needs no install.
  install  puts the switch into MSBuild's per-user folder. Then plain dotnet
           commands and IDEs know -p:DA_MonoRepoEnabled=true. Run it again after
           an update of the tool.
  enable   writes the switch into the list, so nobody has to pass it (needs
           install). disable writes it off. da-monorepo dotnet ignores both.

Publish:
  pack     packs the listed packages that a consumer uses, lowest first, then
           builds and tests the consumer with exactly these files, and prints
           the order to push them in. A consumer is a solution or a project;
           default: the one of this folder. It raises no version and pushes
           nothing. -o names the folder; default: .da-monorepo/packages.
           --version says what a checkout will be released as, where a tag
           decides that.

See:
  status   shows what is listed, by which file, and what is wrong. With a
           project: what that project uses.
  slnx     for an IDE: writes .da-monorepo/<name>.da-monorepo.slnx, the solution
           plus the source projects it needs, or with --all the whole solutions
           these are in, with folders and tests. With install, that one is built
           from source, and the original one from packages. With checkouts, or
           --all without a solution: one for all checkouts of the folder, each
           with its own folders and tests, in .da-monorepo of the folder. After
           an only, --all leaves out the checkouts of which no package is chosen.
  skill    prints the instructions for an AI agent.

Everything local is in one folder, .da-monorepo, which hides itself from git.
The list in it works like nuget.config: every .da-monorepo from a project's
folder up counts, and the nearest wins. The global one, in the local application
data of the user, comes first. --at names the folder that holds the
.da-monorepo; default: the root of the current git checkout.

Exit code: 0 done, 1 failed, status found a problem or sync could not read a
checkout, 2 wrong arguments;
dotnet returns the exit code of dotnet.
Docs: https://dragoant.github.io/MonoRepo/
""";

    public static string Version { get; } =
        typeof(Program).Assembly.GetCustomAttributes(false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion.Split('+')[0];

    public static async Task<int> Main(string[] args)
    {
        var encoding = Console.OutputEncoding;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try { return await Run(args, Directory.GetCurrentDirectory(), Console.Out, Console.Error); }
        catch (Exception e) when (e is ToolException or IOException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync($"da-monorepo: {e.Message}");
            return 1;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            await Console.Error.WriteLineAsync($"da-monorepo: dotnet cannot be started, is it in PATH? {e.Message}");
            return 1;
        }
        finally { Console.OutputEncoding = encoding; }
    }

    public static async Task<int> Run(string[] args, string current, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            (args.Length == 0 ? error : output).WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }
        if (args[0] == "--version")
        {
            output.WriteLine(Version);
            return 0;
        }
        if (args[0] != "dotnet" && args.Skip(1).Any(a => a is "-h" or "--help"))
        {
            output.WriteLine(Usage);
            return 0;
        }
        if (args[0] == "dotnet") return Commands.Dotnet(args[1..], current, error);

        int Wrong(string what)
        {
            error.WriteLine($"da-monorepo: {what} (see da-monorepo --help)");
            return 2;
        }
        const string level = "--at --global";
        (string Options, int Least, int Most)? takes = args[0] switch
        {
            "add" => ($"{level} --all --clear", args.Contains("--all") ? 0 : 1, args.Contains("--all") ? 1 : int.MaxValue),
            "only" => ($"{level} --undo", args.Contains("--undo") ? 0 : 1, args.Contains("--undo") ? 0 : int.MaxValue),
            "remove" or "skip" or "unskip" or "use" or "unuse" => (level, 1, int.MaxValue),
            "sync" or "enable" or "disable" => (level, 0, 0),
            "clear" => ("--at --undo", 0, 0),
            "attach" or "detach" => ($"{level} --to", 1, 1),
            "status" => ("--json", 0, 1),
            "slnx" => ("--all --at", args.Contains("--all") ? 0 : 1, args.Contains("--all") ? 1 : int.MaxValue),
            "pack" => ("-o --output --version", 0, int.MaxValue),
            "install" or "uninstall" or "skill" => ("", 0, 0),
            _ => null,
        };
        if (takes == null) return Wrong($"unknown command '{args[0]}'");
        var options = new Dictionary<string, string>();
        var names = new List<string>();
        var versions = new List<string>();
        // --at=<dir> is --at <dir>.
        args = [.. args.SelectMany(a => a.StartsWith("--", StringComparison.Ordinal) && a.IndexOf('=') is > 0 and var at ? new[] { a[..at], a[(at + 1)..] } : [a])];
        for (var i = 1; i < args.Length; i++)
        {
            if (!args[i].StartsWith('-')) names.Add(args[i]);
            else if (!takes.Value.Options.Split(' ').Contains(args[i])) return Wrong($"{args[0]} has no option '{args[i]}'");
            else if (args[i] is not ("--at" or "--to" or "-o" or "--output" or "--version")) options[args[i]] = "";
            else if (i + 1 >= args.Length || args[i + 1].StartsWith('-')) return Wrong($"{args[i]} needs a value");
            else if (args[i] == "--version") versions.Add(args[++i]);
            else options[args[i]] = args[++i];
        }
        if (names.Count < takes.Value.Least) return Wrong($"{args[0]} needs a name");
        if (names.Count > takes.Value.Most) return Wrong($"{args[0]} does not take '{names[takes.Value.Most]}'");
        if (options.ContainsKey("--at") && options.ContainsKey("--global")) return Wrong("--at and --global exclude each other");
        if (options.ContainsKey("--all") && options.ContainsKey("--global") && names.Count == 0) return Wrong("add --all --global needs a folder");
        if (args[0] is "attach" or "detach" && !options.ContainsKey("--to")) return Wrong($"{args[0]} needs --to <project name>");

        if (options.TryGetValue("--at", out var at) && !Directory.Exists(Path.GetFullPath(at, current))) throw new ToolException($"the folder {Path.GetFullPath(at, current)} does not exist");

        var commands = new Commands(current, output, options.ContainsKey("--global"), options.GetValueOrDefault("--at"));
        switch (args[0])
        {
            case "add": return options.ContainsKey("--all") ? commands.AddAll(names.FirstOrDefault(), options.ContainsKey("--clear")) : commands.Add(names, options.ContainsKey("--clear"));
            case "only": return commands.Only(names);
            case "remove": return commands.Remove(names);
            case "sync": return commands.Sync();
            case "skip": return commands.Skip(names);
            case "unskip": return commands.Unskip(names);
            case "use": return commands.Use(names, true);
            case "unuse": return commands.Use(names, false);
            case "clear": return commands.Clear(!options.ContainsKey("--undo"));
            case "attach": return commands.Attach(names[0], options["--to"], true);
            case "detach": return commands.Attach(names[0], options["--to"], false);
            case "enable": return commands.Enable(true);
            case "disable": return commands.Enable(false);
            case "status": return new Status(current, output).Show(names.FirstOrDefault(), options.ContainsKey("--json"));
            case "pack": return await new Pack(current, output, versions).Run(names, options.GetValueOrDefault("-o") ?? options.GetValueOrDefault("--output"));
            case "slnx": return await commands.Solution(names, options.ContainsKey("--all"));
            case "skill":
                output.WriteLine(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "skill", "SKILL.md")));
                return 0;
            case "install":
                Hook.Install();
                output.WriteLine($"installed {Version}: {Hook.File}");
                var (loaded, sdk) = MsBuild.Check(current);
                if (!loaded) throw new ToolException($"the .NET SDK {sdk} does not load it. da-monorepo dotnet works without it; please report this at https://github.com/DragoAnt/MonoRepo/issues");
                output.WriteLine($"checked: the .NET SDK {sdk} loads it");
                output.WriteLine("switch it on with -p:DA_MonoRepoEnabled=true, a property in Directory.Build.props, or da-monorepo enable");
                return 0;
            default:
                output.WriteLine(Hook.Uninstall() ? $"removed: {Hook.File}" : "it was not installed");
                return 0;
        }
    }
}
