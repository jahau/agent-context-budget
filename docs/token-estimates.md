# Token estimates and their limitations

`agent-context-budget` reports `estimated_tokens = ceil(characters / chars_per_token)`, with
`chars_per_token` = 4 by default (`--chars-per-token` accepts 1–16). Every report labels the number
as an estimate, and the JSON report records the method and the ratio used.

## Why not a real tokenizer?

- **Each model tokenizes differently.** There is no single "token count" for a file: the same text
  gives different counts under different model families and versions, and some tokenizers are not
  published.
- **Local-first and dependency-free.** Bundling tokenizer vocabularies would add large data files
  and licences, and downloading them at run time would break the no-network rule.
- **The useful signal is relative.** Comparing files, tracking growth over time and spotting
  duplicates work the same with a consistent estimate.

## How far off can it be?

Roughly four characters per token is a common rule of thumb for English prose with modern
tokenizers. It is less accurate for:

- code, file paths, URLs and command lines (often more tokens per character);
- non-English text, especially non-Latin scripts (often many more tokens per character);
- Markdown tables, long runs of punctuation or whitespace, and emoji.

Treat the numbers as an order-of-magnitude budget. If you know your model's typical ratio for
your instruction files, pass it with `--chars-per-token` (for example `3.5`) and keep it fixed so
results stay comparable.

## What the total does not include

The report sums what is on disk. Actual context consumption in a session also depends on:

- which agent and version you use, and which instruction families it reads;
- whether conditional rules apply to the files you work on, and which manual rules you attach;
- user-level instruction files outside the repository;
- `CLAUDE.md` imports, which are counted but not followed;
- everything the agent adds itself: system prompt, tool definitions, conversation and file
  contents.

The tool never claims to measure exact runtime context consumption, and `--max-tokens` budgets are
team conventions, not model limits.
