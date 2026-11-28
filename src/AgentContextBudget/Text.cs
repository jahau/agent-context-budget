using System.Globalization;
using System.Text;

namespace AgentContextBudget;

/// <summary>Escaping for untrusted names (file and directory names come from the scanned tree).</summary>
internal static class Text
{
    /// <summary>
    /// For terminal output: control characters (including ESC, CR and LF) become \xNN or \u{NNNN},
    /// so a crafted file name cannot move the cursor, recolour the terminal or forge report lines.
    /// Lone surrogates become U+FFFD.
    /// </summary>
    public static string SafeTerminal(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                sb.Append(c).Append(value[++i]);
            }
            else if (char.IsSurrogate(c))
            {
                sb.Append((char)0xFFFD);
            }
            else if (char.IsControl(c) || IsInvisibleFormatting(c))
            {
                sb.Append(c <= '\xFF'
                    ? string.Create(CultureInfo.InvariantCulture, $"\\x{(int)c:X2}")
                    : string.Create(CultureInfo.InvariantCulture, $"\\u{{{(int)c:X4}}}"));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    /// <summary>Line/paragraph separators and bidirectional controls, which can disguise terminal output.</summary>
    private static bool IsInvisibleFormatting(char c) =>
        c is (char)0x2028 or (char)0x2029 or (char)0x200E or (char)0x200F
        || (c >= (char)0x202A && c <= (char)0x202E)
        || (c >= (char)0x2066 && c <= (char)0x2069);

    /// <summary>For JSON: the encoder escapes control characters; lone surrogates become U+FFFD.</summary>
    public static string SafeJson(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var sb = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                sb.Append(c).Append(value[++i]);
            }
            else
            {
                sb.Append(char.IsSurrogate(c) ? (char)0xFFFD : c);
            }
        }

        return sb.ToString();
    }

    public static string N(long value) => value.ToString(CultureInfo.InvariantCulture);
}
