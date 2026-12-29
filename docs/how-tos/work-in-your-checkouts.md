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

Run plain `dotnet build` once. It uses the published packages, as your CI does. When it fails because the change in the library is not published yet, publish the library first.
