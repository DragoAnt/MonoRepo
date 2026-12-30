# Work in worktrees

A task folder has its own copy of each repository the task changes, and one list above them: the same as [one list above your checkouts](./work-in-your-checkouts.md#one-list-above-the-repositories), for one task. Two tasks do not disturb each other, as long as each has a worktree of every repository it builds from source. A library that comes from your normal checkout is built there, in its `bin` and `obj`: do not build two tasks that share it at the same moment.

```mermaid
flowchart TB
    G["the global list:<br/>/src/Core and /src/Lib"]
    T["/work/task-15/.da-monorepo/Directory.MonoRepo.props<br/>lists Core"]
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
da-monorepo add --all --at .
da-monorepo dotnet build Shop
```

`Lib` stands between `Shop` and `Core`, and the task does not change it. It has to come from source too, or it brings the package of `Core`. Give it a worktree as well, or list your normal checkout of it: `da-monorepo add /src/Lib --at .`. With a [global list](./use-one-list-everywhere.md) that has `Lib`, as in the picture, there is nothing to do.

`--at .` puts the list into the task folder, above all of its worktrees, so each of them follows it. Build with `da-monorepo dotnet`: then a library outside the task folder follows it too.

**One repository is one source.** The tool knows a repository by owner and name in its `origin`. The worktree of `Core` replaces the global checkout of `Core` as a whole, whatever its folder is called.

## Keep the task apart

| You want | Do, in the task folder |
| --- | --- |
| only the worktrees of this folder, nothing from the global list | `da-monorepo clear --at .`, or `add --all --clear --at .` from the start ([case](../cases.md#3-a-task-folder-that-sees-only-itself)) |
| one of them as a package | `da-monorepo skip Acme.Lib --at .` |
| the switch on for this folder only | `da-monorepo enable --at .` |

## Clean up

Delete the worktrees with `git worktree remove`, then the folder. Nothing else knows about them.
