# DragoAnt.MonoRepo

Build .NET repositories against each other's source. `da-monorepo` turns a `PackageReference` into a `ProjectReference` while a build runs, for the packages whose source you have checked out. No repository changes: no file to commit, no edited csproj, no new solution.

[![CI](https://img.shields.io/github/actions/workflow/status/DragoAnt/MonoRepo/ci.yml?branch=main)](https://github.com/DragoAnt/MonoRepo/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/DragoAnt.MonoRepo)](https://www.nuget.org/packages/DragoAnt.MonoRepo)
[![License](https://img.shields.io/github/license/DragoAnt/MonoRepo)](https://github.com/DragoAnt/MonoRepo/blob/main/LICENSE)

## Use it

`Shop` uses the package `Acme.Lib`, and `Acme.Lib` uses the package `Acme.Core`. The three repositories are next to each other, and you want to change `Core` and see it in `Shop`:

```sh
dotnet tool install --global DragoAnt.MonoRepo

cd Shop
da-monorepo add ../Core ../Lib
da-monorepo dotnet build
```

The build says what it did, for every project in the chain:

```text
MonoRepo: Shop (net10.0) is built with source projects instead of packages:
    Acme.Lib -> /src/Lib/Acme.Lib/Acme.Lib.csproj
MonoRepo: Acme.Lib (net10.0) is built with source projects instead of packages:
    Acme.Core -> /src/Core/Acme.Core/Acme.Core.csproj
```

In an interactive terminal the same lines come as the warning `DAMR001`; that is expected. `dotnet build` without the tool uses the packages again.

## Choose how to switch it on

| You want | Do |
| --- | --- |
| one command, nothing installed in MSBuild (agents, scripts) | `da-monorepo dotnet build`, `da-monorepo dotnet test`, or any other `dotnet` command |
| your own `dotnet` commands and your IDE | `da-monorepo install` once per machine and after each update of the tool, then `dotnet build -p:DA_MonoRepoEnabled=true` |
| it always on in a folder | `da-monorepo install`, then `da-monorepo enable --at <folder>` |
| it on for the projects of one repository only | `da-monorepo install`, then `<DA_MonoRepoEnabled>true</DA_MonoRepoEnabled>` in its `Directory.Build.props`. Projects of other checkouts do not read that file, so a chain needs the row above |

The command line wins over `Directory.Build.props`, and that wins over a folder's file. Without the switch, an installed `da-monorepo` does nothing.

## Choose where it applies

`add` writes `Directory.MonoRepo.props`. It works like `nuget.config`: every such file from a project's folder up counts, and the nearest wins. With `da-monorepo dotnet`, projects of other checkouts follow the file of the folder you are in.

| You want | Do |
| --- | --- |
| one repository | `da-monorepo add ../Core`, in the repository |
| a folder with several repositories or worktrees | `da-monorepo add Core Lib --at .`, in that folder |
| every repository of the machine | `da-monorepo add /src/Core --global` |
| a worktree of `Core` here, the global checkout elsewhere | `da-monorepo add ./Core --at .`: another checkout of the same repository replaces the one from above |
| one package or one repository as a package after all | `da-monorepo skip Acme.Core`, or `da-monorepo skip <source>` with a name from the first column of what `add` prints |
| no package from above | `da-monorepo clear` |

The file is local: a new one in a git checkout goes into `.git/info/exclude`, never into a commit. [All of it, with the file's format](https://dragoant.github.io/MonoRepo/reference/files/).

## Key features

- **Chains work.** A source project's own package references are switched too, as deep as the chain goes.
- **No list to maintain.** `add` asks MSBuild which packages a checkout makes; `da-monorepo sync` asks again.
- **Nothing leaks out.** `packages.lock.json` is not touched, and `dotnet pack` refuses a project that is part of the switch.
- **It says what it cannot do.** A package that brings more than its assembly, such as build files, stays a package, and a package that comes only through another package is a warning with the command that switches it. [Codes](https://dragoant.github.io/MonoRepo/reference/codes/)
- **Made for people and for agents.** `da-monorepo status` shows what is listed and what is wrong, `--json` adds the file behind each package, and exit codes are fixed.

## An IDE

An IDE needs `da-monorepo install` and a restart. It builds and debugs the source projects without having them in the solution. To see them in the solution as well, `da-monorepo slnx Shop.slnx` writes a second file, `Shop.monorepo.slnx`. Nothing else needs it, and no other command writes one. [Use an IDE](https://dragoant.github.io/MonoRepo/how-tos/use-an-ide/)

## Agent skill

[`dragoant-monorepo`](https://github.com/DragoAnt/MonoRepo/blob/main/skills/dragoant-monorepo/SKILL.md), in the open [Agent Skills](https://agentskills.io) format, teaches a coding agent to use the tool in a repository. `da-monorepo skill` prints it. For Claude Code:

```sh
mkdir -p ~/.claude/skills/dragoant-monorepo
da-monorepo skill > ~/.claude/skills/dragoant-monorepo/SKILL.md
```

## Documentation

**[dragoant.github.io/MonoRepo](https://dragoant.github.io/MonoRepo/)** has every page, with diagrams and search.

| Page | For |
| --- | --- |
| [Quickstart](https://dragoant.github.io/MonoRepo/quickstart/) | the first build against source |
| [Choose your setup](https://dragoant.github.io/MonoRepo/how-tos/choose-your-setup/) | branch or worktree, command line or IDE, one repository or all |
| [How it works](https://dragoant.github.io/MonoRepo/concepts/how-it-works/) | what happens in MSBuild, and the limits |
| [Commands](https://dragoant.github.io/MonoRepo/reference/commands/), [files](https://dragoant.github.io/MonoRepo/reference/files/), [codes](https://dragoant.github.io/MonoRepo/reference/codes/) | the reference |
| [Troubleshooting](https://dragoant.github.io/MonoRepo/troubleshooting/) | what you see, why, what to do |

It needs the .NET 10 runtime or later and SDK-style projects.

## License

[MIT](https://github.com/DragoAnt/MonoRepo/blob/main/LICENSE)
