# Contributing

Issues and pull requests are welcome, first ones too. For a larger change open an issue first, so that nobody works for nothing.

You need the .NET SDK 11, and git. Everything else comes with the restore.

| Folder | What is in it |
| --- | --- |
| `src/DragoAnt.MonoRepo/msbuild/` | what runs inside a build. `DragoAnt.MonoRepo.Swap.targets` is the switch |
| `src/DragoAnt.MonoRepo/` | the tool that writes the files. It asks MSBuild for every fact about a project |
| `tests/` | builds of small checkouts, with a feed, a per-user MSBuild folder and a global file of their own |
| `docs/` | the site, built with MkDocs Material: `docker run --rm -v "$PWD:/docs" squidfunk/mkdocs-material:9.7.7 build --strict` |
| `skills/` | the agent skill, also printed by `da-monorepo skill` |

```sh
dotnet test --solution MonoRepo.slnx
```

A test that builds must fail without the change it is for. A new message has the shape of the ones in [docs/reference/codes.md](./docs/reference/codes.md), and a section there.

## Where to change what

| You want | Look at |
| --- | --- |
| a reference switched in another way | `msbuild/DragoAnt.MonoRepo.Swap.targets`, `PackageKindTests.cs` |
| another kind of package from source | `msbuild/Describe.targets` finds the facts, `SourceScan.cs` decides, `LevelFile.cs` writes it down |
| a new command | `Program.cs` for its arguments and help, `Commands.cs`, `docs/reference/commands.md` |
| a new message | the `.targets` file, `docs/reference/codes.md`, the skill; a test fails until all three have it |
| which file wins | `msbuild/DragoAnt.MonoRepo.targets`, `NearerFileTests.cs`, `StartFolderTests.cs` |
