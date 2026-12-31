# Quickstart

Change a library and see it in the repository that uses its package, without publishing anything. It takes about five minutes.

You need the .NET 10 SDK or later, on Windows, Linux or macOS, and two repositories with SDK-style projects next to each other ([all requirements](https://github.com/DragoAnt/MonoRepo#requirements)). Here `Shop` uses the package `Acme.Core`, and `Core` is its source:

```text
src/
  Core/     makes the package Acme.Core
  Shop/     uses it
```

## Build against the source

1. Install the tool:

   ```sh
   dotnet tool install --global DragoAnt.MonoRepo
   ```

2. In the folder above the two, list the checkout once. The tool asks MSBuild which packages it makes, and every repository below finds the list:

   ```sh
   cd src
   da-monorepo add Core --at .
   cd Shop
   ```

3. Build with `da-monorepo` in front:

   ```sh
   da-monorepo dotnet build
   ```

   The build says what it did:

   ```text
   MonoRepo: Shop (net10.0) is built with source projects instead of packages:
       Acme.Core -> /src/Core/Acme.Core/Acme.Core.csproj
   ```

4. Change something in `Core` and run step 3 again. `da-monorepo dotnet test` and `da-monorepo dotnet run` work the same way.

## Go back

`dotnet build` without the tool uses the package, unless you switched it on with `enable`. `git status` is clean in both repositories.

## Next

- [Cases](./cases.md): a task folder with worktrees, other repositories for each task, several repositories in one solution, and how to turn it off.
- [Choose your setup](./how-tos/choose-your-setup.md): command line or IDE, for one folder or the whole machine.
