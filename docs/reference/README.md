# Local Reference Library

Official documentation for the ChatGPT–Microsoft Project connector. Start with [integration-feasibility.md](integration-feasibility.md) for the cited research summary and unresolved questions.

## Reading order

1. **Project fundamentals:** WBS codes, summary tasks, dependencies, and costs.
2. **Project automation:** Application object, tasks, resources, assignments, calendars, calculation, and saving native MPP files.
3. **Integration:** MCP tools, transports, authorization, SDKs, and ChatGPT developer mode.
4. **Operational constraints:** Microsoft's unattended Office automation guidance.

## Snapshot format

`sources.tsv` lists the official source URLs and local filenames. Downloaded text snapshots are in `snapshots/`; the download report records successes and failures individually.

Snapshots are reading aids, not an offline copy of entire documentation sites. HTML pages are reduced to readable text; images, interactive examples, navigation, and some formatting may be absent. Refer to the source URL for authoritative formatting and updates. Documentation may change after retrieval.

These documents describe APIs, not a guarantee that the proposed architecture is supported or that live Microsoft Project automation has been tested.

## Important boundaries

- Target the installed **Microsoft Project desktop application on Windows**, not assume Planner or Microsoft Graph can generate MPP files.
- Keep **task duration** distinct from **assigned work hours** when estimating labor costs.
- Validate native MPP generation, interactive-session requirements, and licensing before committing to an implementation architecture.
- Confirm ChatGPT can securely reach the connector and deliver the resulting file; local desktop automation and remote MCP connectivity are separate problems.
- Do not expose Project automation as arbitrary commands, scripts, or unrestricted filesystem access.
- Live automation tests must run on the Windows machine with an appropriate Microsoft Project installation. They cannot be verified on this Linux workspace.
