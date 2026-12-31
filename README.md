# DragoAnt.MonoRepo

[![CI](https://img.shields.io/github/actions/workflow/status/DragoAnt/MonoRepo/ci.yml?branch=main)](https://github.com/DragoAnt/MonoRepo/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/DragoAnt.MonoRepo)](https://www.nuget.org/packages/DragoAnt.MonoRepo)
[![License](https://img.shields.io/github/license/DragoAnt/MonoRepo)](https://github.com/DragoAnt/MonoRepo/blob/main/LICENSE)

Your fix is in a library, the app that needs it in another repository. `da-monorepo` builds the app with the library's source instead of its NuGet package, and edits no csproj. For development only, and through an MSBuild hook that Microsoft does not document.

![Before: dotnet build takes Acme.Lib and Acme.Core as packages. After: da-monorepo dotnet build takes both from the source beside Shop, and no file of Shop has changed](https://raw.githubusercontent.com/DragoAnt/MonoRepo/main/docs/images/idea.svg)

## Give it to your AI agent

An agent that fixes a library often cannot see whether the fix works where the package is used: that takes a new package, a version and a restore for every try. With this tool it builds and tests the consumer against the changed source in one command, in your checkouts or in worktrees of its own.

1. Install the tool and its skill, in the open [Agent Skills](https://agentskills.io) format. For Claude Code:

   ```sh
   dotnet tool install --global DragoAnt.MonoRepo
   mkdir -p ~/.claude/skills/dragoant-monorepo
   da-monorepo skill > ~/.claude/skills/dragoant-monorepo/SKILL.md
   ```

2. Ask for the result, for example: *"Fix the rounding bug in ../Core, and prove it with the tests of this repository."*

- **It leaves your machine alone.** `da-monorepo dotnet` needs no install and changes nothing outside the build.
- **It can prove what it did.** The build prints each package that was taken from source; `status --json` and fixed exit codes are for programs.
- **It proves the packages too.** `da-monorepo pack` packs what you changed, tests the consumer with exactly these files and prints the order to push them in.
- **It keeps local source out of your packages.** Nothing shows up in `git status`, and packing with local source is refused. [The limits](https://dragoant.github.io/MonoRepo/concepts/how-it-works/#limits)

Other agents, and what to allow them: [Give it to an AI agent](https://dragoant.github.io/MonoRepo/how-tos/give-it-to-an-agent/).

## Requirements

| What | Needed |
| --- | --- |
| .NET SDK | 10 or later. A repository whose `global.json` asks for an older one is not tested |
| System | Windows, Linux or macOS |
| Projects | SDK-style, with `PackageReference`, also from central package management. Any target framework that the SDK builds, .NET Framework on Windows too |
| Source | a checkout of each library on the same machine, side by side or anywhere else |
| git | for `add --all` and for the names of repositories; a folder without git can be listed by its path |
| IDE, only if you want one | Visual Studio 2022 17.14 or later, or Rider, and once `da-monorepo install` |

It needs no administrator rights, no change in a repository and no account.

## Use it

`Shop` uses the package `Acme.Lib`, and `Acme.Lib` uses the package `Acme.Core`. The three repositories are next to each other, and you want to change `Core` and see it in `Shop`:

```sh
dotnet tool install --global DragoAnt.MonoRepo

da-monorepo add Core Lib --at .      # in the folder above the three
cd Shop
da-monorepo dotnet build
```

The build says what it did, for every project in the chain:

```text
MonoRepo: Shop (net10.0) is built with source projects instead of packages:
    Acme.Lib -> /src/Lib/Acme.Lib/Acme.Lib.csproj
MonoRepo: Acme.Lib (net10.0) is built with source projects instead of packages:
    Acme.Core -> /src/Core/Acme.Core/Acme.Core.csproj
```

In an interactive terminal the same lines come as the warning `DAMR001`; that is expected. `dotnet build -p:DA_MonoRepoEnabled=false` always uses the packages.

## Find your case

[Nine cases from daily work](https://dragoant.github.io/MonoRepo/cases/), with folders and commands: a shared library and its services, other repositories for each task, a task folder with worktrees that sees only itself, several repositories in one solution, and how to turn it off.

## When not to use it

- **Library and app are in one repository**: a `ProjectReference` does it.
- **You try a change once, in one app**: a package in a local folder works without a tool. It takes a new version, a pack and a restore for each try.
- **You want the reference to change in the csproj, or to commit it**: [DNT](https://github.com/RicoSuter/DNT).
- **CI and releases**: they use the published packages.

[Compared with other tools](https://dragoant.github.io/MonoRepo/concepts/compare/)

## Choose how to switch it on

| You want | Do |
| --- | --- |
| one command, nothing installed in MSBuild (agents, scripts) | `da-monorepo dotnet build`, `da-monorepo dotnet test`, or any other `dotnet` command |
| your own `dotnet` commands and your IDE | `da-monorepo install` once per machine and after each update of the tool, then `dotnet build -p:DA_MonoRepoEnabled=true` |
| it always on in a folder | `da-monorepo install`, then `da-monorepo enable --at <folder>` |

The command line wins over `Directory.Build.props`, and that wins over a list. Without the switch, an installed `da-monorepo` changes nothing in a build; it only reads the lists, so a list that is no valid XML stops the builds below it.

## Choose where it applies

`add` writes a list, `.da-monorepo/Directory.MonoRepo.props`. It works like `nuget.config`: every such list from a project's folder up counts, and the nearest wins. With `da-monorepo dotnet`, projects of other checkouts follow the list of the folder you are in.

| You want | Do |
| --- | --- |
| the repositories in one folder, or the worktrees of a task | `da-monorepo add Core Lib --at .`, in that folder |
| only one repository | `da-monorepo add ../Core`, in the repository |
| every repository of the machine | `da-monorepo add /src/Core --global`, stored in the local application data of the user |
| a worktree of `Core` here, the global checkout elsewhere | `da-monorepo add ./Core --at .`: another checkout of the same repository replaces the one from above |
| every checkout of a folder listed, and for each task only some from source | `da-monorepo add --all --at .`, then `da-monorepo only Core Lib --at .` |
| one package or one repository as a package after all | `da-monorepo skip Acme.Core`, or `da-monorepo skip Core`: a repository is called as in the first column of what `add` prints |
| no package from above | `da-monorepo clear` |

A folder with a list gets one new folder, `.da-monorepo`, for the list, the second solution and packed packages. It is local: a `.gitignore` inside hides the folder and itself, so your own `.gitignore` stays as it is. Delete the folder, and everything is as before. [All of it, with the file's format](https://dragoant.github.io/MonoRepo/reference/files/).

## Key features

- **Chains work.** A source project's own package references are switched too, as deep as the chain goes.
- **Generators and analyzers too.** A source generator, an analyzer with its code fixer, their helper assemblies and their `build` files come from source, so you change one and see the result in the consumer.
- **No list to maintain.** `add` asks MSBuild which packages a checkout makes; `da-monorepo sync` asks again.
- **Your repository stays as it is.** `packages.lock.json` is not touched ([one exception](https://dragoant.github.io/MonoRepo/concepts/how-it-works/#limits)), and `dotnet pack` refuses a project that is part of the switch. `da-monorepo pack` makes the packages without it.
- **Old projects keep working.** Where the source has no target framework for a project, that project keeps the package.
- **It says what it cannot do.** A package with native or content files stays a package, and a package that comes only through another package is a warning with the command that switches it. [Codes](https://dragoant.github.io/MonoRepo/reference/codes/)
- **One command to see it all.** `da-monorepo status` shows what is listed and what is wrong, `--json` adds the file behind each package, and exit codes are fixed.

## An IDE

You choose by the solution you open. `da-monorepo install` once per machine, then `da-monorepo slnx Shop.slnx` writes a second file, `.da-monorepo/Shop.da-monorepo.slnx`, with the source projects it needs in the tree, or with `--all` the whole solutions of their repositories, with folders and tests. Opened in Visual Studio or Rider it takes the source; `Shop.slnx` stays as it is and takes the packages. [Use an IDE](https://dragoant.github.io/MonoRepo/how-tos/use-an-ide/)

## Documentation

**[dragoant.github.io/MonoRepo](https://dragoant.github.io/MonoRepo/)** has every page, with diagrams and search.

| Page | For |
| --- | --- |
| [Quickstart](https://dragoant.github.io/MonoRepo/quickstart/) | the first build against source |
| [Choose your setup](https://dragoant.github.io/MonoRepo/how-tos/choose-your-setup/) | branch or worktree, command line or IDE, one repository or all |
| [How it works](https://dragoant.github.io/MonoRepo/concepts/how-it-works/) | what happens in MSBuild, and the limits |
| [Commands](https://dragoant.github.io/MonoRepo/reference/commands/), [files](https://dragoant.github.io/MonoRepo/reference/files/), [codes](https://dragoant.github.io/MonoRepo/reference/codes/) | the reference |
| [Compared with other tools](https://dragoant.github.io/MonoRepo/concepts/compare/) | DNT, XRepo, dotnet-slnmerge and others |
| [Troubleshooting](https://dragoant.github.io/MonoRepo/troubleshooting/) | what you see, why, what to do |

## Questions, ideas and honest criticism

[Open an issue](https://github.com/DragoAnt/MonoRepo/issues), all three are welcome. If something is confusing, slow or just wrong, say it plainly: that is how it gets better. A small repository that shows the problem is worth more than a long description. Want to fix it yourself? Start with [CONTRIBUTING.md](https://github.com/DragoAnt/MonoRepo/blob/main/CONTRIBUTING.md).

A security problem: [report it privately](https://github.com/DragoAnt/MonoRepo/security/advisories/new). What it needs: [Requirements](#requirements).

## License

[MIT](https://github.com/DragoAnt/MonoRepo/blob/main/LICENSE)
