namespace AgentContextBudget.Tests;

public class ScannerTests
{
    private static ScanResult Basic(ScanOptions? options = null) => Run.Scan(Repo.Fixture("basic"), options);

    [Fact]
    public void FindsEveryRecognisedFileInOrdinalOrder()
    {
        var paths = Basic().Files.Select(f => f.Path).ToList();
        Assert.Equal(
        [
            ".claude/CLAUDE.md", ".cursor/rules/always.mdc", ".cursor/rules/broken.mdc", ".cursor/rules/manual.mdc",
            ".cursor/rules/requested.mdc", ".cursor/rules/typescript.mdc", ".cursorrules",
            ".github/copilot-instructions.md", ".github/instructions/frontend.instructions.md",
            ".github/instructions/manual.instructions.md", "AGENTS.md", "CLAUDE.local.md", "CLAUDE.md",
            "packages/api/AGENTS.md", "packages/legacy/AGENTS.md", "packages/web/AGENTS.md", "packages/web/CLAUDE.md",
        ], paths);
    }

    [Fact]
    public void DefaultExcludesSkipNodeModulesAndCanBeDisabled()
    {
        Assert.DoesNotContain(Basic().Files, f => f.Path.StartsWith("node_modules/", StringComparison.Ordinal));
        Assert.Contains(Basic(new ScanOptions { DefaultExcludes = false }).Files, f => f.Path == "node_modules/some-package/AGENTS.md");
    }

    [Fact]
    public void IncludeAddsCustomFilesAndExcludePrunes()
    {
        var result = Basic(new ScanOptions
        {
            Include = [Glob.Parse("docs/ai/*.md")],
            Exclude = [Glob.Parse("packages"), Glob.Parse(".cursor/rules/broken.mdc")],
        });
        var custom = Assert.Single(result.Files, f => f.Kind == Kinds.Custom);
        Assert.Equal("docs/ai/review-guide.md", custom.Path);
        Assert.DoesNotContain(result.Files, f => f.Path.StartsWith("packages/", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Files, f => f.Path == ".cursor/rules/broken.mdc");
    }

    [Fact]
    public void LowerCaseNamesAreNotRecognised() =>
        Assert.DoesNotContain(Basic().Files, f => f.Path == "docs/agents.md");

    [Fact]
    public void MeasuresCrlfBomFileExactly()
    {
        var f = Basic().Files.Single(x => x.Path == "packages/web/CLAUDE.md");
        Assert.Equal(85, f.Size.Bytes);
        Assert.Equal(4, f.Size.Lines);
        Assert.Equal(82, f.Size.Characters); // ASCII text: 85 bytes minus the 3-byte BOM; CRs are characters
        Assert.Equal(21, f.Size.EstimatedTokens);
        Assert.False(f.Size.InvalidUtf8);
    }

    [Fact]
    public void FlagsInvalidUtf8()
    {
        var f = Basic().Files.Single(x => x.Path == "packages/legacy/AGENTS.md");
        Assert.True(f.Size.InvalidUtf8);
    }

    [Fact]
    public void CountsClaudeImportsWithoutFollowingThem()
    {
        var files = Basic().Files;
        Assert.Equal(2, files.Single(x => x.Path == "CLAUDE.md").PossibleImports);
        Assert.Null(files.Single(x => x.Path == "AGENTS.md").PossibleImports);
        Assert.DoesNotContain(files, x => x.Path.StartsWith("docs/style", StringComparison.Ordinal));
    }

    [Fact]
    public void SkipsLargeAndBinaryFilesWithoutCountingThem()
    {
        using var t = new TempTree();
        t.Write("AGENTS.md", new string('x', 200));
        t.WriteBytes("CLAUDE.md", [(byte)'a', 0, (byte)'b']);
        t.Write("small/AGENTS.md", "ok\n");
        var result = Run.Scan(t.Root, new ScanOptions { MaxFileBytes = 100 });
        Assert.Equal(["small/AGENTS.md"], result.Files.Select(f => f.Path));
        Assert.Equal(
            [new SkippedEntry("AGENTS.md", "too-large", 200), new SkippedEntry("CLAUDE.md", "binary", 3)],
            result.Skipped);
    }

    [Fact]
    public void DepthLimitIsReported()
    {
        using var t = new TempTree();
        t.Write("a/AGENTS.md", "1");
        t.Write("a/b/AGENTS.md", "2");
        t.Write("a/b/c/AGENTS.md", "3");
        var result = Run.Scan(t.Root, new ScanOptions { MaxDepth = 1 });
        Assert.Equal(["a/AGENTS.md"], result.Files.Select(f => f.Path));
        var warning = Assert.Single(result.Warnings);
        Assert.Equal("depth-limit", warning.Code);
        Assert.Contains("1 directory deeper than --max-depth 1", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EntryLimitStopsDeterministically()
    {
        using var t = new TempTree();
        foreach (var name in new[] { "d", "a", "c", "b" })
        {
            t.Write($"{name}/AGENTS.md", name);
        }

        // Entries are visited in ordinal order: a, a/AGENTS.md, b, b/AGENTS.md, c ...
        var result = Run.Scan(t.Root, new ScanOptions { MaxEntries = 4 });
        Assert.Equal(["a/AGENTS.md", "b/AGENTS.md"], result.Files.Select(f => f.Path));
        Assert.Equal(4, result.EntriesScanned);
        Assert.Equal("entry-limit", Assert.Single(result.Warnings).Code);
    }

    [Fact]
    public void DirectoryLinksAreNotFollowed()
    {
        using var outside = new TempTree();
        outside.Write("AGENTS.md", "outside the scan root");
        using var t = new TempTree();
        t.Write("AGENTS.md", "inside");
        if (!TempTree.TryLinkDirectory(Path.Combine(t.Root, "escape"), outside.Root))
        {
            Assert.Skip("cannot create directory links on this system");
        }

        var result = Run.Scan(t.Root);
        Assert.Equal(["AGENTS.md"], result.Files.Select(f => f.Path));
        Assert.Equal([new SkippedEntry("escape/", "symlink", null)], result.Skipped);
    }

    [Fact]
    public void FileLinksAreNotRead()
    {
        using var outside = new TempTree();
        var target = outside.Write("secret.txt", "outside the scan root");
        using var t = new TempTree();
        if (!TempTree.TryLinkFile(Path.Combine(t.Root, "CLAUDE.md"), target))
        {
            Assert.Skip("cannot create file symlinks on this system");
        }

        var result = Run.Scan(t.Root);
        Assert.Empty(result.Files);
        Assert.Equal([new SkippedEntry("CLAUDE.md", "symlink", null)], result.Skipped);
    }

    [Fact]
    public void ScanDoesNotModifyTheTree()
    {
        var root = Repo.Fixture("basic");
        static List<(string, long, DateTime)> Snapshot(string root) => [.. new DirectoryInfo(root)
            .EnumerateFiles("*", SearchOption.AllDirectories)
            .Select(f => (f.FullName, f.Length, f.LastWriteTimeUtc))
            .OrderBy(x => x.FullName, StringComparer.Ordinal)];
        var before = Snapshot(root);
        Basic(new ScanOptions { DefaultExcludes = false });
        Assert.Equal(before, Snapshot(root));
    }

    [Fact]
    public void MissingRootThrows() =>
        Assert.Throws<DirectoryNotFoundException>(() => Run.Scan(Path.Combine(Repo.Root, "no-such-directory")));
}
