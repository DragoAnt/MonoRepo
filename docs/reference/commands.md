# Commands

`da-monorepo --help` prints the same list. `<command> --help` does too.

## Which packages

| Command | What it does |
| --- | --- |
| `add <checkout>...` | lists the packages of a checkout, or of one project file |
| `add --all [<folder>]` | lists every git checkout that is directly in a folder, by default the one of the list, and makes a package |
| `add … --clear` | the same, and nothing listed above counts, the global list neither |
| `remove <checkout>...` | takes a checkout out again |
| `sync` | reads the listed checkouts again; `da-monorepo dotnet` does it by itself for one whose solution or projects changed |
| `skip <package or repository>...` | keeps a package, or every package of a repository, as a package here |
| `unskip <package or repository>...` | undoes `skip` |
| `only <package or repository>...` | of everything listed, takes only these from source; the next `only` replaces the choice, and so does one in a nearer list; `only --undo` takes all again |
| `use <package>...` | takes a package from source although it brings more than its assembly |
| `unuse <package>...` | undoes `use` |
| `attach <package> --to <project>` | gives a project the source of a package that only another package brings |
| `detach <package> --to <project>` | undoes `attach` |
| `clear` | ignores the packages listed above this folder, the global ones too; `clear --undo` reads them again |

## Build

| Command | What it does |
| --- | --- |
| `dotnet <arguments>...` | runs `dotnet` with the switch on; needs no install |
| `install` | puts the switch into MSBuild's per-user folder, for plain `dotnet` commands and IDEs |
| `uninstall` | removes it |
| `enable` | writes the switch into the file of a folder |
| `disable` | writes it off |

## Publish

| Command | What it does |
| --- | --- |
| `pack [<consumer>...]` | packs the listed packages that a solution or project uses, lowest first, then builds and tests it with exactly these files, and prints the order to push them in ([how](../how-tos/publish-what-you-tested.md)) |
| `-o <folder>`, `--output` | a new or empty folder for the packages; default: `.da-monorepo/packages` beside the list |
| `--version <checkout or package>=<version>` | what it will be released as, where a tag decides that; can be repeated |

## See

| Command | What it does |
| --- | --- |
| `status [<folder or project>]` | what is listed, by which files, and what is wrong; `--json` for a program: `format` is 1, and each of the `problems` has a `code` that stays and a `text` for people |
| `slnx <solution> [--all]` | writes `.da-monorepo/<name>.da-monorepo.slnx`: the solution and the source projects it needs, or with `--all` the whole solutions these are in, with folders, tests and files; with `install`, opening or building it switches to the source |
| `slnx <checkout>...`, `slnx --all` | one solution for several checkouts, each with its folders and tests, in `.da-monorepo` of the folder after `--at`. After an `only`, `--all` leaves out the checkouts that make packages of which none is chosen, and names them; one that makes no package stays |
| `skill` | prints the agent skill |

## Which list a command changes

| Option | File |
| --- | --- |
| none | the one in the root of the current git checkout |
| `--at <folder>` | the one in that folder |
| `--global` | the global one; not for `clear`, `slnx` and `add --all` without a folder |

Without an option, `sync`, `remove`, `unskip` and the others that take something back use the nearest list above when the checkout has none.

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | done |
| 1 | failed, `sync` could not read a checkout that is there, `status` found a problem, or `pack` did not prove the packages |
| 2 | wrong arguments |

`da-monorepo dotnet` returns the exit code of `dotnet`.
