# Work in worktrees

A task folder has its own copy of each repository the task changes, and one list above them: the same as [one list above your checkouts](./work-in-your-checkouts.md#one-list-above-the-repositories), for one task. Your normal checkouts stay as they are, and two tasks do not disturb each other.

```mermaid
flowchart TB
    G["~/.dragoant/Directory.MonoRepo.props<br/>lists /src/Core and /src/Lib"]
    T["/work/task-15/.monorepo/Directory.MonoRepo.props<br/>lists Core"]
    G -->|read first| T
    T --> S["/work/task-15/Shop"]
    S -->|project| C["/work/task-15/Core<br/>the worktree wins"]
    S -->|project| L["/src/Lib<br/>still from the global list"]
```

## Set it up

```sh
mkdir -p /work/task-15
git -C /src/Core worktree add /work/task-15/Core -b task-15
git -C /src/Shop worktree add /work/task-15/Shop -b task-15

cd /work/task-15
da-monorepo add Core --at .
da-monorepo dotnet build Shop
```

`Lib` stands between `Shop` and `Core`, and the task does not change it. It has to come from source too, or it brings the package of `Core`. List your normal checkout of it, once for the machine: `da-monorepo add /src/Lib --global`, or only here: `da-monorepo add /src/Lib --at .`.

`--at .` puts the list into the task folder, above all of its worktrees. So each of them follows it, whichever you build, also with a plain `dotnet build` once the tool is [installed](./use-an-ide.md).

**One repository is one source.** The tool knows a repository by owner and name in its `origin`. The worktree of `Core` replaces the global checkout of `Core` as a whole, whatever its folder is called.

## Keep the task apart

| You want | Do, in the task folder |
| --- | --- |
| no package from the global list | `da-monorepo clear --at .` |
| one of them as a package | `da-monorepo skip Acme.Lib --at .` |
| the switch on for this folder only | `da-monorepo enable --at .` |

## Clean up

Delete the worktrees with `git worktree remove`, then the folder. Nothing else knows about them.
