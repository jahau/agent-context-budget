# JSON report schema and compatibility

`--format json` writes a report that validates against
[`schemas/report-v1.schema.json`](../schemas/report-v1.schema.json) (JSON Schema 2020-12). The same
schema is embedded in the binary and printed by `agent-context-budget schema`.

## Versioning

Every report starts with `"schema_version"`, currently `"1.0"`. The tool version (`tool.version`)
and the schema version are independent.

- **Minor versions (`1.x`)** may only add optional properties or new enum values in places
  documented as open (none in 1.0). Consumers of 1.0 keep working, provided they ignore unknown
  properties. Each minor version updates the schema file in place and the changelog.
- **A major version** (removing or renaming a property, changing a type or meaning) gets a new
  schema file (`report-v2.schema.json`); `report-v1.schema.json` stays in the repository unchanged.
- The test `PublishedSchemaIsFrozen` pins the hash of the published schema file, so the schema
  cannot change by accident: changing it requires bumping `schema_version` and updating the hash.

Consumers should check `schema_version` starts with `1.` before reading a report.

## Determinism

For the same tree and options, the report is byte-identical on Windows, Linux and macOS:

- fixed property order; arrays sorted by path (duplicate groups by their first path);
- `root` is always `"."` and paths are relative with `/` separators; no absolute paths, user
  names, host names or timestamps;
- culture-invariant numbers, UTF-8 without BOM, LF newlines and a final newline.

## Fields (1.0)

| Field | Meaning |
|---|---|
| `tool` | `name` and `version` of the tool that wrote the report |
| `settings` | limits and include/exclude patterns used |
| `token_estimate` | `method` (`characters-per-token`), `chars_per_token` and a note that counts are estimates |
| `summary.all`, `summary.by_load.*` | totals: `files`, `bytes`, `lines`, `characters`, `estimated_tokens` |
| `summary.by_family[]` | per family (`agents-md`, `claude`, `copilot`, `cursor`, `custom`): `all` and `always` totals |
| `summary.duplicate_overhead` | bytes and estimated tokens of the second and later copies of each duplicate group |
| `files[]` | one entry per inventoried file: `path`, `kind`, `family`, `load`, `load_reason`, `frontmatter`, sizes, `invalid_utf8`, `sha256`, `duplicate_group`, `possible_imports` |
| `duplicates[]` | exact duplicate groups: `group`, `sha256`, `bytes`, `estimated_tokens`, `paths` |
| `skipped[]` | files or directories not counted: `path`, `reason` (`too-large`, `binary`, `symlink`, `unreadable`, `unreadable-directory`), `bytes` when known |
| `warnings[]` | `entry-limit`, `depth-limit` |
| `budget` | `null`, or `scope`, `max_tokens`, `estimated_tokens`, `exceeded` when `--max-tokens` is given |

Reports never contain file contents.
