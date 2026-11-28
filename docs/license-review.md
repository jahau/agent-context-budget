# Dependency and licence review

Reviewed for v0.1.0 on 2026-11-28. The project is MIT-licensed.

## Runtime

The CLI has **no package dependencies**. It uses only the .NET base class library
(`System.Text.Json`, `System.Text.RegularExpressions`, `System.Security.Cryptography`), which is
part of the .NET runtime (MIT). `src/AgentContextBudget/packages.lock.json` is empty, and CI fails
if the CLI project gains a `PackageReference` without this page being updated.

## Build and test only

Not shipped in the tool package. Versions are pinned centrally in `Directory.Packages.props` and
locked in `tests/AgentContextBudget.Tests/packages.lock.json`; CI restores in locked mode.

| Package | Version | Licence | Use |
|---|---|---|---|
| xunit.v3 (and xunit.v3.assert, .common, .core.mtp-v2, .extensibility.core, .mtp-v2, .runner.common, .runner.inproc.console) | 4.0.3 | Apache-2.0 | test framework |
| xunit.analyzers | 2.3.0 | Apache-2.0 | test analyzers |
| Microsoft.Testing.Platform, .MSBuild, Microsoft.Testing.Extensions.Telemetry, .TrxReport.Abstractions | 2.5.2 | MIT | test runner |
| Microsoft.ApplicationInsights | 2.23.0 | MIT | runner telemetry (opt out, see below) |
| Microsoft.Bcl.AsyncInterfaces | 6.0.0 | MIT | runner dependency |
| Microsoft.Win32.Registry | 5.0.0 | MIT | runner dependency |
| System.Security.AccessControl | 6.0.1 | MIT | runner dependency |

All are permissive licences compatible with MIT. Apache-2.0 components are used only to build and
run tests and are not redistributed.

The test runner (Microsoft.Testing.Platform) includes a telemetry extension. CI sets
`TESTINGPLATFORM_TELEMETRY_OPTOUT=1` and `DOTNET_CLI_TELEMETRY_OPTOUT=1`; contributors can do the
same locally.

## GitHub Actions

CI uses `actions/checkout` and `actions/setup-dotnet` (both MIT), pinned to commit SHAs and kept up
to date by Dependabot.

## Re-checking

```console
dotnet list package --include-transitive
```

The licence of each package is in its `.nuspec` (`<license type="expression">`). Update this page
whenever `packages.lock.json` changes.
