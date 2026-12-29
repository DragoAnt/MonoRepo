# da-monorepo

Build .NET repositories against each other's source. `da-monorepo` turns a `PackageReference` into a `ProjectReference` while a build runs, and changes no file of a repository.

```mermaid
flowchart LR
    subgraph off["dotnet build"]
        direction LR
        S1[Shop] -->|package| L1[Acme.Lib] -->|package| C1[Acme.Core]
    end
    subgraph on["da-monorepo dotnet build"]
        direction LR
        S2[Shop] -->|project| L2[Lib checkout] -->|project| C2[Core checkout]
    end
```

## Start

- [Quickstart](./quickstart.md): from nothing to the first build against source.
- [Choose your setup](./how-tos/choose-your-setup.md): branch or worktree, command line or IDE, one repository or all.

## How-tos

| Page | For |
| --- | --- |
| [Work in your checkouts](./how-tos/work-in-your-checkouts.md) | the branches you have open, side by side |
| [Work in worktrees](./how-tos/work-in-worktrees.md) | a task folder with its own copy of each repository |
| [Use one list everywhere](./how-tos/use-one-list-everywhere.md) | the same source in every repository of the machine |
| [Use an IDE](./how-tos/use-an-ide.md) | Visual Studio, Rider or VS Code, with and without the source projects in the solution |
| [Give it to an AI agent](./how-tos/give-it-to-an-agent.md) | the agent skill, and what an agent should not do |

## Concepts and reference

| Page | What is in it |
| --- | --- |
| [How it works](./concepts/how-it-works.md) | the hook, the switch, the limits |
| [Commands](./reference/commands.md) | every command and exit code |
| [Files](./reference/files.md) | which file counts, the format, the properties |
| [Codes](./reference/codes.md) | every warning and error |
| [Troubleshooting](./troubleshooting.md) | what you see, why, what to do |
