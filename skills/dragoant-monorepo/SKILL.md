---
name: dragoant-monorepo
description: Build and debug .NET repositories against each other's source with the da-monorepo tool, which turns PackageReference into ProjectReference during a build. Use when a change in a library has to be tried in a repository that uses its NuGet package, when several .NET repositories or worktrees are changed together, when somebody wants to debug a package from source, or when a build prints "MonoRepo:" or a DAMR code. Not for projects of one repository, which reference each other directly.
---

# Build against the source of a package

`da-monorepo` switches packages to the projects of a checkout, for a build. It changes no csproj, no solution and no file that git sees.

## Before you start

1. `da-monorepo --version`. Missing: `dotnet tool install --global DragoAnt.MonoRepo`. It needs the .NET 10 SDK or later and SDK-style projects.
2. `da-monorepo status --json` in the repository. `packages` lists what is switched already and by which `file`; `problems` must be empty. A package with a `keep` stays a package, and `keep` says why. When a list above the repository, or the global one, has the library already, add nothing: build.

## Do it

```sh
cd <the folder above the repositories, or the task folder with the worktrees>
da-monorepo add <checkout of a library>... --at .   # once; every checkout of the chain
cd <the repository that uses the package>
da-monorepo dotnet build                            # or test, run, any dotnet command
```

- One list, in `.da-monorepo` of that folder, serves every repository below it.
- Use `da-monorepo dotnet …` for every command, in the folder of the list or below. It needs no `install`, and it switches the whole chain.
- **Prove it.** `da-monorepo dotnet build` prints `MonoRepo: <project> … is built with source projects` for each project that references a source package. Your package must stand under one of them, not always under the consumer: in a chain, `Core` stands under `Lib`. No such line: nothing was switched. `dotnet run`, `dotnet test` and `-v q` print none; there, run `da-monorepo status <csproj>` for the project that references your package directly.
- After a project was added, renamed or moved in a checkout there is nothing to do: the next `da-monorepo dotnet` reads that checkout again and says so. Before a plain `dotnet build`: `da-monorepo sync --at <folder of the list>`.
- **Before a release**, or when the user asks whether the packages work: `da-monorepo pack` (below).
- Before you say that you are done, run `dotnet build -p:DA_MonoRepoEnabled=false` as well. It uses the published packages, as CI does, whatever is installed or enabled. When it fails because the change in the library is not published, say so.

## The setup: branch or worktree

The build takes what is on the disk in the listed folder: the checked-out branch with uncommitted changes.

| Situation | Do |
| --- | --- |
| **the user's checkouts**, side by side, on the branches they have open | `cd <folder above them>`, `da-monorepo add --all --at .` once, or `add <checkout>... --at .` |
| **this task needs some of what is listed** | `da-monorepo only <repository or package>... --at .`; the next `only` replaces it |
| **a task folder with worktrees** | `cd <task folder>`, `da-monorepo add --all --clear --at .`: it sees only its own worktrees, whatever is listed elsewhere. A library between the changed one and the consumer needs a worktree there too, or it stays a package and brings the old one |
| the repositories are in different places | `cd <consumer>`, `da-monorepo add <checkout>...`: a list in this repository only |
| one repository needs something else than the list above it | in that repository: `skip`, `add`, `only` or `clear`; the nearer list wins |
| every repository of the machine | only when the user asks: `--global` in place of `--at`. It is a `.da-monorepo` too, in the local application data of the user, and read first everywhere |

- **A repository is called** as in its `origin`, `owner/name` or `group/team/name`; the last part is enough: `only Common Orders`. `add` prints the names in its first column, `status` too.
- `add --all` leaves out checkouts that make no package. When two make the same one, the first counts and a note names the other. Many repositories take a minute or two.
- What is listed but not chosen stays a package, also for a chosen repository that uses it. `status --json` has it in `off`.

## Off

"Off" means the published packages. Tell the user the line that fits:

| Off for | Do |
| --- | --- |
| one build | `dotnet build -p:DA_MonoRepoEnabled=false`; without `enable`, a plain `dotnet build` does the same |
| the IDE | open the original solution |
| one repository or package | `skip <name>`, back with `unskip` |
| all but a few | `only <name>...` |
| one repository that wants nothing from above | `clear` in it, back with `clear --undo` |
| the folder, for good | delete its `.da-monorepo`; nothing else has to be cleaned |

`only --undo` is not off: it takes everything that is listed from source. `disable` is not off for `da-monorepo dotnet`: it only ends `enable`.

Never change the branch of the user's checkout to test something: add a worktree.

## The solution: with or without

| Situation | Do |
| --- | --- |
| **build, test, run**, also of a solution | nothing. `da-monorepo dotnet build <name>.slnx` builds source projects that are not in it |
| the **user** wants the source projects in the IDE's tree | only when asked: `da-monorepo slnx <name>.slnx` writes `.da-monorepo/<name>.da-monorepo.slnx`. It has the source projects that are needed; `--all` takes the whole solutions they are in, with folders and tests. With `install`, that solution is built from source and the original one from packages |
| the user wants several repositories in one window, with their folders and tests | `da-monorepo slnx --all --at .`, or `slnx <checkout>... --at .`: one solution in `.da-monorepo` of that folder. After an `only`, `--all` leaves out the checkouts of which no package is chosen; name them when the user wants them too |

Do not add source projects to the repository's own solution, and do not build the `.da-monorepo.slnx` yourself: it can be out of date.

## Pack what was tested

```sh
da-monorepo pack [<consumer solution or project>...]
```

It packs the listed packages the consumer uses, builds and tests the consumer with exactly these files, and prints the order to push them in. It pushes nothing and raises no version. Report the last lines; pushing is the user's.

| It says | Do |
| --- | --- |
| `asks for <package> <old>, and the checkout makes <new>` | raise that version in the library; it is a real mistake |
| `is published already; the published one is used` | when you changed that package, its version has to be raised: propose the number, the user decides |
| `a version that is never published` | ask the user which version the release will have, then `--version <checkout>=<version>` |
| `was packed, and no consumer took it` | the version of the package between them was not raised; propose it |
| `Do not publish them` | the consumer fails with the packages: fix it, never skip it |

## Leave to the user

`install`, `enable`, `disable`, `uninstall`, `slnx` and everything with `--global` change the user's other builds or are for an IDE. Run them only when asked. When asked for an IDE: `install`, `slnx <name>.slnx`, a restart of the IDE, then the user opens `.da-monorepo/<name>.da-monorepo.slnx` for the source and `<name>.slnx` for the packages.

## A code

| Code | Do |
| --- | --- |
| `DAMR001` | the line about the switch. If it says `keeps packages`, that package is not from source: report it |
| `DAMR002` | build without `--no-restore`, always with `da-monorepo dotnet` |
| `DAMR003` | the command after `Fix:`, when the change in that package matters for this project; otherwise `skip` |
| `DAMR004` | `da-monorepo pack`, or one project with `-p:DA_MonoRepoEnabled=false`. Never work around it |
| `DAMR005` | the tool is older than the file: tell the user to update it |
| `DAMR006` | build with `da-monorepo dotnet` in the repository whose list has the `skip` |

- `stays a package: it brings …`: expected. `da-monorepo use <package>` takes the source without that part; tell the user what is missing.
- **A member is missing in a source project, or in the code that uses it:** first look how old the checkout is; the tool says it after a failed build. `git fetch` is yours to run, moving the user's branch is not: tell the user, or add a worktree of the current main branch.
- `CS0106` or other syntax errors in a source project that builds by itself: the consumer's .NET SDK is too old for its code. The folder you build in decides the SDK (`global.json`). Build from the folder of the list: `da-monorepo dotnet build <path of the solution>`.
- `NU1605`, a downgrade: the source project uses newer packages than the consumer. It is real, and comes with the next release of that library as well: report it.
- A check of the consumer that wants something of every project it references, such as an analyzer: it was made for the projects of one repository. When it has a property to turn it off, propose that property for the list, not for the repository ([how](https://dragoant.github.io/MonoRepo/reference/files/#your-own-properties)).
- `NU1201` or `NETSDK1045` in a source project: the consumer's framework or .NET SDK does not fit the checkout. Do not change the target frameworks to get around it; report it.
- `NU1108` or `MSB4006`, a cycle: `skip` one of the packages.

## Leave it as it was

`da-monorepo remove <checkout>` takes a checkout out of the nearest list. The folder `.da-monorepo` is local: never commit it, and never edit the group `Packages` of its list by hand. For a clean checkout use `git clean -fdx -e .da-monorepo`.

## More

[dragoant.github.io/MonoRepo](https://dragoant.github.io/MonoRepo/): [every setup](https://dragoant.github.io/MonoRepo/how-tos/choose-your-setup/), [commands](https://dragoant.github.io/MonoRepo/reference/commands/), [codes](https://dragoant.github.io/MonoRepo/reference/codes/), [troubleshooting](https://dragoant.github.io/MonoRepo/troubleshooting/). The same pages as Markdown: <https://github.com/DragoAnt/MonoRepo/tree/main/docs>.
