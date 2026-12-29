# Publish what you tested

A build from source ignores version numbers, and packages do not. So a chain that is green from source can still break as packages: a library asks for the old version of another one, or its version was never raised. `da-monorepo pack` finds that out before you publish.

```sh
cd Shop
da-monorepo pack
```

```mermaid
flowchart LR
    S["Core and Lib<br/>from source"] -->|pack, lowest first| P["Acme.Core 1.0.1<br/>Acme.Lib 1.0.1<br/>in .monorepo/"]
    P -->|build and test| T["Shop<br/>with these files"]
    T -->|green| O["the order<br/>to push them in"]
```

1. It finds the listed packages that `Shop` uses, directly or through each other, and packs them with the switch off, lowest first. Each one is built with the packages made before it.
2. It builds `Shop` and runs its tests with exactly these files. The csproj may still ask for the old versions; nothing in it changes.
3. It prints the files in the order to push them.

```text
Acme.Core 1.0.1 packed
Acme.Lib 1.0.1 packed
Building Shop.slnx with the packages
...
Push in this order, from C:\src\Shop\.monorepo
  Acme.Core.1.0.1.nupkg
  Acme.Lib.1.0.1.nupkg
Then ask for them in the consumers: Acme.Core 1.0.1, Acme.Lib 1.0.1
Proved with these files: Shop.slnx
```

## What stops it

| It says | Do |
| --- | --- |
| `Acme.Lib asks for Acme.Core 1.0.0, and the checkout makes 1.0.1` | raise the version of `Acme.Core` in `Lib`. NuGet would take the old one, and the bug would be back without a warning |
| `Acme.Core 1.0.0 is published already; the published one is used` | nothing, when you did not change `Core`. Otherwise raise its version: a feed never takes the same one twice |
| `is packed as 9999.0.0, a version that is never published` | the release tag decides the version of that repository. Say it: `--version Core=1.0.1` |
| `is left over from a build with source projects` | the `dotnet clean` that it names, then pack again |
| the build or a test of the consumer fails | fix it. From source it was green, so look at the versions and at what the package brings besides its assembly |

## More than one consumer

Name solutions or projects. The packages are made once, and every consumer is tested with them:

```sh
da-monorepo pack ../Shop/Shop.slnx ../Billing/Billing.slnx -o ../packages
```

`-o` names an empty folder. Without it the files are in `.monorepo` of the current folder, and git does not see it.

## What it does not do

- **It pushes nothing and raises no version.** Your release does that.
- **It does not touch your package cache.** The new packages are unpacked in `.monorepo/cache`, and everything else is read from your cache. After it, an IDE or a `--no-restore` build needs one ordinary restore.
- **A release that builds again makes other files.** When your CI packs from the tag, it proves the same code and the same versions, not the same bytes. Push the files from the folder when you want exactly those.
- **Package source mapping:** a `nuget.config` that allows a package from one source only refuses the new file, with `NU1100` or `NU1102`. Add the folder as a source there with a pattern for your packages, for the time of the test.
