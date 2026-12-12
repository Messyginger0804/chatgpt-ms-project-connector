# Delivery Goals and Stages

## Current product goal

A user describes approved project requirements in ChatGPT on a personal
computer, downloads schedule JSON, reviews it locally, and uses licensed desktop
Project on personal Windows to create a new genuine `.mpp`. Only the finished
file moves to the work computer by an approved method. No connection to the work
computer or live MCP integration is required for this first delivery.

## Original connector goal (historical)

A user describes a project in ChatGPT, reviews the proposed schedule and assumptions, and downloads a genuine Microsoft Project `.mpp` file containing a useful, cost-loaded Integrated Master Schedule. The file is generated using installed Microsoft Project on the Windows machine and opens correctly in Project.

The schedule includes WBS hierarchy, tasks, milestones, durations, dependency relationships, calculated dates, working calendars, resources, assignments, labor costs, and material costs.

## Current priorities (converter-first, per ADR 0002)

The owner directed a file-based first delivery: ChatGPT on the personal
computer creates schedule JSON; a local converter on the personal Windows
computer with licensed desktop Microsoft Project creates the genuine `.mpp`;
only the finished file transfers to work by an employer-approved method. See
[ADR 0002](adr/0002-file-based-first-delivery.md). Current priority order:

1. Finish the review fixes and quality gates, requiring fresh hosted checks at
   the published head before considering them accepted.
2. Package the schema-specific JSON prompt/instructions that help ChatGPT
   produce valid v1 schedule JSON. The prompt assists; it never replaces the
   conversion code.
3. Implement the safe local Windows converter/Project adapter plus a CLI/UI
   action, reusing the existing validator, editor and preview components in
   this one codebase.
4. Verify Windows save/reopen fidelity: tasks, hierarchy, calendars,
   dependencies, resources, assigned work and materials, and costs — including
   10 work hours × $50/hour = $500 labor, 3 panels × $25 = $75 materials,
   total $575.
5. Package supervised desktop use (operator instructions for the personal
   Windows computer).
6. Optional MCP connection later, over the same validator/converter, only
   after approved auth, ingress and live tests.

The first version creates **new** schedules; editing existing `.mpp` files is
later, distinct scope. Transferring JSON to a work computer for offline local
conversion is an alternative only subject to owner/employer approval — not the
default and not a promised connection.

The stages below remain the historical plan and goal-level acceptance
reference. They are kept intact: the converter-first ordering changes when
goals are pursued (notably the MCP-first G0.3 → Stage 3 sequencing), and that
historical dependency order needs a later reconciliation pass. Nothing below
is automatically completed, waived or closed by the new ordering.
The G0.3 live MCP gate applies to the optional connector track; it is not a
prerequisite for the newly selected manual file-based delivery. Native Project
save/reopen and safe session/file ownership still require live verification.

## Delivery rules

- This is a proposed implementation plan, not proof of working automation.
- Build small, independently verifiable work units. Do not ask one agent to implement the entire product.
- Use the official reference library in `docs/reference/`. Check current source documentation when behavior is uncertain.
- Tests using a fake Project adapter do not prove native MPP generation, date calculation, or ChatGPT file delivery.
- Build platform-independent components here; test Microsoft Project automation on Windows.
- Do not defer the highest-risk feasibility tests until after the entire product is built.
- Do not run Project invisibly as a Windows service and assume it is supported. Confirm interactive-session behavior and licensing.
- Create new schedules first. Editing uploaded MPP files is a later capability.

## Stage 0 — Define contracts and prove the risky boundaries

### G0.1 — Confirm environment and architecture

Record the target Windows/Project versions, licensing questions, ChatGPT access requirements, interactive-session assumptions, and intended network topology. Propose a language/runtime and explain its Project automation and MCP support before implementation.

**Done:** A reviewed architecture decision separates the MCP endpoint, validated schedule model, Windows worker, and file delivery boundary. Unknowns have explicit live tests.

### G0.2 — Prove native MPP creation

Build a minimal, separately runnable Windows probe that creates two dependent tasks and saves a new `.mpp` file in a dedicated output directory without touching an existing user project.

**Done:** On Windows, the file reopens and the tasks and dependency can be read back. Until executed, report “probe implemented; live verification pending.”

### G0.3 — Prove ChatGPT connectivity and file handoff

Build a minimal MCP capability that returns an innocuous test artifact through a documented delivery mechanism. Confirm the chosen transport and authentication requirements.

**Done:** An authorized ChatGPT user can invoke the tool and download the artifact; unauthorized access fails. No public deployment or network exposure without approval.

**Gate:** G0.2 and G0.3 must pass live before calling the end-to-end architecture validated. Independent components can be developed against explicit contracts while live tests are pending.

## Stage 1 — Define and validate schedule data

### G1.1 — Schedule schema and examples

Define a versioned schema with stable internal identifiers, parent/child relationships, milestones, project start date, duration units, calendars, dependency types and lag, resources, assignments, work hours, rates, material quantities, and currency. Keep internal IDs, Project row IDs, and WBS codes distinct.

**Done:** Valid examples cover a basic schedule and the client example: 10 work hours at $50/hour equals $500 labor, plus materials.

### G1.2 — Semantic validation

Reject missing references, hierarchy or dependency cycles, invalid units, negative quantities where invalid, and inconsistent assignments. Report incomplete information and assumptions clearly. Do not implement a competing scheduling engine.

**Done:** Automated positive and negative tests demonstrate useful, field-specific errors without requiring Windows.

## Stage 2 — Generate the schedule in Microsoft Project

### G2.1 — Tasks, hierarchy, dependencies, and calendars

Map the approved schema to Project tasks, summary tasks, milestones, calendars, and relationships. Use automatic scheduling where intended and let Project calculate dates.

**Done:** Windows read-back tests confirm hierarchy, dependency types, working-day behavior, and calculated dates after saving and reopening.

### G2.2 — Resource and cost loading

Add work resources, rates, assignments, material resources, material quantities, and any explicitly supported fixed costs. Set work, units, and task scheduling behavior deliberately.

**Done:** The client labor example reads back as $500 before materials; material costs and summary totals match fixture expectations without double-counting.

### G2.3 — Safe worker lifecycle

Serialize jobs, use isolated output directories, return actionable errors, handle timeouts, and clean up only processes and files owned by the connector. Never kill the user's existing Project session.

**Done:** Failure and concurrency tests show no silent overwrite, cross-job contamination, or indefinite wait. Document recovery requiring user intervention.

## Stage 3 — Expose the workflow through MCP

### G3.1 — MCP tools and job contract

Provide narrowly scoped validation, generation, job-status, and result operations as needed by the validated architecture. Long-running work must not rely on an unverified ChatGPT request timeout.

**Done:** SDK/client integration tests cover valid requests, invalid requests, queued work, completion, and failures.

### G3.2 — Authentication and artifact security

Implement the chosen supported authorization flow and secure file retrieval. Enforce ownership, expiration, retention, safe paths, input limits, and secret-free logs.

**Done:** Tests reject unauthorized access, other users' artifacts, traversal attempts, and expired downloads. No unrestricted commands or arbitrary file access are exposed.

## Stage 4 — Validate the complete user experience

### G4.1 — Conversation guidance and realistic fixtures

Document example prompts and clarification behavior. Include basic schedules, multi-phase WBS, milestones, nonworking days, mixed dependency types, labor, and materials.

**Done:** Missing facts are clarified or labeled as assumptions; a user can review the schedule before generation.

### G4.2 — Live end-to-end acceptance

Run the complete ChatGPT-to-Windows-to-MPP workflow and inspect the downloaded file in Microsoft Project, including its Gantt chart and costs.

**Done:** Record versions, input, expected versus actual results, timing, and limitations. Do not mark success based only on mocks or an `.mpp` filename.

## Stage 5 — Make it repeatable for the client

### G5.1 — Installation, operation, and handoff

Document supported prerequisites, installation, configuration, authentication, startup in the correct user session, recovery, artifact cleanup, and uninstall steps.

**Done:** A second operator follows the guide successfully on the target Windows machine.

## Dependency order and safe parallel work

This order reflects the original MCP-first plan; [ADR
0002](adr/0002-file-based-first-delivery.md) supersedes its sequencing with the
converter-first priorities above. Reconcile this list in a later documentation
pass rather than treating any item as automatically complete.

- G0.1 establishes shared boundaries before implementation tasks begin.
- G0.2, G0.3, and G1.1 can proceed independently after G0.1.
- G1.2 follows G1.1; G2.1 follows the schema and Windows probe.
- G2.2 follows G2.1; G2.3 can develop against the agreed adapter contract.
- G3.1 follows the schema and connectivity probe; G3.2 follows the authentication/file-delivery decision.
- G4.1 can start with approved fixtures; G4.2 requires the integrated worker, MCP tools, security, and live access.
- G5.1 records actual working behavior after acceptance, not assumed installation steps.

## Later, separately approved scope

- Uploading and modifying existing MPP files.
- Multi-user hosting, enterprise deployment, and high availability.
- Advanced baselines, earned value, resource leveling, and master/subproject linking.
- Alternative generation engines or non-MPP exports.

## Agent work units

Use [AGENT-PROMPTS.md](AGENT-PROMPTS.md). Each goal identifier above is a candidate issue, not an existing GitHub issue. Split a goal further if it cannot be reviewed and verified as one bounded change. New work units should be scoped from the current-priorities list above; the historical goal prompts still apply where their acceptance criteria match.
