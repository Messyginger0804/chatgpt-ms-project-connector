# Integration feasibility: ChatGPT remote MCP -> Windows service -> Microsoft Project desktop -> native `.mpp`

Retrieval date for all sources: **2026-12-11**. Research only; no code, no GitHub resources.

Legend used throughout:
- **VERIFIED** = stated in a cited official page fetched on the retrieval date.
- **PROPOSED** = design recommendation derived from verified facts; not itself a documented fact.
- **UNKNOWN** = not established by sources; must be settled in a live test.

## 1. Summary

| Question | Answer |
|---|---|
| Can Project desktop be scripted to save a native `.mpp`? | VERIFIED: the Project VBA/COM object model exposes `Application.FileSaveAs` with `FormatID "MSProject.mpp"`. |
| Is it supported to run that unattended, as a service? | Microsoft's general Office guidance warns against unattended, non-interactive automation; applicability to the specific Project installation and licensing must be confirmed (section 3). |
| Can ChatGPT call a remote MCP server? | VERIFIED: yes, via Streamable HTTP (and legacy HTTP/SSE in the API), with OAuth 2.1 for user auth. |
| Will an MCP tool return a downloadable `.mpp` to the user seamlessly? | **UNKNOWN.** No fetched OpenAI or MCP source documents a generic "return an arbitrary file for download" path. |
| Is the Graph Planner API a substitute? | VERIFIED: no. It covers basic plans only and has no `.mpp` output (section 3). |

Overall: technically plausible with a **supervised, interactive-session, serialized** Windows worker. The two things that most need live proof are unattended-session behavior and file hand-back to the ChatGPT user.

## 2. Microsoft Project COM/VBA automation

### Verified facts
- Project has a VBA object model with `Application`, `Project` and `Task` objects. Source: https://learn.microsoft.com/en-us/office/vba/api/overview/project
- `Application.FileSaveAs(Name, Format, ..., FormatID, ...)` "saves the active project to a new file name or exports data to a file". `FormatID` values include `"MSProject.mpp"` (Project file), `"MSProject.mpt"`, `"MSProject.xml"`, `"MSProject.pdf"`, `"MSProject.csv"`. Default `Format` is `pjMPP`. Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.filesaveas
- `FileSaveAs` with `"MSProject.mpp.9"` shows a Compatibility Checker dialog. Password-protected files prompt the user if the password is missing. These are modal-prompt risks. Same source.
- `Application.FileOpenEx` opens a project or imports data. Omitting `Name` shows the Open dialog. `pjPromptPool` is the default for resource pools, and `IgnoreReadOnlyRecommended` suppresses one alert. Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.fileopenex
- `Application.DisplayAlerts` controls whether Project displays error messages while a macro runs, and resets to `True` when the macro finishes. Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.displayalerts
- `Application.Quit(SaveChanges)` defaults to `pjPromptSave` for new or changed projects, which would prompt. Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.quit
- Task properties used for modelling: `Task.WBS` (read/write string), `Task.OutlineLevel`, `Task.Duration` (minutes; read-only for summary tasks), `Task.Work` (minutes), `Task.Type` (`pjFixedUnits` default, `pjFixedDuration`, `pjFixedWork`), `Task.EffortDriven`, `Task.Cost`. Sources:
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.wbs
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.outlinelevel
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.duration
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.work
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.type
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.effortdriven
  - https://learn.microsoft.com/en-us/office/vba/api/project.task.cost

### Distinction from Microsoft Graph Planner
- VERIFIED: the Planner REST API creates plans and tasks inside Microsoft 365 groups. Its page states "Premium plans and tasks aren't available on the Planner API in Microsoft Graph. Only basic plans may be accessed". Nothing on that page produces `.mpp`. Source: https://learn.microsoft.com/en-us/graph/api/resources/planner-overview
- Conclusion: Planner API is not an equivalent route to a native `.mpp`. Only Project desktop (COM/VBA) was found to write `.mpp` via a documented API.

### UNKNOWN (live test)
- Exact Project edition, version and licence that will be installed (no system-requirements page was retrievable; the support.microsoft.com URL tried returned 404). Windows-only status of Project desktop is **not asserted** from a fetched source.
- Whether `Application.Visible = False`, `DisplayAlerts = False` and `FileOpenEx`/`FileSaveAs` suppress every dialog in the chosen build.
- Whether `.mpp` saved by the installed version opens in the user's version of Project.
- Behavior of `Task.Work` / `Task.Duration` (minutes) after setting `Task.Type` under different calendars. Verify by reading back values.

## 3. Windows, licensing, interactive desktop, unattended automation

### Verified facts
Source for all bullets: https://support.microsoft.com/en-us/topic/considerations-for-server-side-automation-of-office-48bcfe93-8a89-47f1-0bce-017433ad79e2
- Microsoft "does not currently recommend, and does not support, Automation of Microsoft Office applications from any unattended, non-interactive client application or component (including ASP, ASP.NET, DCOM, and NT Services), because Office may exhibit unstable behavior and/or deadlock".
- Office "assume[s] an interactive desktop and user profile". Modal dialogs on a non-interactive desktop cannot be dismissed, so the thread hangs indefinitely.
- "Server-side" also covers code started by Task Scheduler under SYSTEM, or from a workstation other than the logged-on user's interactive station.
- Office apps are non-reentrant STA servers with little scalability; concurrent instances need pooling or serialization to avoid deadlocks or corruption.
- Office does not authenticate incoming requests, and can run macros if untrusted files are opened. The page warns against opening files uploaded from anonymous sources.
- Licensing: "Current licensing guidelines prevent Office applications from being used on a server to service client requests, unless those clients themselves have licensed copies of Office." Using server-side automation to give functionality to unlicensed workstations "is not covered by the End User License Agreement (EULA)".
- Page scope caveat: it is an Office-wide article. It does not name Project specifically, and its prose is written about Office 2007-era products. Treating it as applicable to Project is an inference (PROPOSED), though Project is an Office-family desktop app.
- Microsoft's recommended alternative for server-side document generation is Open XML SDKs. That applies to Office document formats and has no stated applicability to `.mpp`.

### PROPOSED design consequences
1. Run the worker in a **logged-in interactive Windows session** for a dedicated, licensed user. Do not run it as a Windows service or SYSTEM scheduled task.
2. **Serialize** jobs: one Project instance, a queue, one job at a time.
3. Treat each generation as untrusted input. Build projects only from a validated structured schema. Never open user-supplied `.mpp`, `.xml` or macro-enabled files.
4. Set `DisplayAlerts = False` and use explicit `Password`, `ReadOnly` and `IgnoreReadOnlyRecommended` arguments. Add a watchdog that kills `WINPROJ.EXE` if a job exceeds a timeout.
5. Resolve licensing with the client or Microsoft before multi-user use. The EULA statement above concerns serving requests to unlicensed clients.

### UNKNOWN
- Whether the client's licence agreement permits this single-owner service pattern.
- Stability across repeated runs, crash recovery, and screen lock or RDP disconnect behavior.

## 4. ChatGPT remote MCP: transports and authentication

### Verified facts: transports
- MCP spec (2025-06-18) defines two standard transports: stdio and Streamable HTTP. Streamable HTTP uses one MCP endpoint supporting POST and GET, optional SSE streaming, and an optional `Mcp-Session-Id`. Servers must validate `Origin`. Source: https://modelcontextprotocol.io/specification/2025-06-18/basic/transports
- The legacy HTTP+SSE transport is deprecated by Streamable HTTP, with a documented backwards-compatibility path. Same source.
- OpenAI's Responses API "works with remote MCP servers that support either the Streamable HTTP or the HTTP/SSE transport protocols". Source: https://developers.openai.com/api/docs/guides/tools-connectors-mcp.md
- OpenAI plugin docs: the production endpoint "must support the MCP streamable HTTP transport", typically at `/mcp`. Sources:
  - https://developers.openai.com/plugins/build/mcp-server.md
  - https://developers.openai.com/plugins/deploy/connect-chatgpt.md
- ChatGPT adds a custom server at chatgpt.com/plugins -> plus -> **Add custom MCP server**, and the server URL must include the `/mcp` path. Workspace policies apply to who can add custom servers. Source: https://developers.openai.com/plugins/deploy/connect-chatgpt.md
- Private servers: OpenAI offers **Secure MCP Tunnel** (outbound-only `tunnel-client`). Limits stated: 10 MiB serialized request or response, 120 s absolute request deadline, 600 requests per minute per tunnel and application. Tunnels do not satisfy public plugin submission. Source: https://developers.openai.com/api/docs/guides/secure-mcp-tunnels.md
- Alternative for a private server: a public HTTPS proxy, with OpenAI-managed mTLS and published IP ranges. Source: https://developers.openai.com/plugins/build/mcp-server.md
- Caveat: the 120 s deadline is documented only for the tunnel. The equivalent limit on a direct public endpoint is not stated in the fetched pages, so Project generation time against it is UNKNOWN.

### Verified facts: authentication
Source: https://developers.openai.com/plugins/build/auth.md
- Authenticated servers must implement OAuth 2.1 per the MCP authorization spec (https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization).
- Required: protected-resource metadata (`/.well-known/oauth-protected-resource` or a `WWW-Authenticate` challenge); authorization server metadata that advertises `code_challenge_methods_supported` including `S256`; echo the `resource` parameter; authorization-code flow with PKCE.
- Client registration: CIMD (preferred, supports `none` or `private_key_jwt` token auth), DCR, or predefined clients.
- ChatGPT redirect URIs are `https://chatgpt.com/connector/oauth/{callback_id}` or `https://chatgpt.com/connector_platform_oauth_redirect`, depending on RFC 9207 `iss` support. Copy the exact URI from the server's management page.
- ChatGPT "does **not** support machine-to-machine OAuth grants such as client credentials, service accounts, or JWT bearer assertions, nor can it present custom API keys or customer-provided mTLS certificates."
- The server must verify the token on every request (signature, issuer, audience, expiry, scopes) and return `401` with `WWW-Authenticate` otherwise.
- Anonymous mode is allowed: "Many plugin MCP servers can operate in a read-only, anonymous mode", but anything exposing customer data or write actions "should authenticate users".
- Tool authorization UI needs per-tool `securitySchemes` plus runtime errors carrying `_meta["mcp/www_authenticate"]`.

### Verified facts: safety and confirmation
- OpenAI states ChatGPT requires manual confirmation before write actions, and tools should set accurate `readOnlyHint`, `destructiveHint` and `openWorldHint`. Sources:
  - https://developers.openai.com/api/docs/mcp
  - https://developers.openai.com/plugins/build/mcp-server.md
- Custom MCP servers are not verified by OpenAI. Tool results are model context and carry prompt-injection risk. Source: https://developers.openai.com/api/docs/mcp

### UNKNOWN
- Which ChatGPT plan or workspace role is available to the user and whether admin approval is needed for custom MCP servers.
- Whether a private (non-published) custom server is enough, or a public submission is wanted.

## 5. Downloadable generated file considerations (do not assume seamless)

### Verified facts
- MCP tool results (spec 2025-06-18) can contain `text`, `image`, `audio`, `resource_link` and embedded `resource` content, plus `structuredContent`. Resource links "are not guaranteed to appear in the results of a `resources/list` request". Source: https://modelcontextprotocol.io/specification/2025-06-18/server/tools
- Embedded resources carry `text` in the spec example. The fetched page shows no binary blob or size guidance for tool results, and no file-download semantics.
- OpenAI documents the `search` and `fetch` tool shapes (text results with a citable `url`) for company knowledge and deep research. Source: https://developers.openai.com/api/docs/mcp
- OpenAI "MCP Extensions" mention file viewers and editors that open files with supported extensions in a ChatGPT side panel (the example uses `stl`). Source: https://developers.openai.com/plugins/build/extensions.md
- Tool results should not include secrets or tokens. `_meta` is hidden from the model but is not a security boundary. Source: https://developers.openai.com/plugins/build/mcp-server.md

### What the sources do NOT establish
- No fetched source says ChatGPT will render a `resource_link`, embedded binary resource or base64 blob from a tool as a user-downloadable `.mpp`.
- No fetched source says the `.mpp` extension is supported by the file-viewer extension, or states a file size cap for tool results on a direct endpoint.

### PROPOSED design
1. Tool does not return the binary. It returns a short-lived, unguessable **HTTPS download URL** in `structuredContent` and a text `content` item, plus filename, byte size and SHA-256.
2. The download endpoint is served from the same public host, requires auth or a signed expiring token, and sets `Content-Disposition: attachment` and an explicit MIME type. The MIME type for `.mpp` is not established by any fetched source; choose and test one.
3. Also return a `resource_link` as a secondary path. Do not rely on it.
4. As a fallback, return an alternative export (`MSProject.xml` is a documented `FormatID`) or a PDF, so the user can still use the plan if `.mpp` hand-off fails.
5. Keep each tool call short. Make generation asynchronous: `start_job` returns a job ID, `get_job_status` and `get_download_link` poll. This avoids tying Project runtime to a request deadline.

### UNKNOWN (live tests)
- Does ChatGPT surface the URL as a clickable link? Does it allow `.mpp` download from the sandboxed conversation?
- Does a `resource_link` or embedded resource render, and is there a size cap?
- What happens in ChatGPT when the tool takes tens of seconds?

## 6. WBS vs schedule, and duration vs work (brief, for costing)

### Verified
- `Task.WBS` is a string code; `Task.OutlineLevel` expresses hierarchy. A level-3 task has two summary tasks above it. `Task.Duration` is read-only for summary tasks. Sources: URLs in section 2.
- `Task.Duration` and `Task.Work` are separate fields, both in minutes. `Task.Type` decides which of units, duration or work is held fixed when the schedule recalculates (default fixed units), and `EffortDriven` further affects recalculation.
- `Task.Cost` is the total task cost (read/write per the reference page).

### PROPOSED modelling
- **WBS** = the scope hierarchy (deliverables, summary and leaf tasks, WBS codes). It exists independent of dates.
- **Schedule** = durations, dependencies, calendars and constraints applied on top, which yield dates.
- **Duration** = elapsed working time on the calendar. **Work** = effort (person-time). Cost normally follows from work x resource rates, plus any fixed costs, so Work and resource assignment are what drive cost, not Duration.
- Collect both fields explicitly, plus the intended `Task.Type`, to avoid silent recalculation surprises.

### UNKNOWN (live test)
- How the client wants costs derived (resource rates vs fixed cost) and whether resources must be created. This document did not verify resource-assignment API behavior.

## 7. Open live-test checklist
1. Install Project on the Windows host; record edition, version, licence type.
2. Interactive-session COM run: create tasks, set WBS, outline, duration, work, type; `FileSaveAs` to `.mpp`; reopen to verify and read values back.
3. Check for any modal dialog during repeated runs; test crash recovery and timeout kill.
4. Confirm client licence terms for this usage.
5. Stand up a stub Streamable HTTP MCP server with OAuth 2.1; connect it in ChatGPT; confirm tool listing and auth.
6. Try each file hand-off method (URL, `resource_link`, embedded resource) and record what ChatGPT shows and allows.
7. Measure end-to-end latency against ChatGPT's tool-call behavior (the tunnel's 120 s limit is only a reference point).

## 8. Source list (all retrieved 2026-12-11)
- https://learn.microsoft.com/en-us/office/vba/api/overview/project
- https://learn.microsoft.com/en-us/office/vba/api/project.application.filesaveas
- https://learn.microsoft.com/en-us/office/vba/api/project.application.fileopenex
- https://learn.microsoft.com/en-us/office/vba/api/project.application.displayalerts
- https://learn.microsoft.com/en-us/office/vba/api/project.application.quit
- https://learn.microsoft.com/en-us/office/vba/api/project.task.wbs
- https://learn.microsoft.com/en-us/office/vba/api/project.task.outlinelevel
- https://learn.microsoft.com/en-us/office/vba/api/project.task.duration
- https://learn.microsoft.com/en-us/office/vba/api/project.task.work
- https://learn.microsoft.com/en-us/office/vba/api/project.task.type
- https://learn.microsoft.com/en-us/office/vba/api/project.task.effortdriven
- https://learn.microsoft.com/en-us/office/vba/api/project.task.cost
- https://learn.microsoft.com/en-us/graph/api/resources/planner-overview
- https://support.microsoft.com/en-us/topic/considerations-for-server-side-automation-of-office-48bcfe93-8a89-47f1-0bce-017433ad79e2
- https://modelcontextprotocol.io/specification/2025-06-18/basic/transports
- https://modelcontextprotocol.io/specification/2025-06-18/server/tools
- https://developers.openai.com/api/docs/mcp
- https://developers.openai.com/api/docs/guides/tools-connectors-mcp.md
- https://developers.openai.com/api/docs/guides/secure-mcp-tunnels.md
- https://developers.openai.com/plugins/build/mcp-server.md
- https://developers.openai.com/plugins/build/auth.md
- https://developers.openai.com/plugins/build/extensions.md
- https://developers.openai.com/plugins/deploy/connect-chatgpt.md

Fetch failures: `project.pjtasktype` (404) and a Project system-requirements support page (404). No claim in this document depends on either.
