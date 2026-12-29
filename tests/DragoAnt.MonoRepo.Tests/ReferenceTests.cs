namespace DragoAnt.MonoRepo.Tests;

/// <summary>Ways to write a reference that users of other switching tools had trouble with.</summary>
public sealed class ReferenceTests(Feed feed)
{
    [Theory]
    [InlineData("<PackageReference Include=\"acme.LIB\" Version=\"2.0.0\" />", "another letter case")]
    [InlineData("<PackageReference Include=\"Acme.Lib\" Version=\"2.*\" />", "a floating version")]
    [InlineData("<PackageReference Include=\"Acme.Lib\" Version=\"7.7.7\" />", "a version nobody published")]
    [InlineData("<PackageReference Include=\"Acme.Lib\" Version=\"2.0.0\" Condition=\"'$(Configuration)'=='Debug'\" />", "a condition")]
    [InlineData("<PackageReference Include=\"Acme.Lib\"><Version>2.0.0</Version><PrivateAssets>all</PrivateAssets></PackageReference>", "elements")]
    public void It_is_switched_however_it_is_written(string reference, string why)
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace("<PackageReference Include=\"Acme.Lib\" Version=\"2.0.0\" />", reference));
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        var output = w.Tool("app", "dotnet", "build", "App");
        Assert.False(output.Contains("DAMR"), why + output);
        Assert.Equal("lib-source+core-source", w.RunApp());
    }

    [Fact]
    public void A_reference_in_an_imported_file_is_switched()
    {
        using var w = new Workspace(feed);
        w.WriteApp();
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace("<PackageReference Include=\"Acme.Lib\" Version=\"2.0.0\" />", "").Replace("</Project>", "<Import Project=\"../shared.proj\" /></Project>"));
        w.Write("app/shared.proj", "<Project><ItemGroup><PackageReference Include=\"Acme.Lib\" Version=\"2.0.0\" /></ItemGroup></Project>");
        w.Tool("app", "add", "../core", "../lib", "--at", ".");
        w.Tool("app", "dotnet", "build", "App");
        Assert.Equal("lib-source+core-source", w.RunApp());
    }
}
