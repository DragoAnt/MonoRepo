namespace DragoAnt.MonoRepo.Tests;

public sealed class LevelFileTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("da-monorepo-file-").FullName;
    string FilePath => LevelFile.Of(_root);

    public LevelFileTests() => Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

    [Fact]
    public async Task A_list_that_somebody_reads_is_written_a_little_later()
    {
        var file = LevelFile.Open(FilePath);
        file.Save();
        file.Clear = true;
        var reader = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var saved = Task.Run(file.Save, TestContext.Current.CancellationToken);
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        await reader.DisposeAsync();
        await saved;
        Assert.True(LevelFile.Open(FilePath).Clear);
    }

    [Fact]
    public void What_changes_while_a_checkout_is_read_is_read_again()
    {
        var root = Directory.CreateTempSubdirectory("da-monorepo-list-").FullName;
        try
        {
            Feed.Write(root, "core/Core.slnx", "<Solution />");
            var file = LevelFile.Open(LevelFile.Of(root));
            file.AddSource(Path.Combine(root, "core"));
            var written = File.GetLastWriteTimeUtc(Path.Combine(root, "core/Core.slnx"));

            file.SetPackages([], read: written.AddSeconds(1));
            Assert.Empty(file.Changed(null));
            file.SetPackages([], read: written.AddSeconds(-1));
            Assert.Single(file.Changed(null));
        }
        finally { Workspace.Delete(root); }
    }

    [Fact]
    public void What_a_person_wrote_stays()
    {
        File.WriteAllText(FilePath, "<Project><!-- mine --><PropertyGroup><Mine>1</Mine></PropertyGroup><ItemGroup><DA_MonoRepoPackage Remove=\"X\" /></ItemGroup></Project>");
        var file = LevelFile.Open(FilePath);
        file.AddSource(Path.Combine(_root, "a"));
        file.SetPackages([new SourceProject("A", Path.Combine(_root, "a", "A.csproj"), "a", false, null)]);
        file.Enabled = true;
        file.Save();
        file = LevelFile.Open(FilePath);
        file.RemoveSource(Path.Combine(_root, "a"));
        file.SetPackages([]);
        file.Enabled = null;
        file.Save();
        var text = File.ReadAllText(FilePath);
        Assert.Contains("<!-- mine -->", text);
        Assert.Contains("<Mine>1</Mine>", text);
        Assert.Contains("Remove=\"X\"", text);
        Assert.DoesNotContain("Label", text);
        Assert.DoesNotContain("DA_MonoRepoEnabled", text);
    }

    [Fact]
    public void Groups_keep_their_order_whatever_comes_first()
    {
        var file = LevelFile.Open(FilePath);
        file.Attach("A", "App");
        file.Skip("B", false);
        file.AddSource(Path.Combine(_root, "a"));
        file.SetPackages([new SourceProject("A", Path.Combine(_root, "a", "A.csproj"), "a", false, null)]);
        file.Clear = true;
        file.Save();
        var text = File.ReadAllText(FilePath);
        int[] order = [.. new[] { "Clear", "Sources", "Packages", "Skip", "Attach" }.Select(l => text.IndexOf($"Label=\"{l}\"", StringComparison.Ordinal))];
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.Order(), order);
    }

    [Fact]
    public void A_broken_file_is_named()
    {
        File.WriteAllText(FilePath, "<Project>");
        Assert.Contains(FilePath, Assert.Throws<ToolException>(() => LevelFile.Open(FilePath)).Message);
    }

    [Fact]
    public void An_item_of_another_kind_is_left_alone()
    {
        File.WriteAllText(FilePath, """
            <Project><ItemGroup Label="Sources"><DA_MonoRepoSource Remove="x" /></ItemGroup>
            <ItemGroup Label="Packages"><DA_MonoRepoPackage Include="A" /></ItemGroup><ItemGroup Label="Skip"><DA_MonoRepoPackage Update="B" /></ItemGroup></Project>
            """);
        var file = LevelFile.Open(FilePath);
        Assert.Empty(file.Sources);
        Assert.Empty(file.Packages);
        Assert.False(file.Skips("B"));
        file.AddSource(Path.Combine(_root, "a"));
        file.Save();
        Assert.Contains("Remove=\"x\"", File.ReadAllText(FilePath));
        Assert.Equal([".gitignore", LevelFile.FileName], Directory.GetFiles(Path.GetDirectoryName(FilePath)!).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("add --help")]
    [InlineData("--help")]
    public async Task Help_is_80_columns_wide_and_no_error(string arguments)
    {
        var output = new StringWriter();
        Assert.Equal(0, await Program.Run(arguments.Split(' '), _root, output, TextWriter.Null));
        Assert.All(output.ToString().Split('\n'), line => Assert.True(line.TrimEnd().Length <= 80, line));
    }

    [Theory]
    [InlineData("nope", "unknown command 'nope'")]
    [InlineData("add", "add needs a name")]
    [InlineData("add --all x y", "add does not take 'y'")]
    [InlineData("add --all --global", "needs a folder")]
    [InlineData("only", "only needs a name")]
    [InlineData("sync x", "sync does not take 'x'")]
    [InlineData("status --at .", "status has no option '--at'")]
    [InlineData("attach A", "attach needs --to")]
    [InlineData("add x --at", "--at needs a value")]
    [InlineData("add x --at --global", "--at needs a value")]
    [InlineData("add x --at . --global", "exclude each other")]
    public async Task Wrong_arguments_exit_with_2(string arguments, string message)
    {
        var error = new StringWriter();
        Assert.Equal(2, await Program.Run(arguments.Split(' '), _root, TextWriter.Null, error));
        Assert.Contains(message, error.ToString());
    }

    public void Dispose() => Directory.Delete(_root, true);
}
