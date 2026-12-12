---
status: accepted
---

# Deliver the first real output through a file-based personal-computer workflow

The owner directed this delivery priority: the first real delivery is a manual,
file-based workflow, not a live ChatGPT connector. This ADR records that
ordering decision. It is **not** proof that native `.mpp` generation works;
the feasibility prerequisites from [ADR 0001](0001-connector-architecture.md)
and the Windows probe remain open. No issue is closed or waived by this decision.

## Context

- The intended user cannot use ChatGPT on the work computer; he can use it on his
  personal computer.
- There is no connector or network access to the work computer, so the
  MCP-first sequencing in ADR 0001 (OAuth gateway, HTTPS ingress, browser
  download) cannot be the first real delivery path.
- A manual file workflow needs no MCP, no remote HTTPS route and no OAuth.

## Decision

The first real delivery is:

1. ChatGPT on the **personal** computer creates schedule content and the user
   downloads a versioned schedule JSON file (the v1 contract in
   [SCHEDULE-CONTRACT.md](../SCHEDULE-CONTRACT.md)).
2. A local converter on the **personal Windows computer** with licensed
   **desktop** Microsoft Project validates the JSON, supports review, populates
   a new Project instance and saves a new, genuine `.mpp` file.
3. The user reviews the result, then transfers **only the finished `.mpp`** to
   the work computer by an employer-approved method.

Microsoft Project does not directly import our custom JSON, so the C# converter
must create the native file through desktop Project automation. ChatGPT creates
schedule content; it does not create the Project file. A schema-specific
prompt/skill may assist ChatGPT in emitting valid v1 JSON, but it never
replaces the conversion code.

This stays **one codebase shipped in stages**. The converter reuses the
existing validator, editor and preview components; it is not a separate
permanent product or branch, and neither is the MCP harness.

## Alternatives

- **JSON transfer to the work computer with local offline conversion.** If
  licensed desktop Project only exists on the work computer, this is an
  alternative — but only subject to owner/employer approval. It is not the
  default and not a promised connection.
- **MCP connector first (ADR 0001 order).** The existing local MCP harness
  stays as an optional later connection over the same validator/converter,
  only after approved auth, ingress and live tests. It is not removed or
  rebuilt for the file-based workflow.

## Compliance and prerequisites

- Work information may only be sent to the personal ChatGPT with employer
  approval. Nothing in this workflow bypasses work-computer restrictions.
- The personally installed Project license, version and interactive session are
  **unverified prerequisites**. Web-only Project/Planner is not the required
  desktop COM environment.
- The converter must never attach to, quit or overwrite a user-owned Project
  session or files; it isolates its owned output directory and Project
  instance, as in ADR 0001. The live Project worker lifecycle remains
  unverified, and the Planning Lab's simulated cancellation is not evidence of
  recovery from a hung COM process.
- The first version creates **new** schedules. Editing existing `.mpp` files
  remains later, distinct scope.

## Consequences

- Converter-first ordering supersedes the original MCP-first sequencing in ADR
  0001; that ADR's component boundaries remain useful for the later optional
  MCP connection.
- The immediate work order is recorded in
  [DELIVERY-PLAN.md](../DELIVERY-PLAN.md): finish review fixes and quality
  gates, package the schema-specific JSON prompt/instructions, implement the
  safe local Windows converter/Project adapter, verify save/reopen fidelity
  (including 10 work hours × $50/hour = $500 labor, 3 panels × $25 = $75
  materials, total $575), and package supervised desktop use.
- Acceptance still requires real Windows save/reopen evidence, not mocks,
  renamed files or simulated jobs.
