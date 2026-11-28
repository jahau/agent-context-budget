using System.Text;

namespace AgentContextBudget.Tests;

public class MeasureTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("a", 1)]
    [InlineData("a\n", 1)]
    [InlineData("a\nb", 2)]
    [InlineData("a\r\nb\r\n", 2)]
    [InlineData("a\rb\r", 2)]
    [InlineData("\n\n", 2)]
    public void Lines(string text, long expected) => Assert.Equal(expected, Measure.CountLines(text));

    [Theory]
    [InlineData(0, 4.0, 0)]
    [InlineData(1, 4.0, 1)]
    [InlineData(4, 4.0, 1)]
    [InlineData(5, 4.0, 2)]
    [InlineData(7, 3.5, 2)]
    [InlineData(8, 3.5, 3)]
    [InlineData(10, 1.0, 10)]
    public void TokenEstimateRoundsUp(long characters, double cpt, long expected) =>
        Assert.Equal(expected, Measure.EstimateTokens(characters, cpt));

    [Fact]
    public void CharactersAreScalarValuesWithoutBom()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("a\u00E9\U0001F600\n")).ToArray();
        var (text, invalid) = Measure.Decode(bytes);
        var m = Measure.Of(bytes.Length, text, invalid, 4.0);
        Assert.False(invalid);
        Assert.Equal(bytes.Length, m.Bytes);
        Assert.Equal(4, m.Characters); // a, e-acute, one emoji (a surrogate pair), newline
        Assert.Equal(1, m.Lines);
        Assert.Equal(1, m.EstimatedTokens);
    }

    [Fact]
    public void InvalidUtf8IsFlaggedAndCountedAsReplacement()
    {
        byte[] bytes = [(byte)'c', (byte)'a', (byte)'f', 0xE9, (byte)'\n'];
        var (text, invalid) = Measure.Decode(bytes);
        Assert.True(invalid);
        Assert.Equal("caf\uFFFD\n", text);
    }

    [Fact]
    public void Sha256IsLowerHex() =>
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Measure.Sha256Hex([]));

    [Theory]
    [InlineData("See @docs/style.md.", 1)]
    [InlineData("@README and @~/.claude/me.md", 2)]
    [InlineData("(@./notes.md)", 1)]
    [InlineData("mail someone@example.com", 0)]
    [InlineData("inline `@not/import` only", 0)]
    [InlineData("```\n@inside/fence\n```\n@after/fence", 1)]
    [InlineData("~~~md\n@a\n```\n@b\n~~~\n", 0)]
    [InlineData("@ alone", 0)]
    public void PossibleImports(string text, int expected) => Assert.Equal(expected, Measure.CountPossibleImports(text));
}
