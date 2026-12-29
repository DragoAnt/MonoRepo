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
        var codes = Regex.Matches(Read("src/DragoAnt.MonoRepo/msbuild/DragoAnt.MonoRepo.Swap.targets") + Read("src/DragoAnt.MonoRepo/msbuild/DragoAnt.MonoRepo.Restore.targets"), "Code=\"(DAMR\\d+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.Equal(5, codes.Count);
        Assert.All(codes, code =>
        {
            Assert.Contains($"\n## {code}", Read("docs/reference/codes.md").ReplaceLineEndings("\n"));
            Assert.Contains(code, Read("skills/dragoant-monorepo/SKILL.md"));
        });
    }

    [Fact]
    public async Task Every_command_has_a_row_in_the_reference()
    {
        var reference = Read("docs/reference/commands.md");
        Assert.All(await Commands(), command => Assert.Matches($"(?m)^\\| `{command}[ `]", reference));
    }

    static async Task<HashSet<string>> Commands()
    {
        var help = new StringWriter();
        await Program.Run(["--help"], Root, help, TextWriter.Null);
        return Regex.Matches(help.ToString(), @"(?m)^(?:usage:|      ) da-monorepo (.+)$").SelectMany(m => Regex.Matches(m.Groups[1].Value.Split(['<', '[', '-'])[0], "[a-z]+").Select(w => w.Value)).ToHashSet();
    }

    public static TheoryData<string> Documents => [.. Directory.GetFiles(Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/')), "README.md", "CONTRIBUTING.md", "skills/dragoant-monorepo/SKILL.md"];

    [Theory]
    [MemberData(nameof(Documents))]
    public async Task Every_command_in_a_document_exists(string file)
    {
        HashSet<string> known = [.. await Commands(), "--help", "--version"];
        var used = Regex.Matches(Read(file), @"(?m)(?:^|`)da-monorepo ([a-z-]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.All(used, command => Assert.Contains(command, known));
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Links_lead_to_a_file(string file)
    {
        foreach (Match link in Regex.Matches(Read(file), @"\]\((?:https://github\.com/DragoAnt/MonoRepo/blob/main/|https://dragoant\.github\.io/MonoRepo/|(?=\.\.?/))([^)#\s]+)"))
        {
            var target = link.Groups[1].Value;
            if (link.Value.Contains("github.io")) target = $"docs/{target.TrimEnd('/')}.md";
            else if (target.StartsWith('.')) target = Path.Combine(Path.GetDirectoryName(file)!, target);
            Assert.True(File.Exists(Path.Combine(Root, target)), link.Value);
        }
    }
}
