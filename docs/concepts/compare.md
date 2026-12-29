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

As read on 29 December 2026, from each project's own page and source:

| Tool | How it switches | What changes in your repository | License |
| --- | --- | --- | --- |
| da-monorepo | in memory, while MSBuild loads a project | nothing | MIT |
| [Monorepo.Tool](https://github.com/awesome-net-dev/synthetic-monorepo) | in memory, by `Directory.Build` files in a common parent folder; a repository with its own `Directory.Build.targets` is not reached | nothing | MIT on nuget.org |
| [DNT](https://github.com/RicoSuter/DNT) | rewrites references and the solution, and back | csproj, solution | MIT |
| [dotnet-references](https://github.com/benmccallum/dotnet-references) | rewrites references | csproj | MIT |
| [dotnet-slnmerge](https://github.com/ahelper/dotnet-slnmerge) | adds project references and projects | csproj, solution | MIT |
| [XRepo](https://github.com/andyalm/xrepo) | adds project references and projects; learns from your builds which packages you make | csproj, solution | MIT |
| [ReferenceSwitcher](https://github.com/tombiddulph/ReferenceSwitcher) | Rider plugin, one reference at a time | csproj | MIT |
| [FlexRef](https://github.com/mlidbom/Compze.Build.FlexRef) | a pair of references; the open solution decides. Archived | csproj, props | Apache-2.0 |

## Choose another one when

- **you want to see the change in the csproj**, or commit it: DNT.
- **you work in Rider alone and switch one package now and then**: ReferenceSwitcher.
- **you want tab completion**, and edited project files are fine: XRepo.

## Like `go.work`, `npm link` and Cargo's `[patch]`

.NET has no such feature of its own; it is asked for in [NuGet/Home#13727](https://github.com/NuGet/Home/issues/13727) and [dotnet/sdk#1151](https://github.com/dotnet/sdk/issues/1151). `Directory.MonoRepo.props` is closest to Go's `go.work`: a local file above several repositories that says which modules come from the disk.
