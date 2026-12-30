# Choose your setup

Answer three questions: where the source is, who builds, and for which repositories.

```mermaid
flowchart TD
    A{Where do you change<br/>the library?} -->|in the branch I have open| B{For which<br/>repositories?}
    A -->|in a worktree for a task| W[Work in worktrees]
    B -->|the ones in one folder| C["Work in your checkouts<br/>one list above them"]
    B -->|every one on this machine| G[Use one list everywhere]
    C --> D{Who builds?}
    W --> D
    G --> D
    D -->|command line, script, agent| E["da-monorepo dotnet build<br/>nothing to install in MSBuild"]
    D -->|an IDE| F["da-monorepo install"]
    F --> H{See the source projects<br/>in the solution?}
    H -->|no| I["da-monorepo enable,<br/>open your solution as it is"]
    H -->|yes| J["da-monorepo slnx, open the second solution"]
```

| | Command line | IDE, with the source projects | IDE, your solution |
| --- | --- | --- | --- |
| **Your checkouts** | `add Core Lib --at .` in the folder above them | and `install`, `slnx Shop/Shop.slnx` | and `install`, `enable --at .` |
| **Worktrees** | `add Core --at .` in the task folder | and `install`, `slnx Shop/Shop.slnx` | and `install`, `enable --at .` |
| **Everywhere** | `add /src/Core --global` | and `install`, `slnx Shop.slnx` | and `install`, `enable --global` |

The command line is always `da-monorepo dotnet build` after that. An IDE column lists what you run in addition. With `slnx` the solution you open decides, so it is the one to start with. Each command has `da-monorepo` in front. The pages:

- [Work in your checkouts](./work-in-your-checkouts.md)
- [Work in worktrees](./work-in-worktrees.md)
- [Use one list everywhere](./use-one-list-everywhere.md)
- [Use an IDE](./use-an-ide.md)
