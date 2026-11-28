using System.Text.Json;

namespace AgentContextBudget.Tests;

public class ReportTests
{
    private const string Canary = "CANARY-acb-7f3a-not-a-real-secret";

    private static Report BasicReport(long? maxTokens = null, BudgetScope scope = BudgetScope.Always)
    {
        var options = new ScanOptions { Include = [Glob.Parse("docs/ai/*.md")] };
        var scan = new Scanner(options).Scan(Repo.Fixture("basic"));
        return Report.Build("0.1.0", options, scan, maxTokens, scope);
    }

    [Fact]
    public void JsonMatchesSchema()
    {
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo.Root, "schemas", "report-v1.schema.json")));
        foreach (var report in new[] { BasicReport(), BasicReport(100, BudgetScope.All) })
        {
            using var doc = JsonDocument.Parse(JsonReport.Render(report));
            Assert.Empty(new SchemaValidator(schema.RootElement).Validate(doc.RootElement));
        }
    }

    [Fact]
    public void SameInputGivesIdenticalOutput()
    {
        Assert.Equal(JsonReport.Render(BasicReport()), JsonReport.Render(BasicReport()));
        Assert.Equal(TextReport.Render(BasicReport()), TextReport.Render(BasicReport()));
    }

    [Fact]
    public void OutputUsesLfAndNoTrailingSpaces()
    {
        foreach (var output in new[] { JsonReport.Render(BasicReport()), TextReport.Render(BasicReport()) })
        {
            Assert.DoesNotContain('\r', output);
            Assert.EndsWith("\n", output, StringComparison.Ordinal);
            Assert.DoesNotContain(output.Split('\n'), l => l.EndsWith(' '));
        }
    }

    [Fact]
    public void NeverIncludesFileContentsOrAbsolutePaths()
    {
        var absolute = Path.GetFullPath(Repo.Fixture("basic"));
        foreach (var output in new[] { JsonReport.Render(BasicReport()), TextReport.Render(BasicReport()) })
        {
            Assert.DoesNotContain(Canary, output, StringComparison.Ordinal);
            Assert.DoesNotContain("Run the unit tests", output, StringComparison.Ordinal);
            Assert.DoesNotContain(absolute, output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Environment.UserName, output.Replace("agent-context-budget", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DuplicatesAreGroupedAndTotalled()
    {
        var report = BasicReport();
        var group = Assert.Single(report.Duplicates);
        Assert.Equal(["packages/api/AGENTS.md", "packages/web/AGENTS.md"], group.Paths);
        Assert.Equal((58L, 15L), report.DuplicateOverhead);
        Assert.All(report.Scan.Files.Where(f => group.Paths.Contains(f.Path)), f => Assert.Equal(1, f.DuplicateGroup));
    }

    [Fact]
    public void TotalsAddUp()
    {
        var report = BasicReport();
        var byLoad = EnumNames.LoadOrder.Select(report.ByLoad).ToList();
        Assert.Equal(report.All.EstimatedTokens, byLoad.Sum(t => t.EstimatedTokens));
        Assert.Equal(report.All.Bytes, Kinds.Families.Sum(f => report.ByFamily(f).Bytes));
        Assert.Equal(report.ByLoad(LoadHint.Always).EstimatedTokens, Kinds.Families.Sum(f => report.ByFamily(f, alwaysOnly: true).EstimatedTokens));
    }

    [Fact]
    public void BudgetCountsTheChosenScope()
    {
        var always = BasicReport(100).Budget!;
        Assert.Equal(BasicReport().ByLoad(LoadHint.Always).EstimatedTokens, always.EstimatedTokens);
        Assert.True(always.Exceeded);
        var all = BasicReport(100_000, BudgetScope.All).Budget!;
        Assert.Equal(BasicReport().All.EstimatedTokens, all.EstimatedTokens);
        Assert.False(all.Exceeded);
    }

    [Fact]
    public void CharsPerTokenIsWrittenInvariantly()
    {
        var options = new ScanOptions { CharsPerToken = 3.5 };
        var json = JsonReport.Render(Report.Build("0.1.0", options, new Scanner(options).Scan(Repo.Fixture("basic")), null, BudgetScope.Always));
        Assert.Contains("\"chars_per_token\": 3.5,", json, StringComparison.Ordinal);
        Assert.Contains("\"chars_per_token\": 4.0,", JsonReport.Render(BasicReport()), StringComparison.Ordinal);
    }

    [Fact]
    public void TerminalOutputEscapesControlCharactersInNames()
    {
        Assert.Equal("a\\x1B[31mb\\x0Ac", Text.SafeTerminal("a\u001b[31mb\nc"));
        Assert.Equal("x\\u{202E}y", Text.SafeTerminal("x\u202Ey"));
        Assert.Equal("\uFFFD", Text.SafeTerminal("\uD800"));
        Assert.Equal("ok \U0001F600", Text.SafeTerminal("ok \U0001F600"));
    }

    [Fact]
    public void HostileFileNamesCannotForgeLines()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows file names cannot contain control characters");
        }

        using var t = new TempTree();
        t.Write("evil\nFAKE LINE\u001b[2J/AGENTS.md", "x");
        var options = new ScanOptions();
        var report = Report.Build("0.1.0", options, new Scanner(options).Scan(t.Root), null, BudgetScope.Always);
        var text = TextReport.Render(report);
        Assert.Contains("evil\\x0AFAKE LINE\\x1B[2J/AGENTS.md", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\nFAKE LINE", text, StringComparison.Ordinal);
        using var doc = JsonDocument.Parse(JsonReport.Render(report));
        Assert.Equal("evil\nFAKE LINE\u001b[2J/AGENTS.md", doc.RootElement.GetProperty("files")[0].GetProperty("path").GetString());
    }

    [Theory]
    [InlineData("report.txt", "text")]
    [InlineData("report.json", "json")]
    public void CommittedExamplesAreCurrent(string file, string format)
    {
        var demo = Path.Combine(Repo.Root, "examples", "demo-repo");
        // Same arguments as scripts/update-examples.sh.
        var (code, output, _) = Run.Cli(demo, "--include", "docs/ai/*.md", "--format", format);
        Assert.Equal(Cli.Ok, code);
        var expected = File.ReadAllText(Path.Combine(Repo.Root, "examples", file)).Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Equal(expected, output);
    }
}
