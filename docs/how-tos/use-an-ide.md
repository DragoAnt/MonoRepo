# Use an IDE

An IDE starts its own builds, so the switch has to be where every build finds it.

## Switch it on

```sh
da-monorepo install
da-monorepo enable --at <folder above the repositories>
```

Restart the IDE. `install` is needed once per machine and after each update of the tool. `enable` writes the switch into the folder's file; use `--global` for the global one.

## Without the source projects in the solution

Open your solution as it is. The IDE builds the source projects, steps into them and shows their files when you go to a definition. This is enough to debug, and nothing has to be generated.

## With the source projects in the solution

To search and refactor across the repositories, you want the projects in the tree. Let the tool write a second solution:

```sh
da-monorepo slnx Shop.slnx
```

```mermaid
flowchart LR
    A["Shop.slnx<br/>not touched, in git"] --> T{{da-monorepo slnx}}
    L[Directory.MonoRepo.props] --> T
    T --> B["Shop.monorepo.slnx<br/>local, git does not see it"]
    B --> P["your projects<br/>+ folder monorepo with the source projects"]
```

Open `Shop.monorepo.slnx`. Run the command again after the list or the solution changed. Delete the file when you no longer need it.

## Go back

```sh
da-monorepo disable --at <the same folder>
```

`da-monorepo uninstall` removes the switch from MSBuild.
