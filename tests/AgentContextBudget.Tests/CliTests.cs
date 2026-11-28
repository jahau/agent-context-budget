using System.Text.Json;

namespace AgentContextBudget.Tests;

public class CliTests
{
    private static readonly string Basic = Repo.Fixture("basic");

    [Fact]
    public void HelpAndVersion()
    {
        var (code, output, _) = Run.Cli("--help");
        Assert.Equal(Cli.Ok, code);
        Assert.Contains("Usage:", output, StringComparison.Ordinal);
        Assert.Equal((Cli.Ok, "agent-context-budget 0.1.0\n", string.Empty), Run.Cli("--version"));
    }

    [Fact]
    public void ScanCommandAndBarePathAreEquivalent() =>
        Assert.Equal(Run.Cli(Basic, "-f", "json"), Run.Cli("scan", Basic, "--format=json"));

    [Fact]
    public void SchemaCommandPrintsEmbeddedSchema()
    {
        var (code, output, _) = Run.Cli("schema");
        Assert.Equal(Cli.Ok, code);
        Assert.Equal(Schema.Text, output);
        using var doc = JsonDocument.Parse(output);
        Assert.Equal("agent-context-budget report", doc.RootElement.GetProperty("title").GetString());
    }

    [Theory]
    [InlineData("--format", "xml")]
    [InlineData("--format")]
    [InlineData("--max-depth", "-1")]
    [InlineData("--max-depth", "abc")]
    [InlineData("--max-entries", "0")]
    [InlineData("--chars-per-token", "0.5")]
    [InlineData("--chars-per-token", "4,5")]
    [InlineData("--include", "../outside/*.md")]
    [InlineData("--exclude", "/abs")]
    [InlineData("--unknown")]
    [InlineData("a", "b")]
    [InlineData("--budget-scope", "all")]
    [InlineData("--max-tokens", "10", "--budget-scope", "some")]
    [InlineData("--format", "json", "--format", "text")]
    [InlineData("--no-default-excludes=yes")]
    public void UsageErrorsExitTwo(params string[] args)
    {
        var (code, output, error) = Run.Cli([Basic, .. args]);
        Assert.Equal(Cli.UsageError, code);
        Assert.Empty(output);
        Assert.StartsWith("error: ", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("schema", "--format", "json")]
    [InlineData("schema", "extra")]
    public void SchemaTakesNoArguments(params string[] args)
    {
        var (code, output, error) = Run.Cli(args);
        Assert.Equal((Cli.UsageError, string.Empty), (code, output));
        Assert.StartsWith("error: schema takes no", error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingRootExitsTwo()
    {
        var (code, output, error) = Run.Cli(Path.Combine(Repo.Root, "does-not-exist"));
        Assert.Equal(Cli.UsageError, code);
        Assert.Empty(output);
        Assert.Contains("is not an existing directory", error, StringComparison.Ordinal);
    }

    [Fact]
    public void BudgetExceededExitsOne()
    {
        var (code, output, error) = Run.Cli(Basic, "--max-tokens", "10");
        Assert.Equal(Cli.BudgetExceeded, code);
        Assert.Contains("Budget EXCEEDED", output, StringComparison.Ordinal);
        Assert.StartsWith("budget exceeded: ~", error, StringComparison.Ordinal);

        Assert.Equal(Cli.Ok, Run.Cli(Basic, "--max-tokens", "100000", "--budget-scope", "all").Code);
    }

    [Fact]
    public void WritesOutputFile()
    {
        using var t = new TempTree();
        var file = Path.Combine(t.Root, "report.json");
        var (code, output, _) = Run.Cli(Basic, "--format", "json", "--output", file);
        Assert.Equal(Cli.Ok, code);
        Assert.Empty(output);
        var bytes = File.ReadAllBytes(file);
        Assert.NotEqual(0xEF, bytes[0]); // no BOM
        Assert.Equal(Run.Cli(Basic, "--format", "json").Out, System.Text.Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void UnwritableOutputExitsThree()
    {
        var (code, _, error) = Run.Cli(Basic, "--output", Path.Combine(Repo.Root, "no-such-dir", "x", "report.txt"));
        Assert.Equal(Cli.IoError, code);
        Assert.StartsWith("error: cannot write", error, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyDirectoryReportsNothingFound()
    {
        using var t = new TempTree();
        var (code, output, _) = Run.Cli(t.Root);
        Assert.Equal(Cli.Ok, code);
        Assert.Contains("No instruction files found.", output, StringComparison.Ordinal);
    }

    [Fact]
    public void IncludeAndExcludeAreRecordedInJson()
    {
        var (_, output, _) = Run.Cli(Basic, "--format", "json", "--include", "docs/ai/*.md", "--exclude", "packages", "--no-default-excludes");
        using var doc = JsonDocument.Parse(output);
        var settings = doc.RootElement.GetProperty("settings");
        Assert.Equal("docs/ai/*.md", settings.GetProperty("include")[0].GetString());
        Assert.Equal("packages", settings.GetProperty("exclude")[0].GetString());
        Assert.False(settings.GetProperty("default_excludes").GetBoolean());
    }
}
