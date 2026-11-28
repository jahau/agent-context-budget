using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AgentContextBudget;

/// <summary>
/// Writes the versioned JSON report (schemas/report-v1.schema.json). Property order is fixed,
/// arrays are sorted, numbers are culture-invariant and newlines are LF, so the same input gives
/// byte-identical output on every platform. There are no timestamps or absolute paths.
/// </summary>
internal static class JsonReport
{
    public static string Render(Report report)
    {
        ArgumentNullException.ThrowIfNull(report);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            Write(w, report);
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void Write(Utf8JsonWriter w, Report r)
    {
        var o = r.Options;
        w.WriteStartObject();
        w.WriteString("schema_version", Report.SchemaVersion);
        w.WriteStartObject("tool");
        w.WriteString("name", "agent-context-budget");
        w.WriteString("version", r.ToolVersion);
        w.WriteEndObject();
        w.WriteString("root", ".");

        w.WriteStartObject("settings");
        w.WriteNumber("max_depth", o.MaxDepth);
        w.WriteNumber("max_entries", o.MaxEntries);
        w.WriteNumber("max_file_bytes", o.MaxFileBytes);
        w.WriteBoolean("default_excludes", o.DefaultExcludes);
        WriteStrings(w, "include", r.IncludePatterns);
        WriteStrings(w, "exclude", r.ExcludePatterns);
        w.WriteEndObject();

        w.WriteStartObject("token_estimate");
        w.WriteString("method", "characters-per-token");
        WriteDecimal(w, "chars_per_token", o.CharsPerToken);
        w.WriteString("note", Report.EstimateNote);
        w.WriteEndObject();

        w.WriteStartObject("summary");
        w.WriteNumber("entries_scanned", r.Scan.EntriesScanned);
        WriteTotals(w, "all", r.All);
        w.WriteStartObject("by_load");
        foreach (var load in EnumNames.LoadOrder)
        {
            WriteTotals(w, load.Name(), r.ByLoad(load));
        }

        w.WriteEndObject();
        w.WriteStartArray("by_family");
        foreach (var family in Kinds.Families)
        {
            w.WriteStartObject();
            w.WriteString("family", family);
            WriteTotals(w, "all", r.ByFamily(family));
            WriteTotals(w, "always", r.ByFamily(family, alwaysOnly: true));
            w.WriteEndObject();
        }

        w.WriteEndArray();
        var (dupBytes, dupTokens) = r.DuplicateOverhead;
        w.WriteStartObject("duplicate_overhead");
        w.WriteNumber("bytes", dupBytes);
        w.WriteNumber("estimated_tokens", dupTokens);
        w.WriteEndObject();
        w.WriteString("load_note", Report.LoadNote);
        w.WriteEndObject();

        w.WriteStartArray("files");
        foreach (var f in r.Scan.Files)
        {
            w.WriteStartObject();
            w.WriteString("path", Text.SafeJson(f.Path));
            w.WriteString("kind", f.Kind.Id);
            w.WriteString("family", f.Kind.Family);
            w.WriteString("load", f.Load.Name());
            w.WriteString("load_reason", f.LoadReason);
            w.WriteString("frontmatter", f.Frontmatter.Name());
            w.WriteNumber("bytes", f.Size.Bytes);
            w.WriteNumber("lines", f.Size.Lines);
            w.WriteNumber("characters", f.Size.Characters);
            w.WriteNumber("estimated_tokens", f.Size.EstimatedTokens);
            w.WriteBoolean("invalid_utf8", f.Size.InvalidUtf8);
            w.WriteString("sha256", f.Sha256);
            WriteNullableInt(w, "duplicate_group", f.DuplicateGroup);
            WriteNullableInt(w, "possible_imports", f.PossibleImports);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("duplicates");
        foreach (var d in r.Duplicates)
        {
            w.WriteStartObject();
            w.WriteNumber("group", d.Group);
            w.WriteString("sha256", d.Sha256);
            w.WriteNumber("bytes", d.Bytes);
            w.WriteNumber("estimated_tokens", d.EstimatedTokens);
            w.WriteStartArray("paths");
            foreach (var p in d.Paths)
            {
                w.WriteStringValue(Text.SafeJson(p));
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("skipped");
        foreach (var s in r.Scan.Skipped)
        {
            w.WriteStartObject();
            w.WriteString("path", Text.SafeJson(s.Path));
            w.WriteString("reason", s.Reason);
            if (s.Bytes is { } b)
            {
                w.WriteNumber("bytes", b);
            }
            else
            {
                w.WriteNull("bytes");
            }

            w.WriteEndObject();
        }

        w.WriteEndArray();

        w.WriteStartArray("warnings");
        foreach (var warning in r.Scan.Warnings)
        {
            w.WriteStartObject();
            w.WriteString("code", warning.Code);
            w.WriteString("message", warning.Message);
            w.WriteEndObject();
        }

        w.WriteEndArray();

        if (r.Budget is { } budget)
        {
            w.WriteStartObject("budget");
            w.WriteString("scope", budget.ScopeName);
            w.WriteNumber("max_tokens", budget.MaxTokens);
            w.WriteNumber("estimated_tokens", budget.EstimatedTokens);
            w.WriteBoolean("exceeded", budget.Exceeded);
            w.WriteEndObject();
        }
        else
        {
            w.WriteNull("budget");
        }

        w.WriteEndObject();
    }

    private static void WriteTotals(Utf8JsonWriter w, string name, Totals t)
    {
        w.WriteStartObject(name);
        w.WriteNumber("files", t.Files);
        w.WriteNumber("bytes", t.Bytes);
        w.WriteNumber("lines", t.Lines);
        w.WriteNumber("characters", t.Characters);
        w.WriteNumber("estimated_tokens", t.EstimatedTokens);
        w.WriteEndObject();
    }

    private static void WriteStrings(Utf8JsonWriter w, string name, IEnumerable<string> values)
    {
        w.WriteStartArray(name);
        foreach (var v in values)
        {
            w.WriteStringValue(Text.SafeJson(v));
        }

        w.WriteEndArray();
    }

    private static void WriteNullableInt(Utf8JsonWriter w, string name, int? value)
    {
        if (value is { } v)
        {
            w.WriteNumber(name, v);
        }
        else
        {
            w.WriteNull(name);
        }
    }

    /// <summary>Writes a number with a stable, shortest round-trip invariant representation (4 becomes 4.0).</summary>
    private static void WriteDecimal(Utf8JsonWriter w, string name, double value)
    {
        var s = value.ToString("R", CultureInfo.InvariantCulture);
        if (!s.Contains('.', StringComparison.Ordinal) && !s.Contains('E', StringComparison.Ordinal))
        {
            s += ".0";
        }

        w.WritePropertyName(name);
        w.WriteRawValue(s);
    }
}
