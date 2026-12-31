# Use one list everywhere

You debug a library in many repositories, in different folders. One global list serves them all.

```mermaid
flowchart TB
    G["global list: /src/Core"] --> A["/src/Shop"]
    G --> B["/clients/one/Portal"]
    G --> C["/clients/two/Api"]
```

```sh
da-monorepo add /src/Core --global
```

It is the same folder, `.da-monorepo`, in the local application data of the user:

| System | Place |
| --- | --- |
| Windows | `%LOCALAPPDATA%\.da-monorepo` |
| Linux | `~/.local/share/.da-monorepo`, or below `$XDG_DATA_HOME` when that is set |
| macOS | `~/Library/Application Support/.da-monorepo` |

The first `--global` creates it. The environment variable `DA_MonoRepoGlobalFile` names another place. The tool then leaves the other files of that folder alone, and holds an empty `<file>.lock` beside the list while it changes it.

When all repositories are below one folder, a [list in that folder](./work-in-your-checkouts.md#one-list-above-the-repositories) is enough.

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
