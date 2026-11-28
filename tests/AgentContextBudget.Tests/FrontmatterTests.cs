namespace AgentContextBudget.Tests;

public class FrontmatterTests
{
    [Fact]
    public void NoFrontmatter()
    {
        Assert.Equal(FrontmatterStatus.None, Frontmatter.Parse("# Title\n---\n").Status);
        Assert.Equal(FrontmatterStatus.None, Frontmatter.Parse(string.Empty).Status);
    }

    [Fact]
    public void ScalarsListsAndQuotes()
    {
        var fm = Frontmatter.Parse("---\ndescription: \"Quoted: value\"\nglobs: [\"a/*.ts\", 'b/*.ts']\nalwaysApply: true\nother: 'it''s'\n---\nbody\n");
        Assert.Equal(FrontmatterStatus.Valid, fm.Status);
        Assert.Equal("Quoted: value", fm.Scalar("description"));
        Assert.Equal(["a/*.ts", "b/*.ts"], fm.Items("globs"));
        Assert.True(fm.IsTrue("alwaysApply"));
        Assert.Equal("it's", fm.Scalar("other"));
    }

    [Fact]
    public void BlockListsIndentedOrNot()
    {
        var fm = Frontmatter.Parse("---\nglobs:\n  - src/**/*.ts\n- \"test/**\"\nalwaysApply: false\n---\n");
        Assert.Equal(FrontmatterStatus.Valid, fm.Status);
        Assert.Equal(["src/**/*.ts", "test/**"], fm.Items("globs"));
        Assert.False(fm.IsTrue("alwaysApply"));
    }

    [Fact]
    public void CommaSeparatedScalarIsSplit()
    {
        var fm = Frontmatter.Parse("---\nglobs: src/**/*.ts, test/**/*.ts\n---\n");
        Assert.Equal(["src/**/*.ts", "test/**/*.ts"], fm.Items("globs"));
    }

    [Fact]
    public void EmptyValueIsEmptyList()
    {
        var fm = Frontmatter.Parse("---\nglobs:\ndescription:\nalwaysApply: false\n---\n");
        Assert.Equal(FrontmatterStatus.Valid, fm.Status);
        Assert.Empty(fm.Items("globs"));
        Assert.Null(fm.Scalar("description"));
    }

    [Fact]
    public void CrlfBomCommentsAndYamlEndMarker()
    {
        var fm = Frontmatter.Parse("\uFEFF---\r\n# comment\r\napplyTo: \"**/*.cs\" \r\n...\r\nbody");
        Assert.Equal(FrontmatterStatus.Valid, fm.Status);
        Assert.Equal(["**/*.cs"], fm.Items("applyTo"));
    }

    [Fact]
    public void TrailingCommentOnUnquotedValue()
    {
        var fm = Frontmatter.Parse("---\nalwaysApply: true # always\n---\n");
        Assert.True(fm.IsTrue("alwaysApply"));
    }

    [Theory]
    [InlineData("---\ndescription: never closed\n")]
    [InlineData("---\nnot a key line\n---\n")]
    [InlineData("---\nkey: \"unterminated\n---\n")]
    [InlineData("---\nglobs: [a, b\n---\n")]
    [InlineData("---\nkey: 1\nkey: 2\n---\n")]
    [InlineData("---\nnested:\n  child: value\n---\n")]
    [InlineData("---\n  indented: value\n---\n")]
    public void MalformedYieldsNoValues(string text)
    {
        var fm = Frontmatter.Parse(text);
        Assert.Equal(FrontmatterStatus.Malformed, fm.Status);
        Assert.Empty(fm.Values);
    }

    [Fact]
    public void OverlongFrontmatterIsMalformed()
    {
        var text = "---\n" + string.Concat(Enumerable.Range(0, Frontmatter.MaxLines + 5).Select(i => $"k{i}: v\n")) + "---\n";
        Assert.Equal(FrontmatterStatus.Malformed, Frontmatter.Parse(text).Status);
    }
}
