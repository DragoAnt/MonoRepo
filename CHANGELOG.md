# Changelog

## Unreleased

First version. Changes since 0.1.0-beta.1:

- **Breaking:** everything local has one name. The folder is `.da-monorepo`, the second solution `<name>.da-monorepo.slnx`, and the global list is in `.da-monorepo` in the local application data. Delete the old folders `.monorepo` and `~/.dragoant`, and run `add` again, `install` too when it was installed, and `slnx` for the second solution.
- `add --all` lists every checkout of a folder, and `only` chooses among them for a task. `--clear` makes a task folder that sees only its own worktrees.
- `slnx --all`, or with checkouts: one solution for several repositories, with their folders and tests.
- A checkout whose solution or projects changed is read again when `da-monorepo dotnet` starts. One that cannot be read at the moment keeps its packages in the list and is tried again.
- Several `da-monorepo` commands at the same time wait for each other.
- It says when a checkout is behind its main branch, and after a failed build also when the .NET SDK is older than the source needs.
- `sync` and `remove` find the list above by themselves. A list in a folder above the one of the global list counts too, and a comma in a path does not stop `pack`.

What it does:

- `da-monorepo add`, `remove`, `sync`: the packages of a checkout, in a list per folder, `.da-monorepo/Directory.MonoRepo.props`, or for the whole machine.
- `da-monorepo dotnet`: any `dotnet` command with source projects instead of packages.
- `da-monorepo install`: the same for plain `dotnet` commands and IDEs, with `-p:DA_MonoRepoEnabled=true`.
- `skip`, `use`, `clear`, `attach`, `enable`: what a folder does differently.
- A project keeps the package where the source has no target framework for it.
- `da-monorepo pack`: packs the listed packages that a consumer uses, tests the consumer with exactly these files, and prints the order to push them in.
- One local folder, `.da-monorepo`, which hides itself from git.
- `status`, with `--json`.
- `slnx`: a second solution with the source projects, in `.da-monorepo`. Opened in an IDE or built, it takes the source; the original one keeps the packages.
