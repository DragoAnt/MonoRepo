# Changelog

## Unreleased

First version.

- `da-monorepo add`, `remove`, `sync`: the packages of a checkout, in a list per folder, `.monorepo/Directory.MonoRepo.props`, or for the whole machine.
- `da-monorepo dotnet`: any `dotnet` command with source projects instead of packages.
- `da-monorepo install`: the same for plain `dotnet` commands and IDEs, with `-p:DA_MonoRepoEnabled=true`.
- `skip`, `use`, `clear`, `attach`, `enable`: what a folder does differently.
- A project keeps the package where the source has no target framework for it.
- `da-monorepo pack`: packs the listed packages that a consumer uses, tests the consumer with exactly these files, and prints the order to push them in.
- One local folder, `.monorepo`, which hides itself from git.
- `status`, with `--json`.
- `slnx`: a second solution with the source projects, in `.monorepo`. Opened in an IDE or built, it takes the source; the original one keeps the packages.
