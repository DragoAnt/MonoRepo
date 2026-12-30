# Work in your checkouts

You have the repositories side by side, each on the branch you work on. The build takes what is on the disk: the branch that is checked out, with your uncommitted changes.

```mermaid
flowchart LR
    F["/src/.da-monorepo/Directory.MonoRepo.props<br/>lists Core and Lib"] -.-> S
    F -.-> L
    S["Shop<br/>your branch"] -->|project| L["Lib<br/>your branch"] -->|project| C["Core<br/>your branch"]
```

## One list above the repositories

Put the list into the folder that holds the repositories. Every one of them finds it, as with a `nuget.config`:

```sh
cd /src
da-monorepo add Core Lib --at .

cd Shop
da-monorepo dotnet build
```

```text
/src/
  .da-monorepo/Directory.MonoRepo.props    the list
  Core/   Lib/   Shop/   Billing/       nothing new in them
```

List every checkout of the chain, once. `Billing` uses the same list without another command, and no clean-up of a repository deletes it.

## Another choice for each task

List everything once, and say for each task what comes from source. All other packages come from the feed:

```sh
cd /src
da-monorepo add --all --at .           # every checkout directly in /src

da-monorepo only Core Lib --at .       # this task
da-monorepo only Billing --at .        # the next one; it replaces the choice
da-monorepo only --undo --at .         # everything that is listed
```

A name is a package, or a source from the first column of what `add` prints; its last part is enough. `da-monorepo status` shows what is listed and switched off.

To have two tasks at the same time, give each a folder with [worktrees](./work-in-worktrees.md) and a list of its own.

| You want | Do |
| --- | --- |
| one package or repository off | `da-monorepo skip <name> --at .`; on again: `unskip` |
| only a few from source | `da-monorepo only <name>... --at .` |
| packages for one build | `dotnet build -p:DA_MonoRepoEnabled=false`, or open the original solution |
| nothing from source any more | delete the folder `.da-monorepo` |

## Something else in one repository

A repository can have a list of its own. The upper one is read first, and the nearer one changes it:

| You want, only in `Shop` | Do, in `Shop` |
| --- | --- |
| `Core` as a package, the rest from source | `da-monorepo skip Acme.Core` |
| one more checkout | `da-monorepo add ../Tax` |
| only some of what is listed above | `da-monorepo only Lib` |
| nothing from above | `da-monorepo clear` |

Build such a repository with `da-monorepo dotnet`, started in it: then `Lib` and `Core` follow the list of `Shop` too. With a plain `dotnet build` each project follows the list nearest to itself; when two disagree about a package, the build stops with [`DAMR006`](../reference/codes.md#damr006).

When the repositories are not side by side, a list in `Shop` alone does it too: `da-monorepo add /elsewhere/Core`. For all repositories of the machine: [Use one list everywhere](./use-one-list-everywhere.md).

## Build a solution

Any `dotnet` command takes your solution as it is. The source projects do not have to be in it:

```sh
da-monorepo dotnet build Shop.slnx -c Release
da-monorepo dotnet test Shop.slnx    # with Microsoft.Testing.Platform in global.json: test --solution Shop.slnx
```

## Change what is listed

| You want | Do, in the folder with the list |
| --- | --- |
| a project was added, renamed or moved in `Core` | `da-monorepo sync --at .` |
| one package from the feed after all | `da-monorepo skip Acme.Core --at .` |
| a checkout out of the list | `da-monorepo remove Core --at .` |

`da-monorepo status`, in any repository, shows which lists count there and in which order.

## Before you push

The build from source ignores version numbers, and the packages do not. So the last step is one with packages:

```sh
da-monorepo pack
```

It packs what you changed, tests `Shop` with exactly these files and prints the order to push them in: [Publish what you tested](./publish-what-you-tested.md).
