using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AgentContextBudget;

internal static partial class Measure
{
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding Lenient = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    /// <summary>Decodes UTF-8, replacing invalid sequences with U+FFFD and reporting whether any were found.</summary>
    public static (string Text, bool InvalidUtf8) Decode(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return (Strict.GetString(bytes), false);
        }
        catch (DecoderFallbackException)
        {
            return (Lenient.GetString(bytes), true);
        }
    }

    /// <summary>
    /// Bytes as stored; lines as terminated by LF, CRLF or a lone CR (a final line without a
    /// terminator counts); characters as Unicode scalar values excluding a leading BOM; and the
    /// estimate ceil(characters / charsPerToken).
    /// </summary>
    public static Measurement Of(long byteCount, string text, bool invalidUtf8, double charsPerToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.StartsWith((char)0xFEFF))
        {
            text = text[1..];
        }

        long characters = 0;
        foreach (var _ in text.EnumerateRunes())
        {
            characters++;
        }

        return new Measurement(byteCount, CountLines(text), characters, EstimateTokens(characters, charsPerToken), invalidUtf8);
    }

    public static long CountLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        long lines = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\n' || (c == '\r' && (i + 1 == text.Length || text[i + 1] != '\n')))
            {
                lines++;
            }
        }

        if (text.Length > 0 && text[^1] is not ('\n' or '\r'))
        {
            lines++;
        }

        return lines;
    }

    public static long EstimateTokens(long characters, double charsPerToken) =>
        characters == 0 ? 0 : (long)Math.Ceiling(characters / charsPerToken);

    public static string Sha256Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    [GeneratedRegex(@"(?:^|(?<=[\s(]))@(?:~/|\.{1,2}/|/)?[A-Za-z0-9_.][A-Za-z0-9_./-]*", RegexOptions.CultureInvariant)]
    private static partial Regex ImportToken();

    [GeneratedRegex("`[^`]*`", RegexOptions.CultureInvariant)]
    private static partial Regex InlineCode();

    /// <summary>
    /// Counts <c>@path</c> references that look like CLAUDE.md imports, outside fenced code blocks
    /// and inline code. They are counted only: imported files are never opened or followed.
    /// </summary>
    public static int CountPossibleImports(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var count = 0;
        string? fence = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                var marker = trimmed[..3];
                if (fence is null)
                {
                    fence = marker;
                }
                else if (fence == marker)
                {
                    fence = null;
                }

                continue;
            }

            if (fence is null)
            {
                count += ImportToken().Count(InlineCode().Replace(line, " "));
            }
        }

        return count;
    }
}
