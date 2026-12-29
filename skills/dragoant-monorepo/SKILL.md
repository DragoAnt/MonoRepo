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
- Before you say that you are done, run the plain `dotnet build` as well. It uses the published packages, as CI does. When it fails because the change in the library is not published, say so.

## Choose the folder

| Situation | Command |
| --- | --- |
| one repository | `add <checkout>` in it |
| a task folder with worktrees | `add <worktree>... --at <task folder>`, then run from there or below |
| the list of the user's global file is in the way | `clear --at <folder>` |
| one package must stay a package | `skip <package>` |

Do not write the global file (`--global`), do not run `install`, `enable` or `slnx` unless the user asks: they change the user's other builds, or are for an IDE.

## A code

| Code | Do |
| --- | --- |
| `DAMR001` | nothing; it is the line about the switch |
| `DAMR002` | build without `--no-restore`, always with `da-monorepo dotnet` |
| `DAMR003` | the command after `Fix:`, when the change in that package matters for this project; otherwise `skip` |
| `DAMR004` | pack with `-p:DA_MonoRepoEnabled=false`. Never work around it |

- `stays a package: it brings …`: expected. `da-monorepo use <package>` takes the source without that part; tell the user what is missing.
- `NU1201` or `NETSDK1045` in a source project: the consumer's framework or .NET SDK does not fit the checkout. Do not change the target frameworks to get around it; report it.
- `NU1108` or `MSB4006`, a cycle: `skip` one of the packages.

## Leave it as it was

`da-monorepo remove <checkout>` takes a checkout out. `Directory.MonoRepo.props` is local: never commit it, never edit the group `Packages` by hand.
