using System.Text;
using System.Text.RegularExpressions;

namespace AgentContextBudget;

/// <summary>
/// A path pattern relative to the scan root, matched case-sensitively against '/'-separated paths.
/// <c>*</c> matches within one path segment, <c>?</c> matches one character other than '/',
/// and <c>**</c> as a whole segment matches any number of segments (including none).
/// A pattern without '/' matches a name at any depth, like .gitignore.
/// </summary>
internal sealed class Glob
{
    private readonly Regex _regex;

    private Glob(string pattern, Regex regex)
    {
        Pattern = pattern;
        _regex = regex;
    }

    public string Pattern { get; }

    public bool IsMatch(string path) => _regex.IsMatch(path);

    /// <summary>Parses a pattern or throws <see cref="FormatException"/> with a user-facing message.</summary>
    public static Glob Parse(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var p = pattern.Replace('\\', '/').Trim();
        while (p.StartsWith("./", StringComparison.Ordinal))
        {
            p = p[2..];
        }

        p = p.TrimEnd('/');
        if (p.Length == 0)
        {
            throw new FormatException($"empty pattern '{pattern}'");
        }

        if (p.StartsWith('/') || (p.Length >= 2 && p[1] == ':'))
        {
            throw new FormatException($"pattern '{pattern}' must be relative to the scan root");
        }

        var segments = p.Split('/');
        if (segments.Any(s => s is ".." or "." || s.Length == 0))
        {
            throw new FormatException($"pattern '{pattern}' may not contain '.', '..' or empty segments");
        }

        if (!p.Contains('/', StringComparison.Ordinal))
        {
            segments = ["**", .. segments];
        }

        var sb = new StringBuilder("^");
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var last = i == segments.Length - 1;
            if (segment == "**")
            {
                sb.Append(last ? ".*" : "(?:[^/]+/)*");
                continue;
            }

            if (segment.Contains("**", StringComparison.Ordinal))
            {
                throw new FormatException($"pattern '{pattern}': '**' must be a whole path segment");
            }

            foreach (var c in segment)
            {
                sb.Append(c switch
                {
                    '*' => "[^/]*",
                    '?' => "[^/]",
                    _ => Regex.Escape(c.ToString()),
                });
            }

            if (!last)
            {
                sb.Append('/');
            }
        }

        sb.Append('$');
        return new Glob(pattern, new Regex(sb.ToString(), RegexOptions.CultureInvariant | RegexOptions.NonBacktracking));
    }
}
