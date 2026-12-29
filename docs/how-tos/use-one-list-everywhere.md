# Use one list everywhere

You debug a library in many repositories, in different folders. One global list serves them all.

```mermaid
flowchart TB
    G["~/.dragoant/Directory.MonoRepo.props<br/>lists /src/Core"] --> A[/src/Shop/]
    G --> B[/clients/one/Portal/]
    G --> C[/clients/two/Api/]
```

```sh
da-monorepo add /src/Core --global
```

Then, in any repository:

```sh
da-monorepo dotnet build
```

## Leave the switch on

```sh
da-monorepo install
da-monorepo enable --global
```

Now plain `dotnet build` uses the source everywhere, and prints that it does. To turn it off for one repository, run `da-monorepo disable` in it; for one build, add `-p:DA_MonoRepoEnabled=false`; everywhere, `da-monorepo disable --global`.

A package that a repository gets only through another package is not switched by itself. The build warns with [`DAMR003`](../reference/codes.md#damr003) and prints the command that switches it.
