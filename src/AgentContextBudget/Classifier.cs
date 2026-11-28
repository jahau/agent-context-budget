namespace AgentContextBudget;

/// <summary>
/// Recognises instruction files by path and derives a load hint from naming conventions and
/// front matter. Names are matched case-sensitively on every platform, so results do not depend
/// on the file system. See docs/discovery.md for the conventions behind each rule.
/// </summary>
internal static class Classifier
{
    /// <summary>Returns the kind of a recognised instruction file, or null. <paramref name="path"/> uses '/' separators.</summary>
    public static InstructionKind? Recognise(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var slash = path.LastIndexOf('/');
        var name = slash < 0 ? path : path[(slash + 1)..];
        var parent = slash < 0 ? string.Empty : path[..slash];
        var parentName = parent[(parent.LastIndexOf('/') + 1)..];

        switch (name)
        {
            case "AGENTS.md":
                return Kinds.AgentsMd;
            case "CLAUDE.md":
                return parentName == ".claude" ? Kinds.ClaudeDirMd : Kinds.ClaudeMd;
            case "CLAUDE.local.md":
                return Kinds.ClaudeLocalMd;
            case ".cursorrules" when parent.Length == 0:
                return Kinds.CursorLegacy;
        }

        if (path == ".github/copilot-instructions.md")
        {
            return Kinds.CopilotRepository;
        }

        if (path.StartsWith(".github/instructions/", StringComparison.Ordinal)
            && name.EndsWith(".instructions.md", StringComparison.Ordinal)
            && name.Length > ".instructions.md".Length)
        {
            return Kinds.CopilotPath;
        }

        if (name.EndsWith(".mdc", StringComparison.Ordinal) && name.Length > ".mdc".Length && InCursorRules(path))
        {
            return Kinds.CursorRule;
        }

        return null;
    }

    private static bool InCursorRules(string path)
    {
        var segments = path.Split('/');
        for (var i = 0; i < segments.Length - 2; i++)
        {
            if (segments[i] == ".cursor" && segments[i + 1] == "rules")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Derives when an agent is expected to load the file. This is a hint, not observed behaviour.</summary>
    public static (LoadHint Load, string Reason) LoadHintFor(InstructionKind kind, string path, Frontmatter frontmatter)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(frontmatter);
        var atRoot = !path.Contains('/', StringComparison.Ordinal);

        if (kind == Kinds.AgentsMd || kind == Kinds.ClaudeMd || kind == Kinds.ClaudeLocalMd)
        {
            return atRoot ? (LoadHint.Always, "root-file") : (LoadHint.Conditional, "nested-directory");
        }

        if (kind == Kinds.ClaudeDirMd)
        {
            return path == ".claude/CLAUDE.md" ? (LoadHint.Always, "root-file") : (LoadHint.Conditional, "nested-directory");
        }

        if (kind == Kinds.CopilotRepository)
        {
            return (LoadHint.Always, "repository-wide");
        }

        if (kind == Kinds.CursorLegacy)
        {
            return (LoadHint.Always, "root-file");
        }

        if (kind == Kinds.CopilotPath)
        {
            return frontmatter.Status switch
            {
                FrontmatterStatus.Malformed => (LoadHint.Unknown, "malformed-frontmatter"),
                _ when frontmatter.Items("applyTo").Count > 0 => (LoadHint.Conditional, "apply-to"),
                _ => (LoadHint.Manual, "no-apply-to"),
            };
        }

        if (kind == Kinds.CursorRule)
        {
            return frontmatter.Status switch
            {
                FrontmatterStatus.Malformed => (LoadHint.Unknown, "malformed-frontmatter"),
                _ when frontmatter.IsTrue("alwaysApply") => (LoadHint.Always, "always-apply"),
                _ when frontmatter.Items("globs").Count > 0 => (LoadHint.Conditional, "globs"),
                _ when !string.IsNullOrWhiteSpace(frontmatter.Scalar("description")) => (LoadHint.Conditional, "description"),
                _ => (LoadHint.Manual, "no-activation"),
            };
        }

        return (LoadHint.Unknown, "included");
    }
}
