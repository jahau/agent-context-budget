namespace AgentContextBudget.Tests;

public class GlobTests
{
    [Theory]
    [InlineData("docs/*.md", "docs/a.md", true)]
    [InlineData("docs/*.md", "docs/sub/a.md", false)]
    [InlineData("docs/**/*.md", "docs/a.md", true)]
    [InlineData("docs/**/*.md", "docs/x/y/a.md", true)]
    [InlineData("docs/**", "docs/x/y/a.md", true)]
    [InlineData("**/fixtures", "a/b/fixtures", true)]
    [InlineData("fixtures", "a/b/fixtures", true)]
    [InlineData("fixtures", "fixtures", true)]
    [InlineData("fixtures", "a/fixturesX", false)]
    [InlineData("a?c.md", "x/abc.md", true)]
    [InlineData("a?c.md", "x/a/c.md", false)]
    [InlineData("./docs/*.md", "docs/a.md", true)]
    [InlineData("docs\\*.md", "docs/a.md", true)]
    [InlineData("docs/", "docs", true)]
    [InlineData("Docs/*.md", "docs/a.md", false)]
    [InlineData("a+b(c)/*.md", "a+b(c)/x.md", true)]
    public void Matches(string pattern, string path, bool expected) =>
        Assert.Equal(expected, Glob.Parse(pattern).IsMatch(path));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/etc/*")]
    [InlineData("C:/x")]
    [InlineData("../outside")]
    [InlineData("a/../b")]
    [InlineData("a//b")]
    [InlineData("a/**b/c")]
    public void Rejects(string pattern) => Assert.Throws<FormatException>(() => Glob.Parse(pattern));
}
