# Continuous integration and merge checks

`.github/workflows/ci.yml` runs on pull requests, pushes to `main`, merge-queue
groups and manual dispatch. There are no path filters that silently omit changes.
Each run has read-only repository permissions, job timeouts and cancellation of
superseded runs. Action revisions are pinned to verified commit SHAs.

## Checks

| Check | What it verifies |
|---|---|
| Schema and documentation | Python 3.12, pinned JSON Schema test dependency, schema/fixture/arithmetic tests, repository-local documentation links |
| .NET tests (ubuntu-latest) | .NET 10, locked restores, every present `*.Tests.csproj`, built-in analyzers and warnings-as-errors Release builds, scoped C# whitespace verification, test results, native probe build and its non-Windows refusal, local MCP demo when present |
| .NET tests (windows-latest) | The same validator/MCP/Planning Lab tests, formatting and demo plus probe compilation, **without** Project automation |
| Workflow lint | Version/checksum-pinned actionlint validates the workflow |
| Quality and browser checks | Node 24, locked npm tools, Biome, Fallow dead-code detection, ShellCheck and isolated Chromium browser regressions against a disposable local server |

TRX test reports are uploaded even after a test failure, if produced, and expire
after seven days. Logs/test reports contain only synthetic fixture data. No
secrets, Microsoft account, Project licence or installed Project are required.
No service is deployed. Browser checks start a temporary local test server on an
owned port, with a per-run access code; they do not reuse an existing lab.

The workflow can land before implementation. Documentation/CI-only revisions
explicitly report contract and .NET tests **NOT RUN**, including in the job
summary. An incomplete contract checkout fails; source without .NET test
projects also fails. Once the components are present, their checks are mandatory.
The quality job uses the committed npm lock file for its Node cache/install.

The common `scripts/test-dotnet.ps1` runner discovers all present test projects.
It builds the probe when present but never runs it on Windows:
hosted Windows runners are not the client's interactive Project installation.
On Linux it checks the expected refusal in an owned subprocess, so that exit 2
does not become the final exit code of GitHub's PowerShell wrapper. Local checks
also emulate that wrapper's exit-code handling rather than relying on `-File`.
The optional local MCP demo depends only on whether the component is present
in a revision, allowing the core and connector to land as separate PRs.

## Repeat locally

```sh
make check
make check-workflows
npm ci
npx playwright install chromium
make check-quality
make check-browser
```

`make check` needs Docker plus `tests/requirements.txt` installed for the Python
checks. Its isolated SDK container uses the same PowerShell test runner as CI;
source is read-only, and build/test outputs are disposable. The native runner
can also be invoked directly with PowerShell 7.3+ and .NET 10:

```powershell
./scripts/test-dotnet.ps1
```

`make check-quality` additionally needs Node 24 and ShellCheck. It runs Biome
over browser code and tool configuration, Fallow's dead-code gate, ShellCheck
over the shell helpers and scoped `dotnet format whitespace` verification in
the pinned SDK container. It does not install global tools or bypass hooks.
The SDK's existing analyzers run in the warnings-as-errors builds; no unrelated
formatter policy is imposed on older source outside the lab/preview scope.

`make check-browser` runs the full browser workflow plus review regressions
through pinned development-only dependencies. With a local .NET SDK it starts
an owned test process; otherwise it uses an owned disposable SDK container.
It generates a fresh access code and port, does not persist real schedules,
and shuts down only its own server. Browser binaries are installed once
locally, or explicitly in the isolated CI runner.

`npm run quality:health` is an advisory Fallow report, not the dead-code gate.
It currently reports complexity/estimated-coverage hotspots in the browser
controller (including the dependency diagram). Browser tests exercise that
controller, but static test reachability is not measured browser coverage.
These findings remain visible rather than being suppressed or advertised as
a clean health audit. No Fallow telemetry is enabled.

The workflow linter helper runs on Linux x86_64, downloads a fixed official
release into a unique cache directory, verifies its published SHA-256 before
execution, and removes only the files/directory it created.
Local Markdown checks deliberately exclude downloaded reference snapshots:
those preserve the source sites' own relative API links, not repository paths.
External URLs and heading anchors are not fetched/validated.

## Before merging

Require all five named checks above on the current PR head, inspect the diff,
address review findings and follow repository branch rules. Do not bypass a
failed/missing check or use an administrator override to merge.
Adding this workflow does **not** configure GitHub branch protection; enabling
required status checks is a separate repository-settings action.

Neither green CI nor a probe build proves native `.mpp` creation, Project-calculated
dates/costs, licensing clearance, secure remote hosting or a real ChatGPT download.
Those remain live acceptance work in #5/#9 and their dependent issues.
