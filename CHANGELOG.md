# Changelog

All notable changes are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/). The JSON report has its own `schema_version`; see
[docs/json-schema.md](docs/json-schema.md).

## [Unreleased]

## [0.1.0] - 2026-11-28

### Added

- `agent-context-budget [scan] [PATH]`: bounded, read-only discovery of `AGENTS.md`, `CLAUDE.md`,
  `CLAUDE.local.md`, `.claude/CLAUDE.md`, `.github/copilot-instructions.md`,
  `.github/instructions/**/*.instructions.md`, `.cursor/rules/**/*.mdc` and `.cursorrules`, plus
  files matched by `--include`.
- Byte, line and character counts and a labelled token estimate (`ceil(characters / 4)`,
  configurable with `--chars-per-token`).
- Load hints (`always`, `conditional`, `manual`, `unknown`) from naming conventions and front
  matter (`alwaysApply`, `globs`, `description`, `applyTo`), with reason codes.
- Totals by load hint and by family, exact duplicate detection by SHA-256 with the overhead of
  extra copies, and a count of `CLAUDE.md` `@path` imports (not followed).
- `--include`/`--exclude` globs, default directory exclusions, `--max-depth`, `--max-entries` and
  `--max-file-bytes` limits; symbolic links and junctions are reported, never followed.
- Text and JSON output (`--format`, `--output`), JSON report schema 1.0
  (`schemas/report-v1.schema.json`, also printed by `agent-context-budget schema`).
- `--max-tokens` and `--budget-scope` for CI budgets (exit code 1 when exceeded).
- Synthetic fixtures, a demo repository with committed example reports, and CI on Linux, Windows
  and macOS.

[Unreleased]: https://github.com/jahau/agent-context-budget/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/jahau/agent-context-budget/releases/tag/v0.1.0
