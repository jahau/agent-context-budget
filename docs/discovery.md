# Discovery assumptions

This page records how `agent-context-budget` decides which files to inventory and which load hint
to give them. The rules follow the documented conventions of each tool at the time of v0.1.0.
Agents change; when a convention changes, the classifier and this page change together.

## Walk

- The walk starts at `PATH` (default `.`) and visits directory entries in ordinal (byte-wise) name
  order, so limits cut the walk at the same place on every platform.
- Directories named `.git`, `.hg`, `.svn`, `.gradle`, `.idea`, `.next`, `.venv`, `.vs`,
  `__pycache__`, `bin`, `build`, `coverage`, `dist`, `node_modules`, `obj`, `out`, `target`,
  `vendor` and `venv` are skipped at any depth. `--no-default-excludes` turns this off.
- `--exclude GLOB` skips matching files and prunes matching directories (nothing below them is
  listed). Excludes win over includes.
- Limits: `--max-depth` (directories deeper than the limit are counted and reported once as a
  `depth-limit` warning), `--max-entries` (the walk stops and reports `entry-limit`; the inventory
  is then incomplete) and `--max-file-bytes` (larger files are listed under `skipped` as
  `too-large` and not counted).
- Symbolic links and Windows junctions, to files or directories, are never followed or read. They
  are listed under `skipped` as `symlink`. A link that points outside the scan root therefore can
  never bring outside files into the report.
- Files containing a NUL byte are `binary` and skipped. Files that cannot be read or directories
  that cannot be listed are reported as `unreadable` / `unreadable-directory`.
- Only recognised files and files matched by `--include` are opened. Nothing is written,
  executed or fetched.

## Recognised files

Names are compared case-sensitively on every platform, even on case-insensitive file systems, so
the same checkout gives the same report everywhere. `agents.md` is therefore not `AGENTS.md`.

| Kind | Path rule | Load hint | Reason codes |
|---|---|---|---|
| `agents-md` | a file named `AGENTS.md` | `always` at the root; `conditional` in a subdirectory | `root-file`, `nested-directory` |
| `claude-md` | a file named `CLAUDE.md` (not in `.claude/`) | as above | `root-file`, `nested-directory` |
| `claude-local-md` | a file named `CLAUDE.local.md` | as above | `root-file`, `nested-directory` |
| `claude-dir-md` | `CLAUDE.md` inside a `.claude` directory | `always` for `.claude/CLAUDE.md`, otherwise `conditional` | `root-file`, `nested-directory` |
| `copilot-instructions` | exactly `.github/copilot-instructions.md` | `always` | `repository-wide` |
| `copilot-path-instructions` | `.github/instructions/**/NAME.instructions.md` | `conditional` when front matter has `applyTo`; `manual` without it | `apply-to`, `no-apply-to` |
| `cursor-rule` | `**/.cursor/rules/**/NAME.mdc` | `always` with `alwaysApply: true`; else `conditional` with non-empty `globs`; else `conditional` with a `description` (agent-requested); else `manual` | `always-apply`, `globs`, `description`, `no-activation` |
| `cursor-legacy-rules` | `.cursorrules` at the root | `always` | `root-file` |
| `custom` | anything matched by `--include` that is not recognised above | `unknown` | `included` |

Front matter that cannot be parsed gives load `unknown` with reason `malformed-frontmatter`.

### What the load hints mean

- `always`: by convention the agent of that family loads the file at the start of every session
  in the repository root.
- `conditional`: loaded only in some situations, for example while working in that subdirectory
  (nested `AGENTS.md`/`CLAUDE.md`), on files matching `applyTo`/`globs`, or when the agent decides
  a described rule is relevant.
- `manual`: loaded only when a person attaches or mentions it.
- `unknown`: the tool cannot tell (custom files, malformed front matter).

Load hints are a reading of file conventions, not an observation. They do not account for agent
versions, user-level files outside the repository (for example `~/.claude/CLAUDE.md`), settings
that disable a file, or files an agent reads on demand. Each agent reads only its own family; the
`by_family` totals exist so you can look at the families your team actually uses.

## Front matter

Cursor rules and Copilot path instructions use YAML front matter between `---` lines. The parser
supports `key: value`, single- and double-quoted scalars, inline lists `[a, b]`, block lists
(`- item`, indented or not), comments, a UTF-8 BOM and CRLF line endings. Comma-separated scalar
values are split, as Cursor writes `globs: a, b`. Anything else (nested mappings, continuation
lines, duplicate keys, unterminated quotes or blocks, more than 200 lines) makes the whole block
`malformed`, and a malformed block contributes no values.

## Measurements

- `bytes`: file size on disk, including any BOM.
- `lines`: lines terminated by LF, CRLF or a lone CR; a final unterminated line counts.
- `characters`: Unicode scalar values after UTF-8 decoding, excluding a leading BOM. Invalid UTF-8
  is decoded with U+FFFD replacements and the file is flagged `invalid_utf8`.
- `estimated_tokens`: see [token-estimates.md](token-estimates.md).
- `sha256`: of the raw bytes. Files with the same hash form a duplicate group.
- `possible_imports` (Claude family only): `@path` references outside code blocks and inline
  code. They are counted, not opened, so their size is not included.

## Glob syntax

Patterns are relative to `PATH`, use `/` (a `\` is accepted and converted), and are matched
case-sensitively against the whole relative path.

| Pattern | Matches |
|---|---|
| `*` | any characters within one path segment |
| `?` | one character other than `/` |
| `**` | as a whole segment: any number of directories, including none |
| `name` (no `/`) | `name` at any depth, like `.gitignore` (`**/name`) |

Absolute patterns, drive letters, `.` and `..` segments, empty segments and `**` inside a segment
are rejected with exit code 2.
