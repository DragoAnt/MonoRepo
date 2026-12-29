# Changelog

## Unreleased

First version.

- `da-monorepo add`, `remove`, `sync`: the packages of a checkout, in a `Directory.MonoRepo.props` per folder or for the whole machine.
- `da-monorepo dotnet`: any `dotnet` command with source projects instead of packages.
- `da-monorepo install`: the same for plain `dotnet` commands and IDEs, with `-p:DA_MonoRepoEnabled=true`.
- `skip`, `use`, `clear`, `attach`, `enable`: what a folder does differently.
- `status`, with `--json`.
- `slnx`: a second solution for an IDE, only when asked.
