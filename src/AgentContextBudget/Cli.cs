using System.Globalization;
using System.Reflection;
using System.Text;

namespace AgentContextBudget;

/// <summary>Command-line entry point. Exit codes: 0 ok, 1 budget exceeded, 2 usage error, 3 I/O error.</summary>
internal static class Cli
{
    public const int Ok = 0;
    public const int BudgetExceeded = 1;
    public const int UsageError = 2;
    public const int IoError = 3;

    public static string Version
    {
        get
        {
            var v = typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            var plus = v.IndexOf('+', StringComparison.Ordinal);
            return plus >= 0 ? v[..plus] : v;
        }
    }

    public const string Usage = """
        Usage:
          agent-context-budget [scan] [PATH] [options]
          agent-context-budget schema
          agent-context-budget --help | --version

        Inventories AI coding-agent instruction files under PATH (default: current directory):
        AGENTS.md, CLAUDE.md, CLAUDE.local.md, .claude/CLAUDE.md, .github/copilot-instructions.md,
        .github/instructions/**/*.instructions.md, .cursor/rules/**/*.mdc and .cursorrules.
        Reports bytes, lines, estimated tokens, load hints and exact duplicates. Read-only and offline.

        Options:
          -f, --format text|json     Output format (default: text)
          -o, --output FILE          Write the report to FILE instead of standard output
              --include GLOB         Also inventory files matching GLOB (repeatable)
              --exclude GLOB         Skip files and directories matching GLOB (repeatable)
              --no-default-excludes  Also scan .git, node_modules, bin, obj, dist, vendor and similar
              --max-depth N          Maximum directory depth below PATH (default: 16)
              --max-entries N        Stop after N directory entries (default: 100000)
              --max-file-bytes N     Skip instruction files larger than N bytes (default: 1048576)
              --chars-per-token X    Characters per estimated token, 1 to 16 (default: 4)
              --max-tokens N         Exit 1 when the estimate exceeds N tokens
              --budget-scope S       What --max-tokens counts: always (default) or all

        Token counts are estimates, not tokenizer output. Exit codes: 0 ok, 1 budget exceeded,
        2 usage error, 3 I/O error.
        """;

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        Arguments parsed;
        try
        {
            parsed = Arguments.Parse(args);
        }
        catch (UsageException ex)
        {
            stderr.Write($"error: {ex.Message}\nRun 'agent-context-budget --help' for usage.\n");
            return UsageError;
        }

        switch (parsed.Command)
        {
            case "help":
                stdout.Write(Usage.Replace("\r\n", "\n", StringComparison.Ordinal) + "\n");
                return Ok;
            case "version":
                stdout.Write($"agent-context-budget {Version}\n");
                return Ok;
            case "schema":
                stdout.Write(Schema.Text);
                return Ok;
        }

        ScanResult scan;
        try
        {
            scan = new Scanner(parsed.Options).Scan(parsed.Root);
        }
        catch (DirectoryNotFoundException)
        {
            stderr.Write($"error: '{Text.SafeTerminal(parsed.Root)}' is not an existing directory\n");
            return UsageError;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            stderr.Write($"error: cannot read '{Text.SafeTerminal(parsed.Root)}' ({ex.GetType().Name})\n");
            return IoError;
        }

        var report = Report.Build(Version, parsed.Options, scan, parsed.MaxTokens, parsed.BudgetScope);
        var output = parsed.Format == "json" ? JsonReport.Render(report) : TextReport.Render(report);

        if (parsed.OutputFile is { } file)
        {
            try
            {
                File.WriteAllText(file, output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException or ArgumentException)
            {
                stderr.Write($"error: cannot write '{Text.SafeTerminal(file)}' ({ex.GetType().Name})\n");
                return IoError;
            }
        }
        else
        {
            stdout.Write(output);
        }

        if (report.Budget is { Exceeded: true } b)
        {
            stderr.Write($"budget exceeded: ~{Text.N(b.EstimatedTokens)} estimated tokens ({b.ScopeName}) > {Text.N(b.MaxTokens)}\n");
            return BudgetExceeded;
        }

        return Ok;
    }

    internal sealed class UsageException(string message) : Exception(message);

    internal sealed class Arguments
    {
        public string Command { get; private set; } = "scan";
        public string Root { get; private set; } = ".";
        public string Format { get; private set; } = "text";
        public string? OutputFile { get; private set; }
        public long? MaxTokens { get; private set; }
        public BudgetScope BudgetScope { get; private set; } = BudgetScope.Always;
        public ScanOptions Options { get; private set; } = new();

        public static Arguments Parse(string[] args)
        {
            var a = new Arguments();
            var include = new List<Glob>();
            var exclude = new List<Glob>();
            var defaultExcludes = true;
            var maxDepth = ScanOptions.DefaultMaxDepth;
            var maxEntries = ScanOptions.DefaultMaxEntries;
            var maxFileBytes = ScanOptions.DefaultMaxFileBytes;
            var charsPerToken = ScanOptions.DefaultCharsPerToken;
            string? root = null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var i = 0;

            if (args.Length > 0 && args[0] is "scan" or "schema" or "help")
            {
                a.Command = args[0];
                i = 1;
            }

            for (; i < args.Length; i++)
            {
                var arg = args[i];
                string? inline = null;
                if (arg.StartsWith("--", StringComparison.Ordinal) && arg.Contains('=', StringComparison.Ordinal))
                {
                    inline = arg[(arg.IndexOf('=', StringComparison.Ordinal) + 1)..];
                    arg = arg[..arg.IndexOf('=', StringComparison.Ordinal)];
                }

                string Value()
                {
                    if (inline is not null)
                    {
                        return inline;
                    }

                    if (i + 1 >= args.Length)
                    {
                        throw new UsageException($"{arg} needs a value");
                    }

                    return args[++i];
                }

                void Once(string name)
                {
                    if (!seen.Add(name))
                    {
                        throw new UsageException($"{name} given more than once");
                    }
                }

                switch (arg)
                {
                    case "-h" or "--help":
                        a.Command = "help";
                        return a;
                    case "--version":
                        a.Command = "version";
                        return a;
                    case "-f" or "--format":
                        Once("--format");
                        a.Format = Value() switch
                        {
                            "text" => "text",
                            "json" => "json",
                            var v => throw new UsageException($"unknown format '{v}' (expected text or json)"),
                        };
                        break;
                    case "-o" or "--output":
                        Once("--output");
                        a.OutputFile = Value();
                        if (a.OutputFile.Length == 0)
                        {
                            throw new UsageException("--output needs a file name");
                        }

                        break;
                    case "--include":
                        include.Add(ParseGlob(Value()));
                        break;
                    case "--exclude":
                        exclude.Add(ParseGlob(Value()));
                        break;
                    case "--no-default-excludes":
                        if (inline is not null)
                        {
                            throw new UsageException("--no-default-excludes takes no value");
                        }

                        defaultExcludes = false;
                        break;
                    case "--max-depth":
                        Once(arg);
                        maxDepth = (int)ParseInteger(arg, Value(), 0, 1_000);
                        break;
                    case "--max-entries":
                        Once(arg);
                        maxEntries = ParseInteger(arg, Value(), 1, 100_000_000);
                        break;
                    case "--max-file-bytes":
                        Once(arg);
                        maxFileBytes = ParseInteger(arg, Value(), 1, 1L << 30);
                        break;
                    case "--chars-per-token":
                        Once(arg);
                        var raw = Value();
                        if (!double.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out charsPerToken)
                            || charsPerToken < 1 || charsPerToken > 16)
                        {
                            throw new UsageException($"--chars-per-token must be a number from 1 to 16, got '{raw}'");
                        }

                        break;
                    case "--max-tokens":
                        Once(arg);
                        a.MaxTokens = ParseInteger(arg, Value(), 0, long.MaxValue);
                        break;
                    case "--budget-scope":
                        Once(arg);
                        a.BudgetScope = Value() switch
                        {
                            "always" => BudgetScope.Always,
                            "all" => BudgetScope.All,
                            var v => throw new UsageException($"unknown budget scope '{v}' (expected always or all)"),
                        };
                        break;
                    default:
                        if (arg.StartsWith('-') && arg != "-")
                        {
                            throw new UsageException($"unknown option '{arg}'");
                        }

                        if (a.Command == "schema")
                        {
                            throw new UsageException("schema takes no arguments");
                        }

                        if (root is not null)
                        {
                            throw new UsageException("only one PATH can be scanned");
                        }

                        root = arg;
                        break;
                }
            }

            if (a.Command == "schema" && seen.Count + include.Count + exclude.Count > 0)
            {
                throw new UsageException("schema takes no options");
            }

            if (seen.Contains("--budget-scope") && a.MaxTokens is null)
            {
                throw new UsageException("--budget-scope needs --max-tokens");
            }

            a.Root = root ?? ".";
            a.Options = new ScanOptions
            {
                Include = include,
                Exclude = exclude,
                DefaultExcludes = defaultExcludes,
                MaxDepth = maxDepth,
                MaxEntries = maxEntries,
                MaxFileBytes = maxFileBytes,
                CharsPerToken = charsPerToken,
            };
            return a;
        }

        private static Glob ParseGlob(string pattern)
        {
            try
            {
                return Glob.Parse(pattern);
            }
            catch (FormatException ex)
            {
                throw new UsageException(ex.Message);
            }
        }

        private static long ParseInteger(string name, string raw, long min, long max)
        {
            if (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var v) || v < min || v > max)
            {
                throw new UsageException($"{name} must be an integer from {min} to {max}, got '{raw}'");
            }

            return v;
        }
    }
}
