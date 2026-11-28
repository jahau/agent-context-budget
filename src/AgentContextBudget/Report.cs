namespace AgentContextBudget;

/// <summary>Everything a renderer needs. Holds paths, counts and hashes, never file contents.</summary>
internal sealed record Report(
    string ToolVersion,
    ScanOptions Options,
    IReadOnlyList<string> IncludePatterns,
    IReadOnlyList<string> ExcludePatterns,
    ScanResult Scan,
    IReadOnlyList<DuplicateGroup> Duplicates,
    Budget? Budget)
{
    public const string SchemaVersion = "1.0";

    public static Report Build(string toolVersion, ScanOptions options, ScanResult scan, long? maxTokens, BudgetScope scope)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(scan);

        var groups = scan.Files
            .GroupBy(f => f.Sha256, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.OrderBy(f => f.Path, StringComparer.Ordinal).ToList())
            .OrderBy(g => g[0].Path, StringComparer.Ordinal)
            .ToList();

        var duplicates = new List<DuplicateGroup>();
        for (var i = 0; i < groups.Count; i++)
        {
            var members = groups[i];
            foreach (var file in members)
            {
                file.DuplicateGroup = i + 1;
            }

            var first = members[0];
            duplicates.Add(new DuplicateGroup(i + 1, first.Sha256, first.Size.Bytes, first.Size.EstimatedTokens,
                [.. members.Select(f => f.Path)]));
        }

        Budget? budget = null;
        if (maxTokens is { } max)
        {
            var files = scope == BudgetScope.All ? scan.Files : scan.Files.Where(f => f.Load == LoadHint.Always);
            budget = new Budget(max, scope, Totals.Of(files).EstimatedTokens);
        }

        return new Report(toolVersion, options,
            [.. options.Include.Select(g => g.Pattern)], [.. options.Exclude.Select(g => g.Pattern)],
            scan, duplicates, budget);
    }

    public Totals All => Totals.Of(Scan.Files);

    public Totals ByLoad(LoadHint load) => Totals.Of(Scan.Files.Where(f => f.Load == load));

    public Totals ByFamily(string family, bool alwaysOnly = false) =>
        Totals.Of(Scan.Files.Where(f => f.Kind.Family == family && (!alwaysOnly || f.Load == LoadHint.Always)));

    /// <summary>Bytes and estimated tokens taken by the second and later copies in each duplicate group.</summary>
    public (long Bytes, long EstimatedTokens) DuplicateOverhead => (
        Duplicates.Sum(d => d.Bytes * (d.Paths.Count - 1)),
        Duplicates.Sum(d => d.EstimatedTokens * (d.Paths.Count - 1)));

    public const string EstimateNote =
        "Token counts are estimates (ceil(characters / chars_per_token)), not the output of any model's tokenizer.";

    public const string LoadNote =
        "Load hints come from file-naming conventions and front matter, not from observing an agent; " +
        "each agent reads only its own instruction files.";
}
