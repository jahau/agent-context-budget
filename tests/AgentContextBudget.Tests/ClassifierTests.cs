namespace AgentContextBudget.Tests;

public class ClassifierTests
{
    [Theory]
    [InlineData("AGENTS.md", "agents-md")]
    [InlineData("a/b/AGENTS.md", "agents-md")]
    [InlineData("CLAUDE.md", "claude-md")]
    [InlineData("pkg/CLAUDE.md", "claude-md")]
    [InlineData("CLAUDE.local.md", "claude-local-md")]
    [InlineData(".claude/CLAUDE.md", "claude-dir-md")]
    [InlineData(".github/copilot-instructions.md", "copilot-instructions")]
    [InlineData(".github/instructions/a.instructions.md", "copilot-path-instructions")]
    [InlineData(".github/instructions/x/y/a.instructions.md", "copilot-path-instructions")]
    [InlineData(".cursor/rules/a.mdc", "cursor-rule")]
    [InlineData(".cursor/rules/sub/a.mdc", "cursor-rule")]
    [InlineData("packages/web/.cursor/rules/a.mdc", "cursor-rule")]
    [InlineData(".cursorrules", "cursor-legacy-rules")]
    public void Recognises(string path, string kind) => Assert.Equal(kind, Classifier.Recognise(path)?.Id);

    [Theory]
    [InlineData("agents.md")]
    [InlineData("Agents.md")]
    [InlineData("AGENTS.markdown")]
    [InlineData("claude.md")]
    [InlineData("README.md")]
    [InlineData("docs/copilot-instructions.md")]
    [InlineData("sub/.github/copilot-instructions.md")]
    [InlineData(".github/instructions/.instructions.md")]
    [InlineData(".github/instructions/a.md")]
    [InlineData(".cursor/rules/.mdc")]
    [InlineData(".cursor/a.mdc")]
    [InlineData("rules/a.mdc")]
    [InlineData("sub/.cursorrules")]
    public void IgnoresOtherFiles(string path) => Assert.Null(Classifier.Recognise(path));

    [Theory]
    [InlineData("AGENTS.md", "", "always", "root-file")]
    [InlineData("pkg/AGENTS.md", "", "conditional", "nested-directory")]
    [InlineData("CLAUDE.local.md", "", "always", "root-file")]
    [InlineData(".claude/CLAUDE.md", "", "always", "root-file")]
    [InlineData("pkg/.claude/CLAUDE.md", "", "conditional", "nested-directory")]
    [InlineData(".github/copilot-instructions.md", "", "always", "repository-wide")]
    [InlineData(".github/instructions/a.instructions.md", "---\napplyTo: \"**/*.ts\"\n---\n", "conditional", "apply-to")]
    [InlineData(".github/instructions/a.instructions.md", "no front matter", "manual", "no-apply-to")]
    [InlineData(".github/instructions/a.instructions.md", "---\napplyTo: [\n---\n", "unknown", "malformed-frontmatter")]
    [InlineData(".cursor/rules/a.mdc", "---\nalwaysApply: true\nglobs: x\n---\n", "always", "always-apply")]
    [InlineData(".cursor/rules/a.mdc", "---\nalwaysApply: false\nglobs: \"*.ts\"\n---\n", "conditional", "globs")]
    [InlineData(".cursor/rules/a.mdc", "---\ndescription: When migrating\n---\n", "conditional", "description")]
    [InlineData(".cursor/rules/a.mdc", "---\nalwaysApply: false\nglobs:\n---\n", "manual", "no-activation")]
    [InlineData(".cursor/rules/a.mdc", "no front matter", "manual", "no-activation")]
    [InlineData(".cursor/rules/a.mdc", "---\nalwaysApply: true\n", "unknown", "malformed-frontmatter")]
    [InlineData(".cursorrules", "", "always", "root-file")]
    public void LoadHints(string path, string text, string load, string reason)
    {
        var kind = Classifier.Recognise(path)!;
        var (hint, why) = Classifier.LoadHintFor(kind, path, Frontmatter.Parse(text));
        Assert.Equal(load, hint.Name());
        Assert.Equal(reason, why);
    }

    [Fact]
    public void CustomFilesHaveUnknownLoad()
    {
        var (hint, why) = Classifier.LoadHintFor(Kinds.Custom, "docs/x.md", Frontmatter.None);
        Assert.Equal((LoadHint.Unknown, "included"), (hint, why));
    }
}
