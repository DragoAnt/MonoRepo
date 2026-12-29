---
name: dragoant-monorepo
description: Build and debug .NET repositories against each other's source with the da-monorepo tool, which turns PackageReference into ProjectReference during a build. Use when a change in a library has to be tried in a repository that uses its NuGet package, when several .NET repositories or worktrees are changed together, when somebody wants to debug a package from source, or when a build prints "MonoRepo:" or a DAMR code. Not for projects of one repository, which reference each other directly.
---

# Build against the source of a package

`da-monorepo` switches packages to the projects of a checkout, for a build. It changes no csproj, no solution and no file that git sees.

## Before you start

1. `da-monorepo --version`. Missing: `dotnet tool install --global DragoAnt.MonoRepo`.
2. `da-monorepo status --json` in the repository. `packages` lists what is switched already and by which `file`; `problems` must be empty.

## Do it

```sh
cd <the repository that uses the package>
da-monorepo add <checkout of the library>...    # once; add every checkout of the chain
da-monorepo dotnet build                        # or test, run, any dotnet command
```

- Use `da-monorepo dotnet …` for every command, from the folder you ran `add` in or below. It needs no `install`, and it switches the whole chain.
- **Prove it.** The output of `da-monorepo dotnet build` has a line `MonoRepo: <project> … is built with source projects` with your package under it. No line: nothing was switched, or the project was up to date. `dotnet run`, `dotnet test` and `-v q` print no such line; there, read `da-monorepo status <csproj>`.
- After a project was added, renamed or moved in a checkout: `da-monorepo sync`.
- **Before a release**, or when the user asks whether the packages work: `da-monorepo pack` (below).
- Before you say that you are done, run the plain `dotnet build` as well. It uses the published packages, as CI does. When it fails because the change in the library is not published, say so.

## The setup: branch or worktree

The build takes what is on the disk in the listed folder: the checked-out branch with uncommitted changes.

| Situation | Do |
| --- | --- |
| **the user's checkouts**, side by side, on the branches they have open | `cd <consumer>`, `da-monorepo add <checkout>...`, `da-monorepo dotnet build` |
| **a task folder with worktrees** | `cd <task folder>`, `da-monorepo add <worktree>... --at .`, `da-monorepo dotnet build <consumer>` |
| worktrees, and the user has a global list | the same; the worktree replaces the checkout of the same repository, the rest of the list still counts |
| worktrees that must not see the global list | `da-monorepo clear --at .` in the task folder first |
| one package must stay a package | `da-monorepo skip <package>`, with the same `--at` |

Never change the branch of the user's checkout to test something: add a worktree.

## The solution: with or without

| Situation | Do |
| --- | --- |
| **build, test, run**, also of a solution | nothing. `da-monorepo dotnet build <name>.slnx` builds source projects that are not in it |
| the **user** wants the source projects in the IDE's tree | only when asked: `da-monorepo slnx <name>.slnx` writes `.monorepo/<name>.monorepo.slnx`. With `install`, that solution is built from source and the original one from packages |

Do not add source projects to the repository's own solution, and do not build the `.monorepo.slnx` yourself: it can be out of date.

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
| `Do not publish them` | the consumer fails with the packages: fix it, never skip it |

## Leave to the user

`install`, `enable`, `disable`, `uninstall`, `slnx` and everything with `--global` change the user's other builds or are for an IDE. Run them only when asked. When asked for an IDE: `install`, `slnx <name>.slnx`, a restart of the IDE, then the user opens `.monorepo/<name>.monorepo.slnx` for the source and `<name>.slnx` for the packages.

## A code

| Code | Do |
| --- | --- |
| `DAMR001` | nothing; it is the line about the switch |
| `DAMR002` | build without `--no-restore`, always with `da-monorepo dotnet` |
| `DAMR003` | the command after `Fix:`, when the change in that package matters for this project; otherwise `skip` |
| `DAMR004` | `da-monorepo pack`, or one project with `-p:DA_MonoRepoEnabled=false`. Never work around it |
| `DAMR005` | the tool is older than the file: tell the user to update it |

- `stays a package: it brings …`: expected. `da-monorepo use <package>` takes the source without that part; tell the user what is missing.
- `NU1201` or `NETSDK1045` in a source project: the consumer's framework or .NET SDK does not fit the checkout. Do not change the target frameworks to get around it; report it.
- `NU1108` or `MSB4006`, a cycle: `skip` one of the packages.

## Leave it as it was

`da-monorepo remove <checkout>` takes a checkout out. The folder `.monorepo` is local: never commit it, and never edit the group `Packages` of its list by hand. For a clean checkout use `git clean -fdx -e .monorepo`.

## More

[dragoant.github.io/MonoRepo](https://dragoant.github.io/MonoRepo/): [every setup](https://dragoant.github.io/MonoRepo/how-tos/choose-your-setup/), [commands](https://dragoant.github.io/MonoRepo/reference/commands/), [codes](https://dragoant.github.io/MonoRepo/reference/codes/), [troubleshooting](https://dragoant.github.io/MonoRepo/troubleshooting/). The same pages as Markdown: <https://github.com/DragoAnt/MonoRepo/tree/main/docs>.
