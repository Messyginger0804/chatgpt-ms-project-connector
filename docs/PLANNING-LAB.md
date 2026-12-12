# JC's local Planning Lab

An editable companion to the [standalone preview](SCHEDULE-PREVIEW.md), built
without Project, ChatGPT or new third-party runtime dependencies. It runs on
ASP.NET Core/.NET 10 with plain browser JavaScript.

## Implementation order and why

1. **Import/export + editor**: establish a working draft before adding views or
   jobs. Forms cover tasks, hierarchy, durations, resources, rates, assignments
   and dependencies. The advanced JSON editor covers calendars and all remaining
   contract fields.
2. **Validation + review checklist**: reuse the existing schema/semantic validator
   before accepting a revision. Editing invalidates validated exports, the
   diagram, confirmations and simulation submission.
3. **Dependency diagram**: visualize only accepted, acyclic inputs. Label link
   types and lags without pretending to calculate dates.
4. **Worker preparation**: submit immutable accepted snapshots to a bounded,
   serialized fake adapter. Exercise completion, cancellation, failures and
   timeouts after valid inputs and review boundaries exist.

These stages deliver all five requested capabilities (the first stage combines
editor and import/export). They are local preparation, not completion of the
live Project, ChatGPT, authentication or production-worker issues.

## Start

Requirements: Docker, Python 3, and an available host port (8786 by default).

```sh
make planning-lab
# Or use a different port:
PORT=8787 make planning-lab
```

The launcher builds in disposable container storage and serves the lab at
`http://localhost:8786`. It prints a link with a generated access code in the
fragment and writes the code to `.local-artifacts/planning-lab/access-code`.
Open that link or paste the code into the connection form. The browser removes
the fragment immediately and keeps the code only in tab memory.

The server binds to `0.0.0.0` for local/tailnet development. Use the machine's
trusted-network hostname with the same port and access fragment when opening it
from another device. This is **single-user development HTTP**, not production
authentication or an internet-facing service. Do not port-forward it or expose
it publicly. Anyone possessing the code can access this lab instance's data and
simulations; export files may contain sensitive schedule details.

Source mounts are read-only. The application does not write schedules, artifacts
or jobs to the host filesystem. The ignored launcher access files are the only
host files it creates. Stop the foreground command/container to end the session.
All job history disappears on restart; the next launch creates a new access code.
Credentials are never committed and are not included in exported schedules.

## Workflow

1. Load an example or import a schedule JSON file (up to 1 MiB).
2. Edit the project, task, resource, assignment and dependency tables. IDs are
   references: renaming or deleting one does not silently rewrite other records.
   Use the advanced editor for calendars, exceptions, assumptions or bulk edits.
3. Apply advanced JSON text before other actions. While it is unapplied, forms
   are disabled so they cannot overwrite it. Malformed imports keep the previous
   draft intact. Original text is inspected before parsing, so duplicate fields
   cannot disappear during normalization. Valid JSON with repairable schema or
   semantic errors can still be edited. Stale load/import responses cannot replace
   edits or a newer replacement made while the request was pending.
4. Click **Validate + refresh review**. Errors show their contract/semantic field
   paths. Successful review enables validated exports and simulated jobs. There
   is no silent coercion to a different schedule contract.
5. Review assumptions and the checklist: unpriced/unassigned tasks, unlinked
   tasks, calendar confirmation and the mandatory Project-acceptance reminder.
   Checkbox confirmations are local notes only; edits clear them.
6. Inspect the dependency topology. The full accessible link list is available
   below it. The diagram shows at most 100 non-summary tasks; tables show at most
   200 rows each. Advanced JSON and exports retain every record.
7. Export **draft JSON**, **validated JSON**, or the **HTML review + JC hype**.
   A draft can contain validation errors; a validated export must match the
   current accepted revision. Files are downloaded explicitly, never saved over
   a server-side path. No auto-save or local storage is used.

Labor estimates use assigned work hours × hourly rate, not task duration or
allocation again. Materials use quantity × unit rate. Summary rows are not
added to project totals. Server-side decimal arithmetic and explicit half-away
rounding preserve currency display precision; no binary browser arithmetic is
used to calculate displayed costs.

## Simulated worker

`SimulationQueue` processes **one job at a time**, via `IProjectAdapter`. Only the
`FakeProjectAdapter` is wired into the runnable lab:

- **Success** returns a schedule name, task count, SHA-256 of the exact submitted
  UTF-8 input and `isNativeMpp: false`.
- **Failure** injects an adapter error.
- **Timeout** waits until the five-second deadline cancels the fake operation.
- **Cancel** applies to queued or running simulations; subsequent jobs can run.

Every job has a unique ID and a captured JSON string; later editor changes do
not mutate it. Finished jobs release their input snapshot. The queue holds at
most 8 waiting jobs and history at most 32 entries. A full queue/history returns
429, not an unbounded wait. **Clear finished simulations** retains active jobs.
The UI refreshes status only while jobs are active and the page is visible.

Downloads are named `simulation-only.json`. There is no native Project adapter,
COM call, child process, MPP artifact, arbitrary command or output path. Timeout
and cancellation verification concerns this cooperative fake adapter only; it
does not prove recovery from a hung Windows COM process. A production worker
still requires supervised Windows lifecycle/ownership tests and durable job
storage. This lab never kills an existing user Project session.

## Local API boundary

All `/api/*` requests require the per-session bearer code. Browser requests with
a foreign `Origin` are rejected; CORS is not enabled. Bodies, including chunked
requests, have a 1 MiB accepted-input limit. Static assets contain no token or client schedule.
Responses are non-cacheable, and input text is rendered with DOM text APIs.
There is no arbitrary file/fixture route: examples are allowlisted. No request
bodies, query strings or bearer codes are logged by the application.

API routes: `GET /api/examples/{name}`, `POST /api/inspect`, `POST /api/review`, and
`GET/POST/DELETE /api/simulations`, with `GET /api/simulations/{id}` and
`POST /api/simulations/{id}/cancel`. Simulation submission requires a
`scenario=success|failure|timeout` query parameter and valid schedule JSON.
Inspection rejects malformed JSON, duplicate properties and input limits, but
does not grant acceptance to a draft. Only full review and simulation submission
require all schema and semantic rules to pass. HTTP/1 oversized-body refusals
explicitly close the connection rather than leave an unread rejected upload on
a connection advertised as reusable. To avoid cutting off a small eager upload
mid-write, a known-length rejected body up to 1 MiB + 64 KiB can be read into a
fixed discard buffer, for at most two seconds, before sending 413. Only this
rejection path temporarily permits those transport bytes; it never parses,
renders, queues or accepts a schedule larger than 1 MiB. Requests using
`Expect: 100-continue` are rejected from their headers without requesting the
body. Larger uploads and clients continuing after rejection can encounter a
closed transport rather than a readable 413; the server does not drain an
unbounded body to preserve a connection.

Connect accepts one attempt at a time and disables its controls while pending.
Failed attempts restore the controls for retry; submissions after the workspace
opens are ignored so no late connection can replace an editable draft.

This is not OAuth, per-user production ownership, HTTPS ingress, retention
policy or live ChatGPT artifact handoff. Those remain separate acceptance gates.

## Verification

```sh
make check
RUNNER_TEMP="$HOME/.cache/tmp/opencode" make check-workflows
npm ci
npx playwright install chromium
make check-quality
make check-browser
```

`tests/PlanningLab.Tests/LabTests.cs` runs a real ephemeral Kestrel HTTP host, not
only endpoint mocks. Tests cover API access/origin checks, static files, examples,
validation and size rejection, checklist/cost arithmetic, serialization,
snapshot isolation, cancellation, failure/timeout recovery and queue bounds.
The existing CI runner discovers this test project on Windows and Linux.

The shared browser flow at `tests/PlanningLab.Browser/flows.js` is now an exported
function run by `planning-flow.spec.js` through `make check-browser`. The suite
starts a **disposable** lab session. It modifies drafts, downloads JSON and clears
finished simulations. `review-fixes.spec.js` separately verifies strict imports
and delayed-response protection.
It checks editing, round-trip export/import, malformed imports, stale review
protection, injected HTML safety, diagram rendering, fake-job lifecycle and a
390-pixel mobile viewport. Browser checks are a separate integration command and
CI job, not silently claimed as part of `make check`.

### Original prototype verification — 2026-12-12

- `make check`: **120 tests passed** (6 schema, 22 MCP, 18 Planning Lab,
  74 validator/preview), 90 local documentation links, plus existing CLI/probe
  guard and MCP-client demo checks.
- `make check-workflows`: passed.
- Saved Playwright flow: **23 checks passed** against the running HTTP lab,
  including actual JSON downloads/imports, blank-number rejection and a
  390-pixel viewport. The latest run serves the working-tree client through
  request interception without restarting the user's running lab.
- Preflight also verifies that an empty preview CLI input path returns usage
  exit 2 rather than an unhandled exception.
- New hosted Windows CI, native Project and live ChatGPT tests were **not run**.
  Publishing is separate; local results are not a shipping or live-acceptance stamp.

### Review-fix verification — 2026-12-12

The isolated fix round passes 123 schema/.NET tests (6 schema, 22 MCP,
20 Planning Lab, 75 validator/preview) and nine automated browser tests, including
the original 23-check workflow. Biome, dead-code checks, ShellCheck, scoped C#
formatting and workflow lint pass locally. A deliberate CRLF-source build passes
the new script-normalization regression.

The earlier PR's Windows run exposed a connection reset after an oversized
upload. The fix explicitly closes rejected HTTP/1 connections; a new regression
checks the header and subsequent request. Fresh hosted Windows verification of
the fix is still required. Neither the Linux regression nor the fake worker
establishes native Project or live ChatGPT acceptance.
