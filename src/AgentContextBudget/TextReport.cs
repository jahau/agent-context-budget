using System.Globalization;
using System.Text;

namespace AgentContextBudget;

/// <summary>Human-readable report. Deterministic: LF newlines, invariant numbers, no colours or timestamps.</summary>
internal static class TextReport
{
    public static string Render(Report report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var o = new StringBuilder();
        var files = report.Scan.Files;
        var cpt = report.Options.CharsPerToken.ToString("0.0##", CultureInfo.InvariantCulture);

        Line(o, $"agent-context-budget {report.ToolVersion}");
        Line(o, $"Root: .  Instruction files: {files.Count}  Skipped: {report.Scan.Skipped.Count}  Entries scanned: {Text.N(report.Scan.EntriesScanned)}");
        Line(o);

        if (files.Count == 0)
        {
            Line(o, "No instruction files found.");
        }
        else
        {
            var rows = files.Select(f => new[]
            {
                Text.SafeTerminal(f.Path) + (f.DuplicateGroup is { } g ? $" [dup {g}]" : string.Empty),
                f.Kind.Id,
                f.Load.Name(),
                Text.N(f.Size.Bytes),
                Text.N(f.Size.Lines),
                Text.N(f.Size.EstimatedTokens),
            }).ToList();
            Table(o, ["PATH", "KIND", "LOAD", "BYTES", "LINES", "~TOKENS"], rows, rightAligned: 3, indent: string.Empty);

            Line(o);
            Line(o, "Totals by load hint");
            var totals = EnumNames.LoadOrder
                .Select(l => (Name: l.Name(), T: report.ByLoad(l)))
                .Where(x => x.T.Files > 0)
                .Append((Name: "all", T: report.All))
                .Select(x => new[] { x.Name, Text.N(x.T.Files), Text.N(x.T.Bytes), Text.N(x.T.Lines), Text.N(x.T.EstimatedTokens) })
                .ToList();
            Table(o, ["LOAD", "FILES", "BYTES", "LINES", "~TOKENS"], totals, rightAligned: 1, indent: "  ");

            Line(o);
            Line(o, "By family");
            var families = Kinds.Families
                .Select(f => (Family: f, All: report.ByFamily(f), Always: report.ByFamily(f, alwaysOnly: true)))
                .Where(x => x.All.Files > 0)
                .Select(x => new[] { x.Family, Text.N(x.All.Files), Text.N(x.All.EstimatedTokens), Text.N(x.Always.EstimatedTokens) })
                .ToList();
            Table(o, ["FAMILY", "FILES", "~TOKENS", "ALWAYS ~TOKENS"], families, rightAligned: 1, indent: "  ");
        }

        if (report.Duplicates.Count > 0)
        {
            var (dupBytes, dupTokens) = report.DuplicateOverhead;
            Line(o);
            Line(o, $"Exact duplicates (identical bytes; extra copies: {Text.N(dupBytes)} bytes, ~{Text.N(dupTokens)} tokens)");
            foreach (var d in report.Duplicates)
            {
                Line(o, $"  dup {d.Group}: {d.Paths.Count} files, {Text.N(d.Bytes)} bytes each, sha256 {d.Sha256[..12]}");
                foreach (var p in d.Paths)
                {
                    Line(o, $"    {Text.SafeTerminal(p)}");
                }
            }
        }

        if (report.Scan.Skipped.Count > 0)
        {
            Line(o);
            Line(o, "Skipped (not counted)");
            foreach (var s in report.Scan.Skipped)
            {
                var detail = s.Reason switch
                {
                    "too-large" => $"larger than --max-file-bytes {Text.N(report.Options.MaxFileBytes)}",
                    "binary" => "contains NUL bytes",
                    "symlink" => "symbolic link or junction, not followed",
                    "unreadable" => "could not be read",
                    "unreadable-directory" => "directory could not be listed",
                    _ => s.Reason,
                };
                Line(o, $"  {Text.SafeTerminal(s.Path)}  {s.Reason}: {detail}");
            }
        }

        var invalid = files.Where(f => f.Size.InvalidUtf8).ToList();
        var malformed = files.Where(f => f.Frontmatter == FrontmatterStatus.Malformed).ToList();
        if (report.Scan.Warnings.Count > 0 || invalid.Count > 0 || malformed.Count > 0)
        {
            Line(o);
            Line(o, "Warnings");
            foreach (var w in report.Scan.Warnings)
            {
                Line(o, $"  {w.Code}: {w.Message}");
            }

            foreach (var f in invalid)
            {
                Line(o, $"  invalid-utf8: {Text.SafeTerminal(f.Path)} is not valid UTF-8; invalid bytes were counted as U+FFFD.");
            }

            foreach (var f in malformed)
            {
                Line(o, $"  malformed-frontmatter: {Text.SafeTerminal(f.Path)} has front matter this tool cannot parse; load hint is unknown.");
            }
        }

        if (report.Budget is { } b)
        {
            Line(o);
            Line(o, b.Exceeded
                ? $"Budget EXCEEDED: ~{Text.N(b.EstimatedTokens)} estimated tokens ({b.ScopeName}) > --max-tokens {Text.N(b.MaxTokens)}"
                : $"Budget ok: ~{Text.N(b.EstimatedTokens)} estimated tokens ({b.ScopeName}) <= --max-tokens {Text.N(b.MaxTokens)}");
        }

        Line(o);
        Line(o, $"~TOKENS = ceil(characters / {cpt}): an estimate, not the output of any model's tokenizer.");
        Line(o, "Actual context use depends on the agent, the model's tokenizer and what the agent loads in a session.");
        Line(o, Report.LoadNote);
        return o.ToString();
    }

    private static void Line(StringBuilder o, string text = "") => o.Append(text).Append('\n');

    private static void Table(StringBuilder o, string[] header, List<string[]> rows, int rightAligned, string indent)
    {
        var widths = header.Select((h, i) => Math.Max(h.Length, rows.Count == 0 ? 0 : rows.Max(r => r[i].Length))).ToArray();
        void Row(string[] cells)
        {
            var sb = new StringBuilder(indent);
            for (var i = 0; i < cells.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append("  ");
                }

                sb.Append(i >= rightAligned ? cells[i].PadLeft(widths[i]) : cells[i].PadRight(widths[i]));
            }

            Line(o, sb.ToString().TrimEnd());
        }

        Row(header);
        foreach (var r in rows)
        {
            Row(r);
        }
    }
}
