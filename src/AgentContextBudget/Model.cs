namespace AgentContextBudget;

/// <summary>A recognised kind of instruction file.</summary>
internal sealed record InstructionKind(string Id, string Family, string Description);

internal static class Kinds
{
    public static readonly InstructionKind AgentsMd = new("agents-md", "agents-md", "AGENTS.md");
    public static readonly InstructionKind ClaudeMd = new("claude-md", "claude", "CLAUDE.md");
    public static readonly InstructionKind ClaudeLocalMd = new("claude-local-md", "claude", "CLAUDE.local.md");
    public static readonly InstructionKind ClaudeDirMd = new("claude-dir-md", "claude", ".claude/CLAUDE.md");
    public static readonly InstructionKind CopilotRepository = new("copilot-instructions", "copilot", ".github/copilot-instructions.md");
    public static readonly InstructionKind CopilotPath = new("copilot-path-instructions", "copilot", ".github/instructions/**/*.instructions.md");
    public static readonly InstructionKind CursorRule = new("cursor-rule", "cursor", ".cursor/rules/**/*.mdc");
    public static readonly InstructionKind CursorLegacy = new("cursor-legacy-rules", "cursor", ".cursorrules");
    public static readonly InstructionKind Custom = new("custom", "custom", "matched by --include");

    /// <summary>Families in report order.</summary>
    public static readonly IReadOnlyList<string> Families = ["agents-md", "claude", "copilot", "cursor", "custom"];
}

/// <summary>When an agent is expected to load a file, by naming convention or front matter.</summary>
internal enum LoadHint
{
    Always,
    Conditional,
    Manual,
    Unknown,
}

internal enum FrontmatterStatus
{
    None,
    Valid,
    Malformed,
}

internal static class EnumNames
{
    public static string Name(this LoadHint hint) => hint switch
    {
        LoadHint.Always => "always",
        LoadHint.Conditional => "conditional",
        LoadHint.Manual => "manual",
        _ => "unknown",
    };

    public static string Name(this FrontmatterStatus status) => status switch
    {
        FrontmatterStatus.Valid => "valid",
        FrontmatterStatus.Malformed => "malformed",
        _ => "none",
    };

    public static readonly IReadOnlyList<LoadHint> LoadOrder = [LoadHint.Always, LoadHint.Conditional, LoadHint.Manual, LoadHint.Unknown];
}

/// <summary>Size measurements of one file. Token counts are estimates.</summary>
internal sealed record Measurement(long Bytes, long Lines, long Characters, long EstimatedTokens, bool InvalidUtf8);

/// <summary>One inventoried instruction file. Never holds the file's text.</summary>
internal sealed record InstructionFile(
    string Path,
    InstructionKind Kind,
    LoadHint Load,
    string LoadReason,
    FrontmatterStatus Frontmatter,
    Measurement Size,
    string Sha256,
    int? PossibleImports)
{
    public int? DuplicateGroup { get; set; }
}

internal sealed record SkippedEntry(string Path, string Reason, long? Bytes);

internal sealed record ScanWarning(string Code, string Message);

internal sealed record ScanResult(
    IReadOnlyList<InstructionFile> Files,
    IReadOnlyList<SkippedEntry> Skipped,
    IReadOnlyList<ScanWarning> Warnings,
    long EntriesScanned);

internal sealed record Totals(long Files, long Bytes, long Lines, long Characters, long EstimatedTokens)
{
    public static readonly Totals Zero = new(0, 0, 0, 0, 0);

    public static Totals Of(IEnumerable<InstructionFile> files) => files.Aggregate(Zero, (t, f) => new Totals(
        t.Files + 1, t.Bytes + f.Size.Bytes, t.Lines + f.Size.Lines, t.Characters + f.Size.Characters,
        t.EstimatedTokens + f.Size.EstimatedTokens));
}

internal sealed record DuplicateGroup(int Group, string Sha256, long Bytes, long EstimatedTokens, IReadOnlyList<string> Paths);

internal enum BudgetScope
{
    Always,
    All,
}

internal sealed record Budget(long MaxTokens, BudgetScope Scope, long EstimatedTokens)
{
    public bool Exceeded => EstimatedTokens > MaxTokens;

    public string ScopeName => Scope == BudgetScope.All ? "all" : "always";
}
