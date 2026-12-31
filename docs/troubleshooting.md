# Troubleshooting

Start with `da-monorepo status <project>`: it shows the files that count, the packages they list, what this project uses, and the problems. For the reason behind a single build, add `-v:detailed` (`da-monorepo dotnet build -v:detailed`) or write a binary log (`-bl`), and look for `MonoRepo:`: it names the files that were read, what is listed but not referenced, and what stays a package.

| You see | Why | Do |
| --- | --- | --- |
| no line `MonoRepo: …` in the build | nothing was switched, or the verbosity is quiet: `-v q`, `dotnet run`, `dotnet test` | `da-monorepo status <project>` |
| the package is still used, with a [`DAMR003`](./reference/codes.md#damr003) | another package or project brings it | the command after `Fix:` |
| [`DAMR002`](./reference/codes.md#damr002) | the restore was made without the switch | build without `--no-restore` |
| [`DAMR004`](./reference/codes.md#damr004) | packing with the switch on | `da-monorepo pack`, or one project with `-p:DA_MonoRepoEnabled=false` |
| [`DAMR006`](./reference/codes.md#damr006) | a repository skips a package that another project takes from source | `da-monorepo dotnet`, started in that repository |
| a member is missing in a source project, or in the code that uses it | the checkout is older than the package it replaces; after a failed build the tool says how many commits | `git fetch`, then move the checkout, or use a worktree of the current branch |
| `CS0106`, or other syntax errors in a library that builds by itself | the .NET SDK of the consumer is too old for its code; the folder you build in decides it | start the build in the folder of the list: `da-monorepo dotnet build Shop/Shop.slnx` |
| `NU1605`, a package downgrade | the source uses newer packages than the consumer | raise them in the consumer; the next release of the library needs it as well |
| a check of the consumer stops at a source project | it was made for the projects of one repository | [your own property in the list](./reference/files.md#your-own-properties) |
| green from source, broken with the packages | a library asks for the old version of another one, or a version was not raised | [`da-monorepo pack`](./how-tos/publish-what-you-tested.md) finds it before you publish |
| the first library is source, the next one a package | only one repository's `Directory.Build.props` has the switch | `da-monorepo dotnet`, or `da-monorepo enable --at <folder above both>` |
| "keeps packages, because the source has no target framework for it" | the library was built for newer frameworks than this project has | nothing, or add the framework to the library and run `da-monorepo sync` |
| on macOS, a `dotnet` command ends with exit code 1 and prints nothing | seen with .NET 11 when several commands run at the same time and the MSBuild server is on, its default; the reason is not known yet | `export DOTNET_CLI_USE_MSBUILD_SERVER=false`, or run it again |
| `CS0103` or `CS0246` for a library, right after a build with source projects | `dotnet build --no-restore` still has the restore of the other build | `dotnet build`, with its restore |
| `CS2012`, a file of a library is used by another process | two builds compile the same checkout at the same time | one after the other, or a worktree for each of them |
| `NU1201` | the list is older than the target frameworks of the source | `da-monorepo sync` |
| `NETSDK1045` | the .NET SDK of the consumer does not know a target framework of the source | a newer SDK in the consumer's `global.json` |
| `NU1108` or `MSB4006` | the projects form a cycle that the packages do not | `da-monorepo skip` one of them |
| "stays a package" in the output of `add` | it brings more than its assembly | [the limits](./concepts/how-it-works.md#limits); `da-monorepo use <package>` takes it all the same |
| `CS0006`, a file of a source project is missing, only in an IDE | the solution lacks a project: a reference is new, or 0.1.0 wrote the solution | write it again: `da-monorepo slnx <solution>`, with `--all` if you used it. A solution for several checkouts has what their own solutions have: add the project there |
| an IDE does not switch | it needs the installed switch, and a restart | [Use an IDE](./how-tos/use-an-ide.md) |
