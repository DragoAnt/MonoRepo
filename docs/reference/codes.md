# Codes

Every warning and error of `da-monorepo` in a build. `DAMR002` to `DAMR005` are one line: what is wrong, `Fix:` the change to make, `Or:` an alternative, how to silence it, and the address of its section here.

| Code | Severity | In short |
| --- | --- | --- |
| [`DAMR001`](#damr001) | warning | source projects are used; not a problem |
| [`DAMR002`](#damr002) | error | restored without the switch |
| [`DAMR003`](#damr003) | warning | a listed package is still used as a package |
| [`DAMR004`](#damr004) | error | packing with the switch on |
| [`DAMR005`](#damr005) | error | a newer version wrote the file |

## DAMR001

**Source projects are used instead of packages**

`DAMR001` (warning): not a problem. The terminal logger prints no messages, so there the line about the switch is a warning. Any other logger gets it as a message without a code. It never becomes an error, also with `TreatWarningsAsErrors`.

**Silence:** `<NoWarn>$(NoWarn);DAMR001</NoWarn>`.

## DAMR002

**Restored without the switch**

`DAMR002` (error): the project was restored with the package, and is now built with the project.

**Fix:** build without `--no-restore`, or restore the way you build: `da-monorepo dotnet restore`, or `dotnet restore -p:DA_MonoRepoEnabled=true` when the tool is installed.

**Or:** the switch is on for this project, but not for a source project that brings the package. That happens when only this repository's `Directory.Build.props` sets it: `da-monorepo enable --at <folder above both>`.

This error cannot be silenced.

## DAMR003

**A listed package is still used as a package**

`DAMR003` (warning): the project does not reference the package itself. Another package brings it, or a project of a checkout where the package is not switched ([which file counts](./files.md#which-file-counts)).

**Fix:** when a project of another checkout brings it, switch that one on too: `da-monorepo dotnet`, or `da-monorepo enable --at <folder above both>`. When a package brings it that is not listed: `da-monorepo add <checkout of that package>`, or only this one: `da-monorepo attach <package> --to <project>`.

**Or:** `da-monorepo skip <package>` keeps the package here.

**Silence:** `<NoWarn>$(NoWarn);DAMR003</NoWarn>`.

## DAMR004

**Packing with the switch on**

`DAMR004` (error): the package would depend on versions that exist only on this machine.

**Fix:** `da-monorepo pack` packs the chain and tests it, or, for one project, `dotnet pack -p:DA_MonoRepoEnabled=false`.

This error cannot be silenced.

## DAMR005

**A newer version wrote the file**

`DAMR005` (error): a `Directory.MonoRepo.props` has a format or a kind of package that the installed version does not know.

**Fix:** `dotnet tool update --global DragoAnt.MonoRepo`, then `da-monorepo install` when it is installed.

This error cannot be silenced.
