using System.Text.Json;

namespace DragoAnt.MonoRepo.Tests;

/// <summary>Checkouts that move or change.</summary>
public sealed class CheckoutTests(Feed feed)
{
    [Fact]
    public void A_checkout_that_is_gone_falls_back_to_the_package_and_status_says_so()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        var status = w.Tool("app", "status", "App/App.csproj");
        Assert.Contains("App.csproj uses from source", status);

        Directory.Move(w.At("lib"), w.At("moved"));
        w.Tool("app", "dotnet", "build", "App");
        Assert.StartsWith("lib-package", w.RunApp());
        using var json = JsonDocument.Parse(w.ToolFails(1, "app", "status", "--json"));
        Assert.Equal(2, json.RootElement.GetProperty("problems").GetArrayLength());
        Assert.Equal("Acme.Core", json.RootElement.GetProperty("packages")[0].GetProperty("id").GetString());

        w.Tool("app", "add", "../moved", "--at", ".");
        w.Tool("app", "remove", "../lib", "--at", ".");
        w.Tool("app", "status");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp());
    }

    [Fact]
    public void One_unreadable_project_does_not_hide_the_others()
    {
        using var w = new Workspace(feed);
        w.Write("core/Broken/Broken.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><Import Project=\"missing.props\" /></Project>");
        var added = w.Tool(".", "add", "core", "--at", ".");
        Assert.Contains("Acme.Core from source", added);
        Assert.Contains("Broken.csproj is left out: MSBuild could not read it", added);
    }

    [Fact]
    public void A_file_of_a_newer_version_is_refused()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool("app", "add", "../lib", "--at", ".");
        w.Write("app/.da-monorepo/Directory.MonoRepo.props", w.Read("app/.da-monorepo/Directory.MonoRepo.props").Replace("Format=\"1\"", "Format=\"2\""));
        Assert.Contains("DAMR005", w.ToolFails(1, "app", "dotnet", "build", "App"));
    }

    [Fact]
    public void Sync_finds_a_renamed_package()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.Renamed</PackageId>"));
        w.Tool(".", "sync", "--at", ".");
        Assert.Contains("Include=\"Acme.Renamed\"", w.Read(LevelFile.Of(".")));
        Assert.DoesNotContain("Include=\"Acme.Core\"", w.Read(LevelFile.Of(".")));
    }

    [Fact]
    public void A_listed_checkout_without_a_project_does_not_block_the_others()
    {
        using var w = new Workspace(feed);
        w.Write("empty/Gone.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        w.Tool(".", "add", "core", "empty", "--at", ".");
        File.Delete(w.At("empty/Gone.csproj"));

        Assert.Contains("empty has no project; its packages are dropped", w.Tool(".", "sync", "--at", "."));
        Assert.Contains("Acme.Lib", w.Tool(".", "add", "lib", "--at", "."));
        w.Tool(".", "remove", "empty", "--at", ".");
        Assert.Contains("empty has no project", w.ToolFails(1, ".", "add", "empty", "--at", "."));
    }

    [Fact]
    public void A_folder_that_MSBuild_cannot_name_is_refused()
    {
        using var w = new Workspace(feed);
        Directory.CreateDirectory(w.At("semi;colon"));
        Assert.Contains("';' in its name", w.ToolFails(1, "semi;colon", "add", "../core", "--at", "."));
    }

    [Fact]
    public void Sync_and_remove_find_the_list_above()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Tool(".", "add", "core", "lib", "--at", ".");
        Assert.Contains("Acme.Core", w.Tool("app", "sync"));
        w.Tool("app", "remove", "../core");
        Assert.DoesNotContain("Acme.Core", w.Read(LevelFile.Of(".")));
        Assert.False(Directory.Exists(w.At("app/.da-monorepo")));
    }
}
