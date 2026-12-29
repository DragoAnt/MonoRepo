using System.Text.RegularExpressions;

namespace DragoAnt.MonoRepo.Tests;

/// <summary>What the documents promise is there.</summary>
public sealed class DocumentationTests
{
    static readonly string Root = FindRoot();

    static string FindRoot()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(at!.FullName, "MonoRepo.slnx"))) at = at.Parent;
        return at.FullName;
    }

    static string Read(string file) => File.ReadAllText(Path.Combine(Root, file));

    [Fact]
    public void Every_code_has_a_section_and_the_skill_knows_it()
    {
        var codes = Regex.Matches(Read("src/DragoAnt.MonoRepo/msbuild/DragoAnt.MonoRepo.Swap.targets"), "Code=\"(DAMR\\d+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Equal(4, codes.Count);
        Assert.All(codes, code =>
        {
            Assert.Contains($"\n## {code}", Read("docs/codes.md").ReplaceLineEndings("\n"));
            Assert.Contains(code, Read("skills/dragoant-monorepo/SKILL.md"));
        });
    }

    [Theory]
    [InlineData("README.md")]
    [InlineData("docs/files.md")]
    [InlineData("docs/how-it-works.md")]
    [InlineData("docs/codes.md")]
    [InlineData("skills/dragoant-monorepo/SKILL.md")]
    public async Task Every_command_in_a_document_exists(string file)
    {
        var help = new StringWriter();
        await Program.Run(["--help"], Root, help, TextWriter.Null);
        var known = Regex.Matches(help.ToString(), @"(?m)^(?:usage:|      ) da-monorepo (.+)$").SelectMany(m => Regex.Matches(m.Groups[1].Value.Split(['<', '[', '-'])[0], "[a-z]+").Select(w => w.Value)).Append("--help").Append("--version").ToHashSet();
        var used = Regex.Matches(Read(file), @"(?m)(?:^|`)da-monorepo ([a-z-]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.All(used, command => Assert.Contains(command, known));
    }

    [Theory]
    [InlineData("README.md")]
    [InlineData("CONTRIBUTING.md")]
    [InlineData("docs/files.md")]
    [InlineData("docs/how-it-works.md")]
    [InlineData("docs/codes.md")]
    public void Links_lead_to_a_file(string file)
    {
        foreach (Match link in Regex.Matches(Read(file), @"\]\((?:https://github\.com/DragoAnt/MonoRepo/blob/main/|\./)([^)#]+)"))
        {
            var directory = link.Value.Contains("](./") ? Path.GetDirectoryName(file)! : "";
            Assert.True(File.Exists(Path.Combine(Root, directory, link.Groups[1].Value)), link.Value);
        }
    }
}
