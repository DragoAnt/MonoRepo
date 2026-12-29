# Work in your checkouts

You have the repositories side by side, each on the branch you work on. The build takes what is on the disk: the branch that is checked out, with your uncommitted changes.

```mermaid
flowchart LR
    F["Shop/Directory.MonoRepo.props<br/>lists ../Lib and ../Core"] -.-> S
    S["Shop<br/>your branch"] -->|project| L["Lib<br/>your branch"] -->|project| C["Core<br/>your branch"]
```

## Build one repository against the others

```sh
cd Shop
da-monorepo add ../Core ../Lib
da-monorepo dotnet build
```

List every checkout of the chain. The file lands in the root of `Shop`, and git does not see it.

## Build a solution

Any `dotnet` command takes your solution as it is. The source projects do not have to be in it:

```sh
da-monorepo dotnet build Shop.slnx -c Release
da-monorepo dotnet test --solution Shop.slnx
```

## Change what is listed

| You want | Do |
| --- | --- |
| a project was added, renamed or moved in `Core` | `da-monorepo sync` |
| one package from the feed after all | `da-monorepo skip Acme.Core` |
| a checkout out of the list | `da-monorepo remove ../Core` |
| to see what counts | `da-monorepo status`, or `da-monorepo status Shop/Shop.csproj` |

## Before you push

The build from source ignores version numbers, and the packages do not. So the last step is one with packages:

1. Raise the version of each library you changed, and in every library above it the version of the package it asks for. When `Lib` still asks for the old `Core`, NuGet takes the old one and the bug is back, without a warning.
2. Publish in the order of the chain: `Core`, then `Lib`.
3. Run plain `dotnet test` in `Shop`. It uses the published packages, as your CI does.
