# Changelog

## Unreleased

First version. After 0.1.0-beta.1:

- **Breaking:** everything local has one name. The folder is `.da-monorepo`, the second solution `<name>.da-monorepo.slnx`, and the global list is in `.da-monorepo` in the local application data. Delete the old folders `.monorepo` and `~/.dragoant`, and run `add` again.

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
