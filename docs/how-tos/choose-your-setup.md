# Choose your setup

Answer three questions: where the source is, who builds, and for which repositories.

```mermaid
flowchart TD
    A{Where do you change<br/>the library?} -->|in the branch I have open| B{For which<br/>repositories?}
    A -->|in a worktree for a task| W[Work in worktrees]
    B -->|this one, or a few| C[Work in your checkouts]
    B -->|every one on this machine| G[Use one list everywhere]
    C --> D{Who builds?}
    W --> D
    G --> D
    D -->|command line, script, agent| E["da-monorepo dotnet build<br/>nothing to install in MSBuild"]
    D -->|an IDE| F["da-monorepo install, enable"]
    F --> H{See the source projects<br/>in the solution?}
    H -->|no| I[Open your solution as it is]
    H -->|yes| J["da-monorepo slnx, open the second solution"]
```

| | Command line | IDE, your solution | IDE, with the source projects |
| --- | --- | --- | --- |
| **Your checkouts** | `add ../Core`, `dotnet build` | and `install`, `enable --at ..` | and `slnx Shop.slnx` |
| **Worktrees** | `add Core --at .` in the task folder | and `install`, `enable --at .` | and `slnx Shop/Shop.slnx` |
| **Everywhere** | `add /src/Core --global` | and `install`, `enable --global` | and `slnx Shop.slnx` |

Each cell adds to the one on its left, and each command has `da-monorepo` in front. The pages:

- [Work in your checkouts](./work-in-your-checkouts.md)
- [Work in worktrees](./work-in-worktrees.md)
- [Use one list everywhere](./use-one-list-everywhere.md)
- [Use an IDE](./use-an-ide.md)
