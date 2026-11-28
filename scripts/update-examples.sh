#!/usr/bin/env sh
# Regenerates examples/report.txt and examples/report.json from the synthetic demo repository.
# CI runs this and fails if the committed examples differ (see .github/workflows/ci.yml).
set -eu
cd "$(dirname "$0")/.."

dotnet build src/AgentContextBudget -c Release --nologo -v quiet >/dev/null
tool="src/AgentContextBudget/bin/Release/net10.0/agent-context-budget.dll"

dotnet "$tool" examples/demo-repo --include 'docs/ai/*.md' --format text >examples/report.txt
dotnet "$tool" examples/demo-repo --include 'docs/ai/*.md' --format json >examples/report.json
echo "Updated examples/report.txt and examples/report.json"
