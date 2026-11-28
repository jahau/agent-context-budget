using System.Text.RegularExpressions;

namespace AgentContextBudget;

/// <summary>
/// A deliberately small parser for the YAML front matter used by Cursor rules and Copilot path
/// instructions. It understands <c>key: value</c>, quoted scalars, inline lists (<c>[a, b]</c>)
/// and block lists (<c>- item</c>). Anything else marks the front matter as malformed, and a
/// malformed block yields no values, so a half-parsed block can never decide a load hint.
/// </summary>
internal sealed partial class Frontmatter
{
    private Frontmatter(FrontmatterStatus status, IReadOnlyDictionary<string, IReadOnlyList<string>> values)
    {
        Status = status;
        Values = values;
    }

    public FrontmatterStatus Status { get; }

    /// <summary>Keys in ordinal case; each value is a list (a scalar is a one-item list).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Values { get; }

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Empty =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    public static readonly Frontmatter None = new(FrontmatterStatus.None, Empty);
    public static readonly Frontmatter Malformed = new(FrontmatterStatus.Malformed, Empty);

    /// <summary>Maximum number of front matter lines read before the block is treated as malformed.</summary>
    public const int MaxLines = 200;

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_.-]*)[ \t]*:(?:[ \t]+(.*)|)$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyLine();

    public static Frontmatter Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.StartsWith((char)0xFEFF))
        {
            text = text[1..];
        }

        var lines = text.Split('\n');
        if (lines.Length == 0 || lines[0].TrimEnd('\r', ' ', '\t') != "---")
        {
            return None;
        }

        var values = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        string? listKey = null;
        for (var i = 1; i < lines.Length; i++)
        {
            if (i > MaxLines)
            {
                return Malformed;
            }

            var line = lines[i].TrimEnd('\r');
            var trimmed = line.Trim();
            if (trimmed is "---" or "...")
            {
                return new Frontmatter(FrontmatterStatus.Valid, values.ToDictionary(
                    kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value.AsReadOnly(), StringComparer.Ordinal));
            }

            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            if (listKey is not null && (trimmed == "-" || trimmed.StartsWith("- ", StringComparison.Ordinal)))
            {
                var item = Unquote(trimmed[1..].Trim());
                if (item is null)
                {
                    return Malformed;
                }

                if (item.Length > 0)
                {
                    values[listKey].Add(item);
                }

                continue;
            }

            if (char.IsWhiteSpace(line[0]))
            {
                return Malformed; // nested mappings and continuation lines are not supported
            }

            var match = KeyLine().Match(line);
            if (!match.Success)
            {
                return Malformed;
            }

            var key = match.Groups[1].Value;
            if (values.ContainsKey(key))
            {
                return Malformed;
            }

            var raw = match.Groups[2].Value.Trim();
            var parsed = new List<string>();
            listKey = null;
            if (raw.Length == 0)
            {
                listKey = key;
            }
            else if (raw.StartsWith('['))
            {
                if (!raw.EndsWith(']'))
                {
                    return Malformed;
                }

                foreach (var part in raw[1..^1].Split(','))
                {
                    var item = Unquote(part.Trim());
                    if (item is null)
                    {
                        return Malformed;
                    }

                    if (item.Length > 0)
                    {
                        parsed.Add(item);
                    }
                }
            }
            else
            {
                var item = Unquote(StripComment(raw));
                if (item is null)
                {
                    return Malformed;
                }

                parsed.Add(item);
            }

            values[key] = parsed;
        }

        return Malformed; // no closing delimiter
    }

    /// <summary>Returns the scalar value of a key, or null when absent or a list.</summary>
    public string? Scalar(string key) =>
        Values.TryGetValue(key, out var v) && v.Count == 1 ? v[0] : null;

    /// <summary>Returns all items of a key, splitting comma-separated scalars (Cursor writes globs that way).</summary>
    public IReadOnlyList<string> Items(string key)
    {
        if (!Values.TryGetValue(key, out var v))
        {
            return [];
        }

        return [.. v.SelectMany(x => x.Split(',')).Select(x => x.Trim()).Where(x => x.Length > 0)];
    }

    public bool IsTrue(string key) => string.Equals(Scalar(key), "true", StringComparison.OrdinalIgnoreCase);

    private static string StripComment(string raw)
    {
        if (raw.StartsWith('"') || raw.StartsWith('\''))
        {
            return raw;
        }

        var hash = raw.IndexOf(" #", StringComparison.Ordinal);
        return hash >= 0 ? raw[..hash].TrimEnd() : raw;
    }

    /// <summary>Removes matching quotes; returns null for an unterminated quote.</summary>
    private static string? Unquote(string value)
    {
        if (value.Length == 0)
        {
            return value;
        }

        var q = value[0];
        if (q is not ('"' or '\''))
        {
            return value;
        }

        if (value.Length < 2 || value[^1] != q)
        {
            return null;
        }

        var inner = value[1..^1];
        return q == '\'' ? inner.Replace("''", "'", StringComparison.Ordinal) : inner.Replace("\\\"", "\"", StringComparison.Ordinal);
    }
}
