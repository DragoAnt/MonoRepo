# Files

Everything local of a folder is in `.da-monorepo`. Git does not see it, because its `.gitignore` has the one rule `*`, which covers the `.gitignore` too.

| In `.da-monorepo` | What it is | Written by |
| --- | --- | --- |
| `Directory.MonoRepo.props` | the list: packages, and the projects that make them. MSBuild reads it in each build | `add` and the other commands that choose |
| `<name>.da-monorepo.slnx` | the solution with the source projects | `slnx` |
| `packages/` | what was packed and tested, and a package cache for that | `pack` |
| `lock`, `pack.lock` | empty; a command that changes the list, or a `pack`, holds it, and the next one waits | all that change the list; `pack` |
| `.gitignore` | hides the folder and itself | all of them |

Delete the folder, and the repository builds with packages only. `git clean -fdx` deletes it too; `git clean -fdx -e .da-monorepo` does not.

## Which list counts

For each project, in this order; the later one wins:

1. The global one: `.da-monorepo/Directory.MonoRepo.props` in the local application data of the user ([where](../how-tos/use-one-list-everywhere.md)).
2. Every `.da-monorepo/Directory.MonoRepo.props` above the project, from the top down.

A command changes one file: the one in the folder after `--at`, the global one with `--global`, otherwise the one in the root of the current git checkout.

**Projects of another checkout look above their own folder.** When `Shop/.da-monorepo/Directory.MonoRepo.props` lists `../Lib`, a project in `Lib` does not see that file. So:

- `da-monorepo dotnet` gives such a project the file of the folder you run it in. A project below that folder still finds a nearer file of its own.
- The solution that `da-monorepo slnx` wrote does the same with the file of its folder.
- For any other plain `dotnet build` or an IDE, put the file in a folder above all of them (`--at ..`), or use the global one. `add` prints a note when a checkout is outside the file's folder.

```mermaid
flowchart TB
    G["global file"] --> R["/src/.da-monorepo/Directory.MonoRepo.props"] --> S["/src/Shop/.da-monorepo/Directory.MonoRepo.props"] --> P["Shop.csproj<br/>the last one wins"]
```

An example with worktrees: [Work in worktrees](../how-tos/work-in-worktrees.md).

## The format

```xml
<Project>
  <ItemGroup Label="File">…</ItemGroup>             <!-- the number of the format -->
  <PropertyGroup Label="Above">…</PropertyGroup>   <!-- finds the next list up -->
  <Import Project="$(_DA_MonoRepoAbove)" Condition="'$(_DA_MonoRepoAbove)'!=''" />
  <PropertyGroup>
    <DA_MonoRepoEnabled>true</DA_MonoRepoEnabled>   <!-- enable, disable -->
  </PropertyGroup>
  <ItemGroup Label="Clear">…</ItemGroup>            <!-- clear -->
  <ItemGroup Label="Sources">                       <!-- add, remove -->
    <DA_MonoRepoSource Include="../../Core" Stamp="…" />  <!-- Stamp: how it was when it was read -->
  </ItemGroup>
  <ItemGroup Label="Packages">…</ItemGroup>         <!-- written again by add, remove and sync -->
  <ItemGroup Label="Use">…</ItemGroup>              <!-- use, unuse -->
  <ItemGroup Label="Only">…</ItemGroup>             <!-- only: marks the others with Off -->
  <ItemGroup Label="Skip">…</ItemGroup>             <!-- skip, unskip -->
  <ItemGroup Label="Attach">…</ItemGroup>           <!-- attach, detach -->
</Project>
```

It is an ordinary MSBuild file. The tool changes the labelled groups and the switch, and keeps everything else you write. A package by hand, in a group without a label, because `Packages` is written again:

```xml
<ItemGroup>
  <DA_MonoRepoPackage Include="Acme.Core" Path="$(MSBuildThisFileDirectory)../../Core/Acme.Core.csproj" />
</ItemGroup>
```

### Your own properties

A property in the list counts for builds with source projects, in every repository below it, and no repository changes. Use it for a check that was made for the projects of one repository and stops at a source project from another one:

```xml
<PropertyGroup Condition="'$(DA_MonoRepoEnabled)'=='true'">
  <AcmeAnalyzersRequired>false</AcmeAnalyzersRequired>
</PropertyGroup>
```

### What the tool writes

What it adds to a package it found:

| Attribute | Meaning |
| --- | --- |
| `Source` | the repository, by the path of its address: `owner/name`, `group/team/name`; `skip` and `only` use it |
| `Kind` | `Analyzer`: referenced as an analyzer; `WithAnalyzer`: a library that has analyzers too |
| `Brings` | `Build`: it has `build/` files, which are imported |
| `Keep` | why it stays a package |
| `Core`, `Standard`, `Framework` | the lowest target framework of each family the source has; a project that fits none of them keeps the package. Without any, it always fits |

## Properties

| Property | Value |
| --- | --- |
| `DA_MonoRepoEnabled` | `true` switches; `false` also skips reading the files |
| `DA_MonoRepoFile` | the file for projects outside its folder; projects below it use the nearest one. `da-monorepo dotnet` sets it |
| `DA_MonoRepoGlobalFile` | another place for the global file; as an environment variable, the tool reads it too |
| `DA_MonoRepoAssemblyVersion` | `keep` leaves the assembly version of source projects alone ([why it changes](../concepts/how-it-works.md#what-changes-in-a-build)) |
