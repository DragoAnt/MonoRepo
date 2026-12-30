using System.Text.Json;

namespace DragoAnt.MonoRepo.Tests;

/// <summary>Everything is listed once, and each task takes a part of it from source.</summary>
public sealed class ChooseTests(Feed feed)
{
    [Fact]
    public void All_checkouts_of_a_folder_are_listed_and_only_chooses_among_them_again_and_again()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("docs/readme.md", "no project");
        w.Write("tests-only/T/T.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net$(NETCoreAppMaximumVersion)</TargetFramework><IsPackable>false</IsPackable></PropertyGroup></Project>");
        foreach (var repository in new[] { "core", "lib", "mix", "docs", "tests-only" }) w.Git(repository, "init", "-q");

        var said = w.Tool(".", "add", "--all", "--at", ".");
        Assert.Contains("Acme.Core", said);
        Assert.Contains("Acme.Mix", said);
        Assert.DoesNotContain("docs", w.Read(LevelFile.Of(".")));
        Assert.DoesNotContain("tests-only", w.Read(LevelFile.Of(".")));

        w.Tool(".", "only", "core", "--at", ".");
        w.Tool("app", "dotnet", "build", "App");
        Assert.StartsWith("lib-package", w.RunApp());
        using (var json = JsonDocument.Parse(w.Tool("app", "status", "--json")))
        {
            Assert.Equal(["Acme.Core"], json.RootElement.GetProperty("packages").EnumerateArray().Select(p => p.GetProperty("id").GetString()));
            Assert.Equal(["Acme.Lib", "Acme.Mix"], json.RootElement.GetProperty("off").EnumerateArray().Select(p => p.GetProperty("id").GetString()).Order(StringComparer.Ordinal));
        }
        Assert.Contains("Listed, but packages here (only, skip)", w.Tool("app", "status"));

        // The next choice replaces this one, and knows what the last one left out.
        w.Tool(".", "only", "Acme.Lib", "core", "--at", ".");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp());

        w.Tool(".", "only", "--undo", "--at", ".");
        Assert.DoesNotContain("Listed, but packages here", w.Tool("app", "status"));
        Assert.Contains("'nothing'", w.ToolFails(1, ".", "only", "nothing", "--at", "."));
    }

    [Fact]
    public void A_nearer_choice_replaces_the_one_above_and_what_a_nearer_list_adds_is_not_part_of_it()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool(".", "only", "core", "--at", ".");
        w.Tool("app", "only", "lib", "--at", ".");
        Assert.Equal("Acme.Lib", w.Taken("app"));
        Assert.Equal("Acme.Core", w.Taken("."));
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-package", w.RunApp());

        Assert.Contains($"what the only in {w.At(LevelFile.Of("."))} chooses", w.Tool("app", "only", "--undo", "--at", "."));
        Assert.Equal("Acme.Core", w.Taken("app"));

        w.Tool("app", "add", "../mix", "--at", ".");
        Assert.Equal("Acme.Core Acme.Mix", w.Taken("app"));
        w.Write("mix/Mix.slnx", "<Solution />");
        Assert.Contains("changed: mix", w.Tool("app", "dotnet", "--version"));

        w.Tool(".", "skip", "Acme.Lib", "--at", ".");
        Assert.Contains("Acme.Lib stays a package: a skip leaves it out", w.Tool(".", "only", "Acme.Lib", "--at", "."));
    }

    [Fact]
    public void A_nearer_list_chooses_from_the_one_above_and_sync_keeps_the_choice()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool(".", "add", "core", "lib", "--at", ".");
        w.Tool("app", "only", "lib", "--at", ".");
        w.Tool("app", "skip", "Acme.Core", "--at", ".");
        w.Tool(".", "sync", "--at", ".");

        Assert.DoesNotContain("Acme.Core", Packages("app"));
        Assert.Contains("Acme.Lib", Packages("app"));
        Assert.Contains("Acme.Core", Packages("lib"));

        string Packages(string folder)
        {
            using var json = JsonDocument.Parse(w.Tool(folder, "status", "--json"));
            return json.RootElement.GetProperty("packages").GetRawText();
        }
    }
}
