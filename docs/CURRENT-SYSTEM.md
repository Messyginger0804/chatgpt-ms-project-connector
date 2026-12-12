# Current system

What exists today, in one codebase shipped in stages. The validator, preview,
Planning Lab and MCP harness are existing components; the planned converter
will reuse them rather than become a separate permanent product or branch.
The delivery direction is recorded in
[ADR 0002](adr/0002-file-based-first-delivery.md); goal-level acceptance
criteria live in [DELIVERY-PLAN.md](DELIVERY-PLAN.md).

## Components

### Schedule contract v1

- [JSON Schema](../contracts/schedule-v1.schema.json) (draft 2020-12) with
  stable IDs, hierarchy, calendars, duration units, dependency types/lag,
  resources, work/material assignments, decimal money and explicit assumptions.
  See [SCHEDULE-CONTRACT.md](SCHEDULE-CONTRACT.md).
- Fixtures: `basic.json`, `labor-materials.json`, `multi-phase.json`. The
  labor/material fixture encodes **10 work hours × USD 50/hour = USD 500
  labor** plus **3 panels × USD 25/panel = USD 75 materials**, total
  **USD 575**. Python contract tests check schema/fixture arithmetic.

### C#/.NET 10 validator and CLI

`src/ScheduleValidation` embeds the schema (JsonSchema.Net) and adds semantic
checks: references, hierarchy/dependency cycles, calendar intervals, allocation
fractions, rate precision, fixed-work rules, duplicate properties, 1 MiB and
depth limits. The CLI writes a JSON report (`isValid`, field-specific `errors`,
unapproved `assumptions`); exit 0 valid, 1 invalid, 2 usage/file access. It
does not modify input, calculate dates/costs or invoke COM.

### HTML review preview

The same CLI with `--preview` (or `make preview`) emits a standalone HTML
review: hierarchy, dependency endpoints/types/lags, assignments, and separate
labor/material input estimates for tasks, rollups and the project — plus
optional fixed-phrase JC hype and Dilt roast branding
([SCHEDULE-PREVIEW.md](SCHEDULE-PREVIEW.md)). It does not calculate dates,
critical path or a Gantt chart.

### Local stdio MCP demo

`src/LocalMcp` (`make demo-mcp`) runs a real MCP SDK client against a real
child server over stdio: a `validate_schedule` tool and one harmless test
artifact with size/SHA-256 checks ([LOCAL-MCP.md](LOCAL-MCP.md)). No network
listener, no OAuth, no `.mpp` tool. It demonstrates protocol behavior only; it
is **not** a live ChatGPT integration. It remains an optional later connection
over the same validator/converter, not a removed or rebuilt component.

### Planning Lab

`src/PlanningLab` (`make planning-lab`) is a local ASP.NET Core single-user app
protected by a per-launch access code ([PLANNING-LAB.md](PLANNING-LAB.md)):

- Task/resource/assignment/dependency editor forms plus an advanced JSON
  editor covering the full contract.
- JSON import and explicit draft/validated exports (up to 1 MiB).
- Revision-aware validation and review checklist: any edit invalidates
  validated exports, confirmations and simulation submission.
- Dependency **topology** diagram of accepted, acyclic inputs — link types and
  lags only, never dates or a Gantt chart.
- Separate labor and material **input estimates** (work hours × rate;
  quantity × unit rate), not Project-calculated costs.
- A serialized **fake** Project worker (`FakeProjectAdapter`) exercising
  success, failure, timeout and cancellation scenarios. Its only output is a
  simulation-only JSON download flagged `isNativeMpp: false`.

### Native-MPP probe

`probes/NativeMpp` is the implemented standalone Windows probe (two dependent
tasks saved and reopened as `.mpp`). It compiles and its non-Windows guard
passes; **live Windows/Project execution has not happened**
([probe README](../probes/NativeMpp/README.md)).

## What the system does not do

- It does not generate `.mpp` files or run Microsoft Project automation on
  Windows yet; the safe local converter/Project adapter is upcoming work.
- It does not prove live ChatGPT integration, connectivity or file download.
- It does not calculate Project dates, critical path or resource leveling.
- The Planning Lab never touches a Project process; its simulated cancellation
  is not evidence of recovery from a hung COM process.

## Verification status

- This change includes review fixes and developer checks. Local Linux results
  are not a Windows or CI stamp.
- PR #21's original hosted Windows run failed after an oversized upload. The
  review fix explicitly closes rejected HTTP/1 connections; the current PR's
  checks must pass at its exact head before that fix is considered verified on
  Windows. Consult the PR for live CI status rather than treating this document
  as a permanent pass/fail claim.
- Run `make check` for schema, documentation-link and .NET tests;
  `make check-workflows`, `make check-quality` and `make check-browser` are
  separately invoked developer checks. See [CI.md](CI.md).
