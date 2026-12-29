# Contributing

Issues and pull requests are welcome.

| Folder | What is in it |
| --- | --- |
| `src/DragoAnt.MonoRepo/msbuild/` | what runs inside a build. `DragoAnt.MonoRepo.Swap.targets` is the switch |
| `src/DragoAnt.MonoRepo/` | the tool that writes the files. It asks MSBuild for every fact about a project |
| `tests/` | builds of small checkouts, with a feed, a per-user MSBuild folder and a global file of their own |
| `skills/` | the agent skill, also printed by `da-monorepo skill` |

```sh
dotnet test --solution MonoRepo.slnx
```

A test that builds must fail without the change it is for. A new message has the shape of the ones in [docs/codes.md](./docs/codes.md), and a section there.
