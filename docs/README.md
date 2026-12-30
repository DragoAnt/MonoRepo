# da-monorepo

Cross-repository development for .NET, for AI agents and people. `da-monorepo` switches a NuGet `PackageReference` to a local `ProjectReference` while a build runs, and changes no file of a repository.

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
- [Cases](./cases.md): nine situations from daily work, with folders and commands. The fastest way to find yours.
- [Choose your setup](./how-tos/choose-your-setup.md): branch or worktree, command line or IDE, one repository or all.

## How-tos

| Page | For |
| --- | --- |
| [Give it to an AI agent](./how-tos/give-it-to-an-agent.md) | the agent skill, and what an agent should not do |
| [Work in your checkouts](./how-tos/work-in-your-checkouts.md) | the branches you have open, side by side |
| [Work in worktrees](./how-tos/work-in-worktrees.md) | a task folder with its own copy of each repository |
| [Use one list everywhere](./how-tos/use-one-list-everywhere.md) | the same source in every repository of the machine |
| [Use an IDE](./how-tos/use-an-ide.md) | Visual Studio, Rider or VS Code, with and without the source projects in the solution |
| [Publish what you tested](./how-tos/publish-what-you-tested.md) | the last step: the packages, tested in the consumer before anybody gets them |

## Concepts and reference

| Page | What is in it |
| --- | --- |
| [How it works](./concepts/how-it-works.md) | the hook, the switch, the limits |
| [Compared with other tools](./concepts/compare.md) | DNT, XRepo, dotnet-slnmerge and others |
| [Commands](./reference/commands.md) | every command and exit code |
| [Files](./reference/files.md) | which file counts, the format, the properties |
| [Codes](./reference/codes.md) | every warning and error |
| [Troubleshooting](./troubleshooting.md) | what you see, why, what to do |
