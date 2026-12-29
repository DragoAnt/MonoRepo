using System.Text.RegularExpressions;

namespace DragoAnt.MonoRepo.Tests;

/// <summary>Every .NET SDK from 10 on that this machine has: each must know the extension points the tool uses.</summary>
public sealed class SdkTests
{
    /// <summary>The newest of each major version.</summary>
    public static TheoryData<string> Sdks => [.. Regex.Matches(Workspace.Start(Path.GetTempPath(), "dotnet", ["--list-sdks"], []).Output, @"(?m)^(\d+)\.(\d+)\.(\d+) ")
        .Select(m => new Version(m.Value.Trim())).Where(v => v.Major >= 10).GroupBy(v => v.Major).Select(g => g.Max()!.ToString())];

    [Theory]
    [MemberData(nameof(Sdks))]
    public void The_switch_works_installed_and_not(string sdk)
    {
        using var feed = new Feed(sdk);
        using var w = new Workspace(feed);
        w.WriteApp("System.Console.WriteLine(Acme.Lib.Name + Acme.Generated.Name);", "Acme.Lib;Acme.Generator");
        Assert.Equal(sdk, w.Dotnet("app", "--version").Trim());
        w.Tool("app", "add", "../core", "../lib", "../tools", "--at", "..");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-sourcegenerator-source", w.RunApp());
        w.Dotnet("app", "build", "App");
        Assert.Equal("lib-package+core-packagegenerator-package", w.RunApp());

        Assert.Contains($"the .NET SDK {sdk} loads it", w.Tool("app", "install"));
        w.Dotnet("app", "build", "App", "-p:DA_MonoRepoEnabled=true");
        Assert.Equal("lib-source+core-sourcegenerator-source", w.RunApp());
    }
}
