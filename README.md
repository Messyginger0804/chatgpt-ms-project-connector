# Microsoft Project Integrated Master Schedule Connector

## Project overview

Build an MCP (Model Context Protocol) connector that connects ChatGPT to Microsoft Project scheduling capabilities. Users should be able to describe the project they need to schedule in plain language and receive a downloadable, native Microsoft Project (`.mpp`) file.

The intended output is an Integrated Master Schedule (IMS): a connected schedule of project activities and milestones, with dependencies that show how the work fits together.

## Primary requirement

**Prompt ChatGPT with scheduling instructions and receive an `.mpp` file that opens in Microsoft Project.**

For example:

> Create an Integrated Master Schedule for this project using the phases, milestones, durations, and dependencies I provide, and give me the Microsoft Project file.

ChatGPT should use the connector to turn those instructions into a structured schedule and return the resulting file for download. When essential scheduling information is missing, it should ask for clarification or clearly identify assumptions rather than silently inventing requirements.

## Intended schedule content

Depending on the user's instructions, the schedule should support:

- Project phases, summary tasks, and a work breakdown structure.
- Tasks and milestones.
- Durations and scheduling dates.
- Dependencies between tasks.
- Working calendars.
- Resources and resource assignments.

The exact scheduling features required for the first version will be confirmed before implementation.

## Potential follow-up capability

Users may also need to upload an existing Microsoft Project file, request changes through ChatGPT, and download a revised `.mpp` file. This is a proposed extension, not yet a confirmed first-version requirement.

## Important technical constraint

The deliverable must be a genuine `.mpp` file, not a CSV or Project XML file renamed with an `.mpp` extension. The approach for generating that format—and whether it requires Microsoft Project, another service, or a licensed library—still needs to be researched and validated.

The agreed direction is to install Microsoft Project on the Windows machine and run the connector's Project automation there. This is a proposed deployment approach, not yet a validated implementation. Interactive-session requirements, licensing, secure ChatGPT connectivity, and file delivery need confirmation.

## Documentation

- [Client explanation and requirements transcript](client-requirements-transcript.md)
- [Local official-documentation library and reading guide](docs/reference/README.md)
- [Integration feasibility, constraints, and live-test questions](docs/reference/integration-feasibility.md)
- [Download report with links to 55 saved reference pages](docs/reference/download-report.md)
- [Mega goal, delivery stages, and completion criteria](docs/DELIVERY-PLAN.md)
- [Master kickoff and bounded agent work prompts](docs/AGENT-PROMPTS.md)
- [Standalone Windows native-MPP feasibility probe](probes/NativeMpp/README.md)
- [Versioned schedule contract, units and examples](docs/SCHEDULE-CONTRACT.md)
- [Conversation guidance, review steps and realistic fixtures](docs/CONVERSATION-GUIDE.md)
- [Local-only MCP connector and runnable demo](docs/LOCAL-MCP.md)
- [Local HTML schedule review preview](docs/SCHEDULE-PREVIEW.md)
- [Editable local Planning Lab, dependency diagram and simulated worker](docs/PLANNING-LAB.md)
- [Continuous integration and merge checks](docs/CI.md)

The reference library covers Project's automation API, WBS and task hierarchy, scheduling, labor and materials, MCP, and ChatGPT integration. Source URLs and retrieval timestamps are included in each snapshot.

## Questions to resolve before building

- Does the first version only create schedules, or also modify existing files?
- Which Microsoft Project versions must the generated files support?
- Which scheduling features are required for the initial IMS?
- Where will the connector run, and will Microsoft Project be available there?
- What licensing, authentication, and file-storage requirements apply?

## Current status

The architecture, schedule schema/examples, C# validator and local-only MCP connector are available. Run `make demo-mcp` for a real local MCP validation/artifact round-trip, or `make check` for schema and .NET tests (Python test requirements and Docker required for checks). Use `make -s preview > preview.html` for a local HTML review of the default fixture's hierarchy, dependencies, assignment cost estimates and assumptions; see the [preview guide](docs/SCHEDULE-PREVIEW.md) for other inputs and limitations. A standalone native-MPP feasibility probe builds and passes its non-Windows guard; live Windows/Project and ChatGPT acceptance remain pending. The full application is not implemented.

Run `make planning-lab` for the local, access-code-protected editor with JSON
import/export, validation/checklist, dependency topology and a serialized fake
worker. See the [Planning Lab guide](docs/PLANNING-LAB.md). It does not calculate
Project dates, connect to ChatGPT or generate native `.mpp` files.
