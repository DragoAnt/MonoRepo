# Cases

Nine situations from daily work, each with its folders, its commands and what the build takes. The repositories are `Common` (shared libraries), `Orders` and `Api` (services that use its packages) and `Shop`.

| You want to | Case |
| --- | --- |
| change a shared library and see it in two services | [1](#1-a-shared-library-and-the-services-that-use-it) |
| work on other repositories tomorrow | [2](#2-other-repositories-for-each-task) |
| have a folder for one task, with its own branches | [3](#3-a-task-folder-that-sees-only-itself) |
| work on two tasks at the same time | [4](#4-two-tasks-at-the-same-time) |
| see several repositories in one solution | [5](#5-several-repositories-in-one-solution) |
| debug a package in the IDE, and go back | [6](#6-debug-a-package-in-the-ide) |
| add a project without telling the tool | [7](#7-a-new-project) |
| publish what you changed | [8](#8-publish-the-chain) |
| turn it off | [9](#9-turn-it-off) |

## 1. A shared library and the services that use it

You fix a bug in `Common`. `Orders` and `Api` use its packages, and you want to see the fix in both before you publish anything.

```text
/src/
  .da-monorepo/          one list, for everything below
  Common/                makes Acme.Common.Data and Acme.Common.Utils
  Orders/                uses Acme.Common.Data
  Api/                   uses both, and Acme.Orders.Contracts
  …                      40 more repositories
```

```sh
cd /src
da-monorepo add --all --at .             # every git checkout here; once
da-monorepo only Common Orders --at .    # for this task

cd Orders && da-monorepo dotnet build
cd ../Api && da-monorepo dotnet build
```

```mermaid
flowchart LR
    subgraph src["from source"]
        C[Common]
        O[Orders]
    end
    A[Api] -->|project| C
    A -->|project| O
    O -->|project| C
    A -->|package| X[the other 40]
```

**Before you start, bring the checkouts up to date.** A checkout can be older than the package it replaces, and then members are missing. `only` tells you: *Common is 137 commits behind origin/main, as fetched last.*

`add --all` takes the checkouts that make a package and leaves the others out. You never name a package: MSBuild says which ones a checkout makes.

**`only` takes names of repositories or packages.** A repository is called as in its `origin`, `owner/name` or `group/team/name`, and the last part is enough. `add` prints the names in its first column.

## 2. Other repositories for each task

The list stays, the choice changes:

```sh
cd /src
da-monorepo only Common Orders --at .    # Monday
da-monorepo only Billing --at .          # Tuesday: replaces Monday's choice
da-monorepo status                       # what counts now, and what is listed but off
```

```mermaid
flowchart TB
    L["the list: 43 repositories"] --> M["Monday<br/>only Common Orders"]
    L --> T["Tuesday<br/>only Billing"]
    M --> MS["Common and Orders from source<br/>41 as packages"]
    T --> TS["Billing from source<br/>42 as packages"]
```

A repository that you did not choose stays a package, also when a chosen one uses it.

## 3. A task folder that sees only itself

A task changes `Common` and `Orders`. It gets a folder with a worktree of each, on a branch of its own. Nothing outside may get into it: not your normal checkouts, not another task, not the global list.

```text
/src/                        your normal checkouts, other branches
/wt/task-15/
  .da-monorepo/              the list of this task
  Common/                    worktree, branch task-15
  Orders/                    worktree, branch task-15
```

```sh
git -C /src/Common worktree add /wt/task-15/Common -b task-15
git -C /src/Orders worktree add /wt/task-15/Orders -b task-15

cd /wt/task-15
da-monorepo add --all --clear --at .
cd Orders && da-monorepo dotnet build
```

```mermaid
flowchart LR
    subgraph task["/wt/task-15"]
        O[Orders] -->|project| C[Common]
    end
    O -->|package| P[everything else]
    S["/src and the global list"] -. "--clear: not seen" .-x task
```

`--clear` works like `<clear />` in a `nuget.config`: no list above this folder counts, the global one neither. A repository that is not in the folder comes as a package.

## 4. Two tasks at the same time

Each task folder has its own worktrees, its own list and its own `bin` and `obj`. They do not know each other:

```text
/wt/
  task-15/  .da-monorepo/  Common/ (task-15)   Orders/ (task-15)
  task-16/  .da-monorepo/  Common/ (task-16)   Api/    (task-16)
```

Do the same as in [case 3](#3-a-task-folder-that-sees-only-itself) in each. When a task is done, `git worktree remove` its worktrees and delete the folder.

## 5. Several repositories in one solution

```sh
cd /wt/task-15
da-monorepo slnx --all --at .            # every checkout here

cd /src
da-monorepo slnx Common Orders Api --at .    # or by name
```

After an `only`, `--all` leaves out the repositories of which no package is chosen, and names them. One that makes no package stays.

Each repository keeps the structure of its own solution, with its folders, files and tests:

```text
/wt/task-15/.da-monorepo/task-15.da-monorepo.slnx
  Common/
    src/      Acme.Common.Data, Acme.Common.Utils
    tests/    Acme.Common.Tests
  Orders/
    src/      Orders.Host, Acme.Orders.Contracts
    tests/    Orders.Tests
```

It needs `da-monorepo install`, once per machine. Whatever is built from this solution takes the source, so a rename in `Common` changes `Orders` too, and all tests run in one window. The solutions of the repositories are not touched. After you added projects to one of them, write it again with the same command. Build settings of a solution, as a project that it does not build or a build order, are not taken over.

## 6. Debug a package in the IDE

```sh
da-monorepo install                      # once per machine, then restart the IDE
cd /src/Api
da-monorepo slnx Api.slnx
```

```mermaid
flowchart LR
    A["Api.slnx"] -->|open| P["packages, as your CI builds it"]
    B[".da-monorepo/Api.da-monorepo.slnx"] -->|open| S["source: set a breakpoint in Common"]
```

You choose by the solution you open. It has only the source projects that `Api` needs. To work on `Common` as well, with its folders and tests, write it with everything:

```sh
da-monorepo slnx Api.slnx --all
```

More: [Use an IDE](./how-tos/use-an-ide.md#only-what-is-needed-or-everything).

## 7. A new project

You add the project `Acme.Common.Json` to `Common`, or you switch `Common` to another branch. The next `da-monorepo dotnet …` sees that a solution or a project file changed and reads that repository again:

```text
da-monorepo: read again, because a solution or project changed: Common; new: Acme.Common.Json
```

A project that is in no solution of the repository is noticed only when it makes a listed package, or when the repository has no solution at its root; for others run `da-monorepo sync`.

Only the repositories that you chose are looked at, so a change elsewhere costs nothing. For a plain `dotnet build` or an IDE, run `da-monorepo sync --at <folder of the list>`.

## 8. Publish the chain

`Common` got a new version, `Orders` uses it. Before you publish, prove the packages:

```sh
cd /src/Api
da-monorepo pack
```

```mermaid
flowchart LR
    C["Common 2.1.0"] -->|packed first| T["Api is built and tested<br/>with exactly these files"]
    O["Orders 5.3.0"] -->|packed second| T
    T --> R["the order to publish:<br/>1. Common 2. Orders"]
```

It stops when `Orders` still asks for the old `Common`. When each repository publishes through its own CI, release them in this order. More: [Publish what you tested](./how-tos/publish-what-you-tested.md).

## 9. Turn it off

"Off" always means: the published packages, as without the tool.

| Off for | Do |
| --- | --- |
| one build | `dotnet build -p:DA_MonoRepoEnabled=false`; without `enable`, a plain `dotnet build` does the same |
| the IDE | open the original solution |
| one repository or package | `da-monorepo skip Common --at <folder of the list>`; `unskip` takes it back |
| all but a few | `da-monorepo only Orders --at <folder of the list>` |
| one repository that wants nothing from above | `da-monorepo clear` in it; `clear --undo` takes it back |
| a folder, for good | delete its `.da-monorepo` |
| the machine | `da-monorepo uninstall`, when you ran `install` |

Two that sound like "off" and are not:

- **`only --undo`** ends the choice, so *everything* that is listed comes from source again.
- **`disable`** ends what `enable` did, for plain `dotnet build` and the IDE. `da-monorepo dotnet` switches all the same. Only `DA_MonoRepoEnabled=false` in a project or its `Directory.Build.props` keeps that repository on packages, and the build says so.
