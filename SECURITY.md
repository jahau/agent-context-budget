# Security and privacy

## Design boundaries

`agent-context-budget` treats the scanned tree as untrusted input:

- **No execution.** Instruction files are measured, never interpreted, executed or followed.
  `CLAUDE.md` `@path` imports are counted, not opened.
- **No network access.** The tool makes no network requests.
- **Read-only.** It opens only recognised instruction files and files matched by `--include`, and
  writes nothing except the `--output` file you name.
- **No symlink escapes.** Symbolic links and junctions are never followed or read, so a link inside
  the tree cannot pull in files from elsewhere.
- **Bounded work.** Depth, entry-count and file-size limits cap time and memory on hostile trees;
  glob patterns compile to non-backtracking regular expressions.
- **No content disclosure.** Reports contain relative paths, counts, load hints and SHA-256 hashes,
  never file text, absolute paths, user names or timestamps. Control and bidirectional-formatting
  characters in file names are escaped in text output so a crafted name cannot forge report lines
  or terminal escape sequences.

A SHA-256 hash of a short, guessable file can confirm a guess of its contents. If that matters for
a file, exclude it with `--exclude`.

## Reporting a vulnerability

Please report security issues privately through
[GitHub Security Advisories](https://github.com/jahau/agent-context-budget/security/advisories/new)
rather than in a public issue.
