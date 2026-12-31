# Changelog

## Unreleased

- A list works in a folder with an escape in its name, such as `my%20apps`. It was not read there, and nothing said so.
- A checkout that belongs to another user, as a mounted folder in a container, is an error with git's own advice (`safe.directory`). It was taken for a folder without a repository.
- `slnx` for several checkouts works at the root of a drive, a share or a disk.
- The package has its agent skill at `skills/dragoant-monorepo/` too, where tools look for it.

## 0.2.0 - 2026-12-31

**After the update run `da-monorepo install` again** if you use an IDE or plain `dotnet` commands: the installed switch is a copy.

- `slnx <solution>` has two modes. Without an option it adds only what the solution needs: the source of the packages its projects use, and everything that source references, also projects that make no package. With `--all` it adds the whole solutions of these repositories, with their folders, tests and files.
- An IDE builds only what is in the solution, and stopped with `CS0006` when a source project referenced one that makes no package. `slnx <solution>` adds such projects now.
- Your own properties in the list, with the condition `'$(DA_MonoRepoEnabled)'=='true'`, count in the solution that `slnx` writes too.
- No empty `lock` and `pack.lock` in `.da-monorepo` any more; the `lock` of 0.1.0 is deleted with the next change of the list, `pack.lock` with the next `pack`. Do not change one list, or run `pack` in one folder, with 0.1.0 and 0.2.0 at the same moment: they do not wait for each other.

## 0.1.0 - 2026-12-30

First stable version. What it does:

- `da-monorepo add`, `remove`, `sync`: the packages of a checkout, in a list per folder, `.da-monorepo/Directory.MonoRepo.props`, or for the whole machine.
- `da-monorepo dotnet`: any `dotnet` command with source projects instead of packages.
- `da-monorepo install`: the same for plain `dotnet` commands and IDEs, with `-p:DA_MonoRepoEnabled=true`.
- `skip`, `use`, `clear`, `attach`, `enable`: what a folder does differently.
- A project keeps the package where the source has no target framework for it.
- `da-monorepo pack`: packs the listed packages that a consumer uses, tests the consumer with exactly these files, and prints the order to push them in.
- One local folder, `.da-monorepo`, which hides itself from git.
- `status`, with `--json`.
- `slnx`: a second solution with the source projects, in `.da-monorepo`. Opened in an IDE or built, it takes the source; the original one keeps the packages.
- `add --all` lists every checkout of a folder, and `only` chooses among them for a task. `--clear` makes a task folder that sees only its own worktrees.
- `slnx --all`, or with checkouts: one solution for several repositories, with their folders and tests.
- A checkout whose solution or projects changed is read again when `da-monorepo dotnet` starts. One that cannot be read at the moment keeps its packages in the list and is tried again.
- Several `da-monorepo` commands at the same time wait for each other.
- It says when a checkout is behind its main branch, and after a failed build also when the .NET SDK is older than the source needs.

**From 0.1.0-beta.1:** everything local has one name now. Delete the old folders `.monorepo` and `~/.dragoant`, and run `add` again, `install` too when it was installed, and `slnx` for the second solution. **From 0.1.0-beta.3:** a repository is named by the whole path of its address, `group/team/name`. Run `sync` once for each list, with `--global` for the global one, and `only` or `skip` again where you used them; the short names still work. In `status --json` a problem is an object with a `code` and a `text`.
