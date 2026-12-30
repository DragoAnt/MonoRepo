# Codes

Every warning and error of `da-monorepo` in a build. `DAMR002` to `DAMR006` are one line: what is wrong, `Fix:` the change to make, `Or:` an alternative, how to silence it, and the address of its section here.

| Code | Severity | In short |
| --- | --- | --- |
| [`DAMR001`](#damr001) | warning | source projects are used; not a problem |
| [`DAMR002`](#damr002) | error | restored without the switch |
| [`DAMR003`](#damr003) | warning | a listed package is still used as a package |
| [`DAMR004`](#damr004) | error | packing what was built with source projects |
| [`DAMR005`](#damr005) | error | a newer version wrote the file |
| [`DAMR006`](#damr006) | error | two lists disagree about one package |

## DAMR001

**Source projects are used instead of packages**

`DAMR001` (warning): not a problem. The terminal logger prints no messages, so there the line about the switch is a warning. Any other logger gets it as a message without a code. The line `keeps packages, because the source has no target framework for it` has this code too: that package is not taken from source. It never becomes an error, also with `TreatWarningsAsErrors`.

**Silence:** `<NoWarn>$(NoWarn);DAMR001</NoWarn>`.

## DAMR002

**Restored without the switch**

`DAMR002` (error): the project was restored with the package, and is now built with the project.

**Fix:** build without `--no-restore`, or restore the way you build: `da-monorepo dotnet restore`, or `dotnet restore -p:DA_MonoRepoEnabled=true` when the tool is installed.

**Or:** the switch is on for this project, but not for a source project that brings the package. That happens when only this repository's `Directory.Build.props` sets it: `da-monorepo enable --at <folder above both>`.

This error cannot be silenced.

## DAMR003

**A listed package is still used as a package**

`DAMR003` (warning): the project does not reference the package itself. Another package brings it, or a project of a checkout where the package is not switched ([which file counts](./files.md#which-list-counts)).

**Fix:** when a project of another checkout brings it, switch that one on too: `da-monorepo dotnet`, or `da-monorepo enable --at <folder above both>`. When a package brings it that is not listed: `da-monorepo add <checkout of that package>`, or only this one: `da-monorepo attach <package> --to <project>`.

**Or:** `da-monorepo skip <package>` keeps the package here.

**Silence:** `<NoWarn>$(NoWarn);DAMR003</NoWarn>`.

## DAMR004

**Packing what was built with source projects**

`DAMR004` (error): the package would depend on versions that exist only on this machine. It counts every source project the build used, also one that another project of the repository brings. A plain `dotnet pack --no-build` after such a build is refused too: the build leaves a mark in `obj/`, and the next ordinary build or `dotnet clean` removes it.

**Fix:** `da-monorepo pack` packs the chain and tests it, or, for one project, `dotnet pack -p:DA_MonoRepoEnabled=false`, without `--no-build`.

This error cannot be silenced.

## DAMR005

**A newer version wrote the file**

`DAMR005` (error): a `Directory.MonoRepo.props` has a format or a kind of package that the installed version does not know.

**Fix:** `dotnet tool update --global DragoAnt.MonoRepo --prerelease`, then `da-monorepo install` when it is installed.

This error cannot be silenced.

## DAMR006

**Two lists disagree about one package**

`DAMR006` (error): this project takes a package, and a project it references was built with the source project of the same package. The build would be green, and the program would stop at the start with `FileNotFoundException`. It happens when a repository has a list of its own with `skip`, and the build starts somewhere else, or with a plain `dotnet build`: then each project follows the list nearest to itself.

**Fix:** `da-monorepo dotnet` in the folder of this project's list. The projects of the other checkouts follow that list then.

**Or:** `skip` the package in the list above both: `da-monorepo skip <package> --at <folder above both>`.

This error cannot be silenced.
