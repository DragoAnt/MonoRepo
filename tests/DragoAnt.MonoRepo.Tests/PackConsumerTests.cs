namespace DragoAnt.MonoRepo.Tests;

/// <summary>da-monorepo pack: the build and the tests of the consumer decide.</summary>
public sealed class PackConsumerTests(Feed feed)
{
    [Fact]
    public void A_consumer_that_does_not_build_with_the_packages_stops_it()
    {
        using var w = PackChain.Create(feed);
        w.Write("lib/Acme.Lib/Lib.cs", "namespace Acme; public static class Lib { public static string Other => Core.Name; }");

        var said = w.ToolFails(1, "app", "pack", "App");

        Assert.Contains("the build of App.csproj fails with the packages. Do not publish them", said);
        Assert.DoesNotContain("Push in this order", said);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_tests_of_a_consumer_decide(bool pass)
    {
        using var w = PackChain.Create(feed);
        // Stands for a test runner: dotnet test calls the target VSTest of this file.
        w.WriteApp(properties: "<IsTestProject>true</IsTestProject><VSTestTargets>$(MSBuildThisFileDirectory)../runner.targets</VSTestTargets>");
        w.Write("app/runner.targets", $"""
            <Project><Target Name="VSTest"><Message Importance="high" Text="a test ran" /><Error Condition="{(pass ? "false" : "true")}" Text="a test failed" /></Target></Project>
            """);
        w.Write("app/App.slnx", """<Solution><Project Path="App/App.csproj" /></Solution>""");

        var said = pass ? w.Tool("app", "pack") : w.ToolFails(1, "app", "pack");

        Assert.Contains(pass ? "Proved with these files: App.slnx" : "a test of App.slnx fails with the packages", said);
        Assert.Contains(pass ? "a test ran" : "a test failed", said);
    }

    [Fact]
    public void A_consumer_with_central_package_versions_gets_the_new_ones()
    {
        using var w = PackChain.Create(feed);
        w.Write("app/Directory.Packages.props", """
            <Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>
            <ItemGroup><PackageVersion Include="Acme.Lib" Version="2.0.0" /></ItemGroup></Project>
            """);
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace(" Version=\"2.0.0\"", ""));

        w.Tool("app", "pack", "App");

        Assert.Equal("lib-source+core-source", w.RunApp());
    }

    [Fact]
    public void Tests_on_the_testing_platform_run_with_the_packages()
    {
        using var w = PackChain.Create(feed);
        w.Write("app/global.json", """{ "test": { "runner": "Microsoft.Testing.Platform" } }""");
        w.WriteApp("""
            using Microsoft.Testing.Platform.Builder;
            using Microsoft.Testing.Platform.Capabilities.TestFramework;
            using Microsoft.Testing.Platform.Extensions.Messages;
            using Microsoft.Testing.Platform.Extensions.TestFramework;

            var builder = await TestApplication.CreateBuilderAsync(args);
            builder.RegisterTestFramework(_ => new TestFrameworkCapabilities(), (_, _) => new OneTest());
            using var app = await builder.BuildAsync();
            return await app.RunAsync();

            class OneTest : ITestFramework, IDataProducer
            {
                public string Uid => "one"; public string Version => "1"; public string DisplayName => "one"; public string Description => "one";
                public System.Type[] DataTypesProduced => [typeof(TestNodeUpdateMessage)];
                public System.Threading.Tasks.Task<bool> IsEnabledAsync() => System.Threading.Tasks.Task.FromResult(true);
                public System.Threading.Tasks.Task<CreateTestSessionResult> CreateTestSessionAsync(CreateTestSessionContext c) => System.Threading.Tasks.Task.FromResult(new CreateTestSessionResult { IsSuccess = true });
                public System.Threading.Tasks.Task<CloseTestSessionResult> CloseTestSessionAsync(CloseTestSessionContext c) => System.Threading.Tasks.Task.FromResult(new CloseTestSessionResult { IsSuccess = true });
                public async System.Threading.Tasks.Task ExecuteRequestAsync(ExecuteRequestContext c)
                {
                    IProperty state = Acme.Lib.Name == "lib-source+core-source" ? PassedTestNodeStateProperty.CachedInstance : new FailedTestNodeStateProperty(Acme.Lib.Name);
                    await c.MessageBus.PublishAsync(this, new TestNodeUpdateMessage(c.Request.Session.SessionUid, new TestNode { Uid = "t", DisplayName = "t", Properties = new PropertyBag(state) }));
                    c.Complete();
                }
            }
            """, properties: "<IsTestingPlatformApplication>true</IsTestingPlatformApplication>");
        var platform = Path.Combine(AppContext.BaseDirectory, "Microsoft.Testing.Platform.dll");
        w.Write("app/Directory.Build.targets", $"""<Project><ItemGroup><Reference Include="{platform}" /></ItemGroup></Project>""");

        var said = w.Tool("app", "pack", "App");

        Assert.Contains("Proved with these files: App.csproj", said);
        Assert.Matches(@"succeeded: 1\b", said);
    }

    [Fact]
    public void A_version_of_one_reference_only_is_raised_too_and_a_library_can_be_released_alone()
    {
        // Lib is published and still asks for the old Core; the app references Core itself, so NuGet takes the new one.
        using var w = PackChain.Create(feed, lib: "2.0.0", asked: "2.0.0");
        w.WriteApp("System.Console.WriteLine(Acme.Lib.Name);", "Acme.Lib;Acme.Core");
        w.Write("app/Directory.Packages.props", "<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup></Project>");
        w.Write("app/App/App.csproj", w.Read("app/App/App.csproj").Replace(" Version=", " VersionOverride="));

        var said = w.Tool("app", "pack", "App");

        Assert.Equal("lib-package+core-source", w.RunApp());
        Assert.Contains("Acme.Core.3.0.0.nupkg", said);
        Assert.DoesNotContain("Acme.Lib.2.0.0.nupkg", said);
    }
}
