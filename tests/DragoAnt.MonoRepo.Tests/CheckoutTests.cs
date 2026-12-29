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
    public void Sync_finds_a_renamed_package()
    {
        using var w = new Workspace(feed);
        w.Tool(".", "add", "core", "--at", ".");
        w.Write("core/Acme.Core/Acme.Core.csproj", w.Read("core/Acme.Core/Acme.Core.csproj").Replace("<PropertyGroup>", "<PropertyGroup><PackageId>Acme.Renamed</PackageId>"));
        w.Tool(".", "sync", "--at", ".");
        Assert.Contains("Include=\"Acme.Renamed\"", w.Read(LevelFile.FileName));
        Assert.DoesNotContain("Include=\"Acme.Core\"", w.Read(LevelFile.FileName));
    }
}
