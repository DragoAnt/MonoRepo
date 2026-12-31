# Compared with other tools

Several tools connect .NET repositories that share NuGet packages. They differ in one question: who changes, your files or the build.

```mermaid
flowchart TD
    Q{Where does the switch<br/>from package to project happen?} --> A[In your files]
    Q --> B[In the build]
    A --> A1["DNT, dotnet-references, dotnet-slnmerge,<br/>XRepo, ReferenceSwitcher:<br/>edit the csproj, and undo it later"]
    A --> A2["FlexRef:<br/>pairs of references in each csproj"]
    B --> B1["Monorepo.Tool:<br/>files in a folder above the repositories"]
    B --> B2["da-monorepo:<br/>MSBuild's per-user folder, or one command"]
```

Compared on **29 December 2026** with da-monorepo 0.2.0, from each project's page and source. Something is wrong or out of date? [Tell us](https://github.com/DragoAnt/MonoRepo/issues), and we correct it.

| Tool | Version, date | How it switches | Your files change | A chain of packages | Per folder or worktree | IDE | Agent skill | License |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **da-monorepo** | 0.2.0 | in memory, while MSBuild loads a project | no | yes | yes | any | yes | MIT |
| [Monorepo.Tool](https://github.com/awesome-net-dev/synthetic-monorepo) | 3.0.0, Apr 2026 | in memory, from `Directory.Build` files in a common parent folder; a repository with its own `Directory.Build.targets` is not reached | no | yes | no | any | no | MIT |
| [DNT](https://github.com/RicoSuter/DNT) | 3.1.4, Apr 2026 | rewrites references and the solution, and back | csproj, solution | what the solution holds | per solution | any | no | MIT |
| [dotnet-references](https://github.com/benmccallum/dotnet-references) | 2.1.1, Mar 2025 | rewrites references | csproj | what the folder holds | per folder | any | no | MIT |
| [dotnet-slnmerge](https://gitlab.com/dotnet-slnmerge/dotnet-slnmerge) | 0.8.0, Dec 2026 | adds project references and projects | csproj, solution | yes | per solution | any | no | MIT |
| [XRepo](https://github.com/andyalm/xrepo) | 2.0.0-beta05, Feb 2026 | adds project references and projects; learns from your builds which packages you make | csproj, solution | what the solution holds | per solution | any | no | MIT |
| [ReferenceSwitcher](https://github.com/tombiddulph/ReferenceSwitcher) | 0.1.6, Aug 2026 | replaces one reference at a time | csproj | by hand | per project | Rider | no | MIT |
| [FlexRef](https://github.com/mlidbom/Compze.Build.FlexRef) | 0.8.6, Dec 2026, archived | a pair of references; the open solution decides | csproj, props | what the solution holds | per solution | any | no | Apache-2.0 |

"What the solution holds": only the projects of the solution or folder the tool is given are switched.

## What people ask of such tools

Taken from the issues of the tools above, open or closed, with what da-monorepo does:

| The question | Asked in | Here |
| --- | --- | --- |
| Keep `PrivateAssets`, `Aliases` and conditions of the reference | [DNT 70](https://github.com/RicoSuter/DNT/issues/70), [DNT 127](https://github.com/RicoSuter/DNT/issues/127) | the reference is not rewritten, so nothing is lost |
| The packages use each other | [DNT 142](https://github.com/RicoSuter/DNT/issues/142) | the whole chain is switched |
| The reference is in an imported file | [DNT 107](https://github.com/RicoSuter/DNT/issues/107) | switched; MSBuild has read every import by then |
| The package name has another letter case | [DNT 175](https://github.com/RicoSuter/DNT/issues/175) | switched |
| No solution, only projects | [DNT 81](https://github.com/RicoSuter/DNT/issues/81), [DNT 115](https://github.com/RicoSuter/DNT/issues/115) | a solution is never needed |
| It breaks with a new Visual Studio | [DNT 178](https://github.com/RicoSuter/DNT/issues/178), [DNT 136](https://github.com/RicoSuter/DNT/issues/136) | it runs in the .NET SDK of your build; every SDK from 10 on is tested |
| Changed white space and line ends in the csproj | [DNT 166](https://github.com/RicoSuter/DNT/issues/166) | no file is written |
| Leave some packages out | [DNT 135](https://github.com/RicoSuter/DNT/issues/135) | `da-monorepo skip` |
| Per project instead of per machine | [NuLink 8](https://github.com/nwheels-io/NuLink/issues/8) | a list per folder, or one for the machine |
| A version that is not published yet | [NuLink 12](https://github.com/nwheels-io/NuLink/issues/12) | the version is not looked up |
| Release instead of Debug | [NuLink 5](https://github.com/nwheels-io/NuLink/issues/5) | the source is built in your configuration |
| Central package management | [slnmerge 26](https://gitlab.com/dotnet-slnmerge/dotnet-slnmerge/-/issues/26) | tested, also when only one side uses it |
| "Could not load file or assembly" after the switch | [slnmerge 20](https://gitlab.com/dotnet-slnmerge/dotnet-slnmerge/-/issues/20), [XRepo 9](https://github.com/andyalm/xrepo/issues/9) | the source gets an assembly version that is high enough |
| Parallel builds fail on locked files | [XRepo 5](https://github.com/andyalm/xrepo/issues/5) | one build graph, so MSBuild orders it |
| Content files that a package copies to the output | [slnmerge 25](https://gitlab.com/dotnet-slnmerge/dotnet-slnmerge/-/issues/25) | stays a package, and says why |
| `GeneratePathProperty` | [DNT 128](https://github.com/RicoSuter/DNT/issues/128) | not supported: there is no package folder |

## Choose another one when

- **you try a change once**: `dotnet pack` into a local folder that is a package source. No tool, but each try needs a new version, or a cleared cache, for every package of the chain.
- **you want to see the change in the csproj**, or commit it: DNT.
- **you work in Rider alone and switch one package now and then**: ReferenceSwitcher.
- **you want tab completion**, and edited project files are fine: XRepo.

## Like `go.work`, `npm link` and Cargo's `[patch]`

.NET has no such feature of its own; it is asked for in [NuGet/Home#13727](https://github.com/NuGet/Home/issues/13727) and [dotnet/sdk#1151](https://github.com/dotnet/sdk/issues/1151). `Directory.MonoRepo.props` is closest to Go's `go.work`: a local file above several repositories that says which modules come from the disk.
