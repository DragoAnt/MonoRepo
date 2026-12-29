# Files and folders

`Directory.MonoRepo.props` lists packages and the projects that make them. `da-monorepo` writes it, MSBuild reads it.

## Which file counts

For each project, in this order; the later one wins:

1. The global file, `~/.dragoant/Directory.MonoRepo.props`.
2. Every `Directory.MonoRepo.props` above the project, from the top down.

A command changes one file: the one in the folder after `--at`, the global one with `--global`, otherwise the one in the root of the current git checkout.

**Projects of another checkout look above their own folder.** When `Shop/Directory.MonoRepo.props` lists `../Lib`, a project in `Lib` does not see that file. So:

- `da-monorepo dotnet` gives such a project the file of the folder you run it in. A project below that folder still finds a nearer file of its own.
- For a plain `dotnet build` or an IDE, put the file in a folder above all of them (`--at ..`), or use the global one. `add` prints a note when a checkout is outside the file's folder.

## Worktrees

A folder per task, with a worktree of each repository the task changes:

```sh
cd /work/task-15          # has the worktrees Shop and Core
da-monorepo add Core --at .
da-monorepo dotnet build Shop
```

`Core` comes from the worktree. What the global file lists besides `Core` still counts. The same repository is recognised by owner and name in the address of its `origin`, so all packages of the other checkout are replaced, also when the folder has another name. To use the packages of the task's folder alone: `da-monorepo clear --at .`.

## The format

```xml
<Project>
  <PropertyGroup Label="Above">…</PropertyGroup>   <!-- finds the next file up -->
  <Import Project="$(_DA_MonoRepoAbove)" Condition="'$(_DA_MonoRepoAbove)'!=''" />
  <PropertyGroup>
    <DA_MonoRepoEnabled>true</DA_MonoRepoEnabled>   <!-- enable, disable -->
  </PropertyGroup>
  <ItemGroup Label="Clear">…</ItemGroup>            <!-- clear -->
  <ItemGroup Label="Sources">                       <!-- add, remove -->
    <DA_MonoRepoSource Include="../Core" />
  </ItemGroup>
  <ItemGroup Label="Packages">…</ItemGroup>         <!-- written again by add, remove and sync -->
  <ItemGroup Label="Use">…</ItemGroup>              <!-- use, unuse -->
  <ItemGroup Label="Skip">…</ItemGroup>             <!-- skip, unskip -->
  <ItemGroup Label="Attach">…</ItemGroup>           <!-- attach, detach -->
</Project>
```

It is an ordinary MSBuild file. The tool changes the labelled groups and the switch, and keeps everything else you write. A package by hand:

```xml
<ItemGroup>
  <DA_MonoRepoPackage Include="Acme.Core" Path="$(MSBuildThisFileDirectory)../Core/Acme.Core.csproj" />
</ItemGroup>
```

## Properties

| Property | Value |
| --- | --- |
| `DA_MonoRepoEnabled` | `true` switches; `false` also skips reading the files |
| `DA_MonoRepoFile` | the file for projects outside its folder; projects below it use the nearest one. `da-monorepo dotnet` sets it |
| `DA_MonoRepoGlobalFile` | another place for the global file; as an environment variable, the tool reads it too |
| `DA_MonoRepoAssemblyVersion` | `keep` leaves the assembly version of source projects alone ([why it changes](./how-it-works.md#what-changes-in-a-build)) |
