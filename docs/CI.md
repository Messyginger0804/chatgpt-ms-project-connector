# Continuous integration and merge checks

`.github/workflows/ci.yml` runs on pull requests, pushes to `main`, merge-queue
groups and manual dispatch. There are no path filters that silently omit changes.
Each run has read-only repository permissions, job timeouts and cancellation of
superseded runs. Action revisions are pinned to verified commit SHAs.

## Checks

| Check | What it verifies |
|---|---|
| Schema and documentation | Python 3.12, pinned JSON Schema test dependency, schema/fixture/arithmetic tests, repository-local documentation links |
| .NET tests (ubuntu-latest) | .NET 10, locked restores, every present `*.Tests.csproj`, warnings-as-errors Release builds, test results, native probe build and its non-Windows refusal, local MCP demo when that component is present |
| .NET tests (windows-latest) | The same cross-platform validator/MCP tests and demo plus probe compilation, **without** Project automation |
| Workflow lint | Version/checksum-pinned actionlint validates the workflow |

TRX test reports are uploaded even after a test failure, if produced, and expire
after seven days. Logs/test reports contain only synthetic fixture data. No
secrets, Microsoft account, Project licence or installed Project are required.
No service is deployed or public application port opened.

The workflow can land before implementation. Documentation/CI-only revisions
explicitly report contract and .NET tests **NOT RUN**, including in the job
summary. An incomplete contract checkout fails; source without .NET test
projects also fails. Once the components are present, their checks are mandatory.
No missing-dependency cache configuration is used during this bootstrap.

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
```

`make check` needs Docker plus `tests/requirements.txt` installed for the Python
checks. Its isolated SDK container uses the same PowerShell test runner as CI;
source is read-only, and build/test outputs are disposable. The native runner
can also be invoked directly with PowerShell 7.3+ and .NET 10:

```powershell
./scripts/test-dotnet.ps1
```

The workflow linter helper runs on Linux x86_64, downloads a fixed official
release into a unique cache directory, verifies its published SHA-256 before
execution, and removes only the files/directory it created.
Local Markdown checks deliberately exclude downloaded reference snapshots:
those preserve the source sites' own relative API links, not repository paths.
External URLs and heading anchors are not fetched/validated.

## Before merging

Require all four named checks above on the current PR head, inspect the diff,
address review findings and follow repository branch rules. Do not bypass a
failed/missing check or use an administrator override to merge.
Adding this workflow does **not** configure GitHub branch protection; enabling
required status checks is a separate repository-settings action.

Neither green CI nor a probe build proves native `.mpp` creation, Project-calculated
dates/costs, licensing clearance, secure remote hosting or a real ChatGPT download.
Those remain live acceptance work in #5/#9 and their dependent issues.
