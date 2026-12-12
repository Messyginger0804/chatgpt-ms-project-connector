# Microsoft Project Integrated Master Schedule delivery

## Project overview

Turn a plain-language project description into a genuine, cost-loaded
Microsoft Project Integrated Master Schedule (`.mpp`): connected activities and
milestones, with dependencies, calendars, resources, assigned work and
material costs.

This is **one codebase shipped in stages** — schedule contract, validator,
review preview, Planning Lab, local MCP harness and (upcoming) the Windows
converter are components of this repository, not separate permanent products
or branches.

## Current delivery direction

Per [ADR 0002](docs/adr/0002-file-based-first-delivery.md), the first real
delivery is a file-based workflow on the end user's personal equipment:

1. ChatGPT on the **personal computer** creates schedule content; the user
   downloads a versioned schedule JSON file (v1 contract).
2. A local **C# converter** on the personal Windows computer with licensed
   **desktop** Microsoft Project validates the JSON, supports review,
   populates a new Project instance and saves a new, genuine `.mpp`.
3. After review, **only the finished `.mpp`** transfers to the work computer
   by an employer-approved method.

The user cannot access ChatGPT on the work computer, and this workflow makes no
connector or network connection to it. Microsoft Project does not directly import our custom JSON, so
the converter must create the native file. A schema-specific prompt/skill
assists ChatGPT but never replaces the conversion code. No MCP, remote HTTPS
route or OAuth is required for this manual workflow; the existing local MCP
harness remains an optional later connection over the same validator/converter.
Work information may only be sent to the personal ChatGPT with employer
approval. If licensed desktop Project exists only on the work computer,
transferring JSON there for offline conversion is an alternative subject to
owner/employer approval — not the default.

## What exists now

See [docs/CURRENT-SYSTEM.md](docs/CURRENT-SYSTEM.md) for the full component
inventory and verification status. Summary:

- Versioned schedule contract (JSON Schema), fixtures and Python contract
  tests, including the client cost example (10 h × $50 = $500 labor,
  3 panels × $25 = $75 materials, total $575).
- C#/.NET 10 semantic validator and CLI (`dotnet run --project
  src/ScheduleValidation -- fixtures/labor-materials.json`).
- Standalone HTML review preview with separate labor/material estimates and
  optional fixed-phrase JC hype / Dilt roasts (`make -s preview >
  preview.html`).
- Local stdio MCP validation/artifact demo (`make demo-mcp`) — protocol demo
  only, not a live ChatGPT integration.
- Local, access-code-protected Planning Lab (`make planning-lab`): editor,
  JSON import/export, revision-aware validation/checklist, dependency topology
  (not dates or Gantt), separate labor/material input estimates and a
  serialized fake Project worker whose only output is simulation-only JSON.
- Implemented standalone native-MPP Windows probe (`probes/NativeMpp`); live
  Windows/Project execution pending.

The application does **not** yet generate `.mpp` files, run Windows Project
automation or prove live ChatGPT integration; the standalone probe is not a
finished converter. Review fixes and developer checks are included in this
change. Local results do not replace hosted Windows CI or native Project tests.

Run `make check` for schema, documentation-link and .NET tests (Python test
requirements and Docker required).

## Intended schedule content

Depending on the user's instructions, the schedule should support:

- Project phases, summary tasks, and a work breakdown structure.
- Tasks and milestones.
- Durations and scheduling dates.
- Dependencies between tasks.
- Working calendars.
- Resources and resource assignments.

The first version creates **new** schedules. Editing existing `.mpp` files is
later, distinct scope.

## Important technical constraint

The deliverable must be a genuine `.mpp` file, not a CSV or Project XML file
renamed with an `.mpp` extension. Native generation runs through licensed
desktop Microsoft Project on the personal Windows computer. The installed
Project license, version and interactive session are **unverified
prerequisites**; web-only Project/Planner is not the required desktop COM
environment. The converter must never attach to, quit or overwrite a
user-owned Project session or files; it isolates its owned output and session.

## Documentation

- [What exists now: components and verification status](docs/CURRENT-SYSTEM.md)
- [ADR 0002 — file-based first delivery (current direction)](docs/adr/0002-file-based-first-delivery.md)
- [ADR 0001 — connector architecture (historical context, later MCP boundaries)](docs/adr/0001-connector-architecture.md)
- [Mega goal, current priorities, and delivery stages](docs/DELIVERY-PLAN.md)
- [Client explanation and requirements transcript](client-requirements-transcript.md)
- [Local official-documentation library and reading guide](docs/reference/README.md)
- [Integration feasibility, constraints, and live-test questions](docs/reference/integration-feasibility.md)
- [Download report with links to 55 saved reference pages](docs/reference/download-report.md)
- [Master kickoff and bounded agent work prompts](docs/AGENT-PROMPTS.md)
- [Standalone Windows native-MPP feasibility probe](probes/NativeMpp/README.md)
- [Versioned schedule contract, units and examples](docs/SCHEDULE-CONTRACT.md)
- [Conversation guidance, review steps and realistic fixtures](docs/CONVERSATION-GUIDE.md)
- [Local-only MCP connector and runnable demo](docs/LOCAL-MCP.md)
- [Local HTML schedule review preview](docs/SCHEDULE-PREVIEW.md)
- [Editable local Planning Lab, dependency diagram and simulated worker](docs/PLANNING-LAB.md)
- [Continuous integration and merge checks](docs/CI.md)

The reference library covers Project's automation API, WBS and task hierarchy,
scheduling, labor and materials, MCP, and ChatGPT integration. Source URLs and
retrieval timestamps are included in each snapshot.

## Questions still to resolve

- Exact Project edition/version/build, licensing and interactive-session
  behavior on the personal Windows computer (unverified prerequisite).
- Employer approval covering schedule content sent to the personal ChatGPT
  and the `.mpp` transfer method to the work computer.
- Recipient Project version for opening deliverables.
- Whether the later optional MCP connection is ever pursued, and with which
  approved auth/ingress boundaries (see ADR 0001).
