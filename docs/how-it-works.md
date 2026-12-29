# How it works

## How it gets into a build

MSBuild has a property for this, `AfterMicrosoftNETSdkTargets`: a file imported at the end of every SDK-style project, after its `Directory.Build.targets`.

- `da-monorepo dotnet` sets it as an environment variable of that one command, after what is there already.
- `da-monorepo install` puts a small file into MSBuild's per-user folder (`%LOCALAPPDATA%\Microsoft\MSBuild` on Windows, `~/.local/share/Microsoft/MSBuild` on Linux, `~/Library/Application Support/Microsoft/MSBuild` on macOS) that sets it for every build. `da-monorepo uninstall` removes it. After an update of the tool, run `install` again; `status` says when it is outdated.

The switch happens while a project is evaluated, so restore, build, test, run and an IDE see the same references.

## What changes in a build

| With the switch on | Why |
| --- | --- |
| the `PackageReference` is removed, a `ProjectReference` takes its `PrivateAssets`, `IncludeAssets`, `ExcludeAssets` and `Aliases` | the switch itself |
| a source generator or analyzer is referenced as an analyzer | its package does the same |
| the lock file is `obj/monorepo.packages.lock.json`, and locked mode is off | the committed one stays as it is. This holds for every project of the build, so do not use a build with the switch on to check locked mode |
| the assembly version of a source project is `9999.0.0.0`, unless the project sets one | .NET refuses an assembly older than the one a package was compiled against, and a checkout often builds as `1.0.0` |
| `dotnet pack` is an error, and packing during a build is off | the package would depend on versions nobody else has |
| projects outside the solution get the solution's configuration | MSBuild would build them as Debug in a Release build |

Switching on or off changes `obj`, so the next build restores. `dotnet build` does that by itself.

## Limits

- **More than an assembly.** A project reference brings the assembly and nothing else. So a package with build files, content files, native files or an analyzer beside its assembly stays a package, and so does an MSBuild SDK. `add` says which and why. `da-monorepo use <package>` takes the project all the same.
- **Packages behind packages.** `Shop` uses the package `Acme.Lib`, and only `Acme.Core` is a source: nothing in `Shop` references `Acme.Core`, so there is nothing to switch. The build warns with [`DAMR003`](./codes.md#damr003); `da-monorepo attach Acme.Core --to Shop` adds the reference.
- **One `obj` per checkout.** Two consumers that build the same checkout with different lists restore it again each time, and must not build at the same moment. Give each its own worktree.
- **Folder names.** The .NET SDK cannot build a project in a folder with an escape such as `%20` in its name.
- **Target frameworks.** The .NET SDK of the consumer builds the source projects, so it must know their target frameworks.
- **`GeneratePathProperty`.** `$(PkgAcme_Core)` is empty: there is no package folder.
- **Cycles.** A repository whose package uses, through another repository, an older version of itself has no cycle between packages, but has one between projects. `da-monorepo skip` one of them.
- **References added by a second SDK** after the targets of `Microsoft.NET.Sdk` are not seen.
