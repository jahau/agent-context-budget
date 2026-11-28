namespace AgentContextBudget;

internal sealed class ScanOptions
{
    public const int DefaultMaxDepth = 16;
    public const long DefaultMaxEntries = 100_000;
    public const long DefaultMaxFileBytes = 1_048_576;
    public const double DefaultCharsPerToken = 4.0;

    /// <summary>Directory names skipped at any depth unless --no-default-excludes is given.</summary>
    public static readonly IReadOnlyList<string> DefaultExcludedDirectories =
    [
        ".git", ".hg", ".svn", ".gradle", ".idea", ".next", ".venv", ".vs", "__pycache__",
        "bin", "build", "coverage", "dist", "node_modules", "obj", "out", "target", "vendor", "venv",
    ];

    public IReadOnlyList<Glob> Include { get; init; } = [];
    public IReadOnlyList<Glob> Exclude { get; init; } = [];
    public bool DefaultExcludes { get; init; } = true;
    public int MaxDepth { get; init; } = DefaultMaxDepth;
    public long MaxEntries { get; init; } = DefaultMaxEntries;
    public long MaxFileBytes { get; init; } = DefaultMaxFileBytes;
    public double CharsPerToken { get; init; } = DefaultCharsPerToken;
}

/// <summary>
/// Bounded, read-only discovery. Directories are walked in ordinal name order without following
/// symbolic links or junctions; only recognised or explicitly included files are opened, each at
/// most <see cref="ScanOptions.MaxFileBytes"/> bytes. Nothing is written, executed or fetched.
/// </summary>
internal sealed class Scanner(ScanOptions options)
{
    private readonly HashSet<string> _excludedNames = options.DefaultExcludes
        ? new HashSet<string>(ScanOptions.DefaultExcludedDirectories, StringComparer.Ordinal)
        : new HashSet<string>(StringComparer.Ordinal);

    private readonly List<InstructionFile> _files = [];
    private readonly List<SkippedEntry> _skipped = [];
    private long _entries;
    private long _deepDirectories;
    private bool _entryLimitHit;

    private static readonly EnumerationOptions Enumeration = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
        MatchCasing = MatchCasing.PlatformDefault,
    };

    /// <summary>Scans <paramref name="root"/>, which must be an existing directory.</summary>
    public ScanResult Scan(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var full = Path.GetFullPath(root);
        if (!Directory.Exists(full))
        {
            throw new DirectoryNotFoundException("the scan root is not an existing directory");
        }

        Walk(new DirectoryInfo(full), string.Empty, 0);

        var warnings = new List<ScanWarning>();
        if (_entryLimitHit)
        {
            warnings.Add(new ScanWarning("entry-limit",
                $"Stopped after {options.MaxEntries} directory entries (--max-entries); the inventory is incomplete."));
        }

        if (_deepDirectories > 0)
        {
            warnings.Add(new ScanWarning("depth-limit",
                $"{_deepDirectories} director{(_deepDirectories == 1 ? "y" : "ies")} deeper than --max-depth {options.MaxDepth} were not scanned."));
        }

        var files = _files.OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
        var skipped = _skipped.OrderBy(s => s.Path, StringComparer.Ordinal).ToList();
        return new ScanResult(files, skipped, warnings, _entries);
    }

    private void Walk(DirectoryInfo directory, string relative, int depth)
    {
        FileSystemInfo[] entries;
        try
        {
            entries = [.. directory.EnumerateFileSystemInfos("*", Enumeration).OrderBy(e => e.Name, StringComparer.Ordinal)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _skipped.Add(new SkippedEntry(relative.Length == 0 ? "." : relative + "/", "unreadable-directory", null));
            return;
        }

        foreach (var entry in entries)
        {
            if (_entryLimitHit)
            {
                return;
            }

            if (++_entries > options.MaxEntries)
            {
                _entries = options.MaxEntries;
                _entryLimitHit = true;
                return;
            }

            var path = relative.Length == 0 ? entry.Name : relative + "/" + entry.Name;
            if (entry is DirectoryInfo dir)
            {
                if (_excludedNames.Contains(entry.Name) || options.Exclude.Any(g => g.IsMatch(path)))
                {
                    continue;
                }

                if (IsLink(entry))
                {
                    _skipped.Add(new SkippedEntry(path + "/", "symlink", null));
                    continue;
                }

                if (depth + 1 > options.MaxDepth)
                {
                    _deepDirectories++;
                    continue;
                }

                Walk(dir, path, depth + 1);
            }
            else if (entry is FileInfo file)
            {
                VisitFile(file, path);
            }
        }
    }

    private void VisitFile(FileInfo file, string path)
    {
        if (options.Exclude.Any(g => g.IsMatch(path)))
        {
            return;
        }

        var kind = Classifier.Recognise(path);
        if (kind is null && options.Include.Any(g => g.IsMatch(path)))
        {
            kind = Kinds.Custom;
        }

        if (kind is null)
        {
            return;
        }

        if (IsLink(file))
        {
            _skipped.Add(new SkippedEntry(path, "symlink", null));
            return;
        }

        byte[] bytes;
        try
        {
            if (file.Length > options.MaxFileBytes)
            {
                _skipped.Add(new SkippedEntry(path, "too-large", file.Length));
                return;
            }

            bytes = ReadBounded(file, options.MaxFileBytes);
        }
        catch (FileTooLargeException)
        {
            // The file grew past the limit while being read; its final size is unknown.
            _skipped.Add(new SkippedEntry(path, "too-large", null));
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _skipped.Add(new SkippedEntry(path, "unreadable", null));
            return;
        }

        if (bytes.AsSpan().Contains((byte)0))
        {
            _skipped.Add(new SkippedEntry(path, "binary", bytes.LongLength));
            return;
        }

        var (text, invalidUtf8) = Measure.Decode(bytes);
        var frontmatter = Frontmatter.Parse(text);
        var (load, reason) = Classifier.LoadHintFor(kind, path, frontmatter);
        var size = Measure.Of(bytes.LongLength, text, invalidUtf8, options.CharsPerToken);
        int? imports = kind.Family == "claude" ? Measure.CountPossibleImports(text) : null;
        _files.Add(new InstructionFile(path, kind, load, reason, frontmatter.Status, size, Measure.Sha256Hex(bytes), imports));
    }

    internal static bool IsLink(FileSystemInfo info) =>
        info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>Reads at most <paramref name="limit"/> bytes; a file that grew past the limit is rejected.</summary>
    private static byte[] ReadBounded(FileInfo file, long limit)
    {
        using var stream = new FileStream(file.FullName, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.SequentialScan,
        });
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > limit)
            {
                throw new FileTooLargeException();
            }
        }

        return buffer.ToArray();
    }

    private sealed class FileTooLargeException : Exception;
}
