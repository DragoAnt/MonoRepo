# How it works

## How it gets into a build

MSBuild has a property for this, `AfterMicrosoftNETSdkTargets`: a file imported at the end of every SDK-style project, after its `Directory.Build.targets`.

- `da-monorepo dotnet` sets it as an environment variable of that one command, after what is there already.
- `da-monorepo install` puts a small file into MSBuild's per-user folder (`%LOCALAPPDATA%\Microsoft\MSBuild` on Windows, `~/.local/share/Microsoft/MSBuild` on Linux, `~/Library/Application Support/Microsoft/MSBuild` on macOS) that sets it for every build. `da-monorepo uninstall` removes it. It carries the version that wrote it: after an update of the tool, `status` says that it is outdated, and `install` writes it again. `install` also checks that your .NET SDK loads it.

```mermaid
flowchart TD
    A[MSBuild loads a project] --> B["per-user folder: DragoAnt.MonoRepo.props<br/>sets AfterMicrosoftNETSdkTargets"]
    B --> C["Directory.Build.props, the csproj, the SDK,<br/>Directory.Build.targets"]
    C --> D[DragoAnt.MonoRepo.targets, last]
    D --> E["read the lists: the global file,<br/>then from the top folder down"]
    E --> F{DA_MonoRepoEnabled<br/>is true?}
    F -->|no| G[nothing changes]
    F -->|yes| H["each listed package: PackageReference out,<br/>ProjectReference in"]
    H --> I[MSBuild loads the source project]
    I -->|the same way| A
    H --> J[restore, build, test]
```

The switch happens while a project is evaluated, so restore, build, test, run and an IDE see the same references. A source project goes through the same steps, and that is how a chain works.

## What it relies on

| Extension point | Whose | Known since |
| --- | --- | --- |
| `Imports/Microsoft.Common.props/ImportAfter` in the per-user folder | MSBuild, imported by `Microsoft.Common.props` | in every .NET SDK tested, and in Visual Studio |
| `AfterMicrosoftNETSdkTargets` | the .NET SDK; .NET MAUI and the Apple workloads use it too | in every .NET SDK tested; Microsoft has no page about it |

The tests build a chain with each .NET SDK from 10 on, with and without the install. If a future SDK drops one of the two, those tests and `da-monorepo status` say so. `da-monorepo dotnet` does not need the first one.

## What changes in a build

| With the switch on | Why |
| --- | --- |
| the `PackageReference` is removed, a `ProjectReference` takes its `PrivateAssets`, `IncludeAssets`, `ExcludeAssets` and `Aliases` | the switch itself |
| every assembly the package has in `analyzers/` goes to the compiler: generator, analyzer, code fixer, their helpers | its package does the same |
| the `build/` files of the source are imported through `obj/`, as NuGet does | options such as `CompilerVisibleProperty` reach the generator |
| the lock file is `obj/da-monorepo.packages.lock.json`, and locked mode is off | the committed one stays as it is. This holds for every project of the build, so do not use a build with the switch on to check locked mode |
| the assembly version of a source project is `9999.0.0.0`, unless the project sets one | .NET refuses an assembly older than the one a package was compiled against, and a checkout often builds as `1.0.0` |
| `dotnet pack` is an error, and packing during a build is off | the package would depend on versions nobody else has |
| projects outside the solution get the solution's configuration | MSBuild would build them as Debug in a Release build |

Switching on or off changes `obj`, so the next build restores. `dotnet build` does that by itself.

## Limits

- **What a project cannot bring.** A package with content files, native files, more assemblies than its own, build files per target framework or a `.nuspec` file stays a package, and so does an MSBuild SDK. `add` says which and why. `da-monorepo use <package>` takes the project all the same.
- **Packages behind packages.** `Shop` uses the package `Acme.Lib`, and only `Acme.Core` is a source: nothing in `Shop` references `Acme.Core`, so there is nothing to switch. The build warns with [`DAMR003`](../reference/codes.md#damr003); `da-monorepo attach Acme.Core --to Shop` adds the reference.
- **One `obj` per checkout.** Two consumers that build the same checkout with different lists restore it again each time, and must not build at the same moment. Give each its own worktree.
- **Files that a target packs.** Which files a project packs is read without running its targets. A project whose own target adds a generator or another assembly while it is packed is listed as if it had none. `add` prints a note when the project uses `TargetsForTfmSpecificContentInPackage`; any other target is not seen. `da-monorepo skip` such a package.
- **Lock files** stay as they are, except in a repository that sets `CustomAfterMicrosoftCommonCrossTargetingTargets` itself: there the lock file of a project with several target frameworks is written again.
- **Folder names.** The .NET SDK cannot build a project in a folder with an escape such as `%20` in its name, and MSBuild cannot use a list below a folder with `;` or `@(` in its name; `add` refuses that.
- **A checkout that is gone.** When the project of a listed package does not exist any more, the package is used. The build does not say so; `da-monorepo status` does.
- **Target frameworks.** A project whose target framework the source does not have keeps the package, and the build says so. The .NET SDK of the consumer builds the source, so it must know the source's frameworks.
- **`GeneratePathProperty`.** `$(PkgAcme_Core)` is empty: there is no package folder.
- **Cycles.** A repository whose package uses, through another repository, an older version of itself has no cycle between packages, but has one between projects. `da-monorepo skip` one of them.
- **References added by a second SDK** after the targets of `Microsoft.NET.Sdk` are not seen.
