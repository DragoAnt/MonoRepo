# Use an IDE

You choose by the solution you open: the original one uses the packages, the second one the source.

## Once per machine

```sh
da-monorepo install
```

Restart the IDE after it. Run it again after an update of the tool.

## Once per solution

```sh
cd Shop
da-monorepo add ../Core ../Lib
da-monorepo slnx Shop.slnx
```

```mermaid
flowchart LR
    A["Shop.slnx<br/>not touched, in git"] -->|open it| P["Shop with the packages"]
    B[".monorepo/Shop.monorepo.slnx<br/>local, git does not see it"] -->|open it| S["Shop with the source of Lib and Core,<br/>both in the tree"]
```

`.monorepo/Shop.monorepo.slnx` is `Shop.slnx` plus the source projects, in a solution folder `.monorepo`. It is the switch as well: whatever is built from it, in an IDE or with `dotnet build`, takes the source. Search, rename and debug go across the repositories.

**How it switches.** Nothing in the file says so. MSBuild tells every project the name of the solution it is built from (`SolutionFileName`), and the part that `install` added switches when that name ends with `.monorepo.slnx`. `-p:DA_MonoRepoEnabled=false` still has the last word. It works for every target framework, and for `build`, `restore`, `test` and `-graph` of the solution. A project that is built alone, `dotnet build Shop/Shop.csproj`, belongs to no solution and takes the packages; there, use `da-monorepo dotnet build`.

**How git does not see it.** The folder `.monorepo` has a `.gitignore` with one line, `*`, which hides the folder and itself. Your repository's `.gitignore` stays as it is. `git clean -fd`, `git stash -u` and `git reset --hard` leave the local files alone. `git clean -fdx` deletes every ignored file, these too: add `-e .monorepo -e Directory.MonoRepo.props`, or keep the list above the repository (`add ... --at ..`), and run `slnx` again.

Run `da-monorepo slnx Shop.slnx` again after the list or the solution changed. Delete the file when you no longer need it.

**Going back and forth:** the IDE restores by itself when you open the other solution. Wait for that before you build. A build that was faster fails once, with `DAMR002` or a missing namespace; build again.

**A project that uses `$(SolutionDir)`** gets the folder `.monorepo` from the second solution. Use `$(MSBuildThisFileDirectory)` in a `Directory.Build.props` instead.

## Without a second solution

To have the source in every solution of a folder, switch the folder on:

```sh
da-monorepo enable --at <folder above the repositories>
```

The IDE builds the source projects, steps into them and shows their files when you go to a definition, but they are not in the tree. `da-monorepo disable --at <the same folder>` goes back.

## Why not a configuration, like Debug_MonoRepo

- The compiler and the .NET SDK know `Debug` by its name. In a configuration with another name `#if DEBUG` is false and the code is optimized.
- It has to be in the solution and the projects, so in files that everybody shares.
- The references change with it while the solution is open, and the first build can run before the restore.

## Tried with

Visual Studio 2022 (17.14) and the engine of Rider (JetBrains Inspect Code 2026.1), both on Windows. Something else in your IDE? [Tell us](https://github.com/DragoAnt/MonoRepo/issues).
