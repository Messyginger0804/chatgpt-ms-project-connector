---
status: accepted
---

# Separate the MCP gateway from interactive Project automation

> **Historical context (2026-12):** [ADR 0002](0002-file-based-first-delivery.md)
> records the owner-directed decision to deliver the first real output through a
> file-based personal-computer workflow (ChatGPT schedule JSON → local Windows
> converter → saved `.mpp`). That converter-first ordering supersedes the
> MCP-first sequencing proposed here; the gateway/worker/delivery boundaries and
> safety rules below remain useful guidance for the later optional MCP
> connection. This document is kept as written: its unverified prerequisites and
> referenced issues are neither waived nor closed by ADR 0002.

G0.1 / #14 under epic #1. The owner approved this architecture in the goal
execution conversation by replying “approve”. This accepts the design, not
live feasibility, licensing clearance, service exposure or deployment.
Use a validated schedule contract between an authenticated MCP gateway and a
serialized Windows worker; keep artifact delivery separate from both. Native MPP
generation depends on installed Project, not a replacement scheduling engine.

## Evidence and environment

**Observed at initial G0.1 assessment:** branch `docs/project-foundation`;
documentation only. Subsequent goal work added the standalone probe, schedule
contract and platform-independent validator with executable tests. The execution environment is Linux.
No target Windows session, Project installation, or target ChatGPT account has
been verified here. Local documentation is evidence of API capabilities, not
evidence that the client's environment works.

| Required fact | Current status / evidence needed |
|---|---|
| Target Windows edition/build | Owner directs assuming latest stable; exact installed edition/build unverified; operator records `winver` output |
| Project edition/version/build and architecture | Owner directs assuming latest stable Project desktop; exact installed edition/build/architecture unverified; record File > Account > About Project |
| Recipient Project version | Assume latest stable per owner; verify when opening deliverables |
| Project activation and permitted automation use | Unknown; owner confirms licence terms with vendor/licensing contact; do not supply keys |
| Interactive session and operator | Proposed dedicated licensed standard user; confirm who supervises dialogs and recovery |
| ChatGPT plan, workspace role and custom MCP permission | Unknown; operator checks settings/admin policy |
| OAuth issuer/client registration | Not selected; confirm provider supports the chosen ChatGPT flow |
| Network route, hostname and download host | Not selected; require approval before exposure or provisioning |

The owner selected their Windows laptop over the existing private network as the
Windows test host. Tailnet status reports it online with Windows; this does not
prove Project is installed or provide interactive automation access. An SSH
attempt on port 22 timed out; no firewall or access configuration was changed.

**Documented facts (saved official sources):**

- [Project FileSaveAs](../reference/snapshots/project-file-save-as.md)
  documents the native `MSProject.mpp` format.
- [Office automation guidance](../reference/snapshots/office-server-automation.md)
  warns against unattended/non-interactive automation, modal hangs, concurrency
  and licensing risks. Its Applies To list includes Project 2010 editions;
  this does not establish support or licensing for the client's unknown build.
- [Official C# SDK](../reference/snapshots/mcp-csharp-sdk.md) provides an
  ASP.NET Core HTTP server package. No package/runtime compatibility was tested.
- [MCP transport](../reference/snapshots/mcp-transports.md),
  [ChatGPT developer mode](../reference/snapshots/openai-chatgpt-developer-mode.md)
  and [authentication](../reference/snapshots/openai-apps-sdk-authentication.md)
  describe relevant integration requirements; verify current source requirements
  and actual workspace controls during G0.3.
- File download behavior remains unproved; see
  [feasibility analysis](../reference/integration-feasibility.md), sections 4–5.

## Proposed runtime and topology

The owner subsequently directed assuming the latest versions throughout. Use
latest stable, mutually compatible Windows, Project desktop and .NET/SDK releases
for planning, not preview releases. This is not evidence of installed versions,
activation, licensing permission, ChatGPT workspace access or a working network
route. Record exact versions during the live probes for reproducibility.

Recommend C# on .NET 10 LTS, subject to target OS and selected SDK compatibility
checks. ASP.NET Core plus the official MCP C# SDK handles Streamable HTTP; a
separate Windows-targeted console worker hosts Project COM calls on a dedicated
STA thread. COM activation, instance isolation and library/bitness compatibility
must pass G0.2 before this runtime is considered validated. Pin versions when
implementation begins, not by assuming the snapshot's latest packages work.

For the first single-owner pilot, place gateway and worker on the Windows host,
but keep their process and code boundaries separate. The gateway must never
activate COM on a request thread. Start the worker manually in the logged-in
user's interactive session, not as SYSTEM or a Windows service. This is a risk
mitigation, not a claim of Microsoft support.

Proposed flow:

`ChatGPT -> approved HTTPS ingress -> OAuth-protected MCP gateway`

`gateway -> local owned job spool -> serialized interactive worker -> artifact store`

`user browser -> HTTPS download boundary -> owner-authorized artifact`

Use a user-private local spool with restrictive Windows ACLs and atomic job
claiming for the pilot; no shared database or public worker port. Bind local
services per environment policy, enforce host firewall/access restrictions, and
never expose the spool or COM remotely. Ingress/tunnel product, DNS, certificates,
OAuth provider and browser download authentication remain approval decisions.
Do not assume a private MCP tunnel also routes browser downloads.

## Component contracts (production gateway, worker and delivery not yet implemented)

| Boundary | Input | Output and invariant |
|---|---|---|
| Schedule model/validator | Versioned structured schedule | Canonical validated schedule or field-specific errors and explicit assumptions; no COM |
| MCP gateway | Authenticated principal and schema-bounded tool arguments | Validation, submit, status and result operations; principal comes from verified token, never user-supplied owner ID |
| Job spool | Server-generated job ID, owner, schema version, immutable validated input | Atomic claim; `queued -> running -> succeeded/failed/needs_operator`; stale running jobs require reconciliation, never blind retry |
| Windows worker | Claimed validated job, server-owned output directory | One job at a time; native MPP plus save/reopen evidence, or sanitized error; never arbitrary code, URLs or caller-selected paths |
| Artifact store/delivery | Owner-scoped artifact ID | Filename, size, SHA-256 and expiring authorized download; never raw local paths or cross-owner access |

Stable schedule IDs, Project row IDs and WBS codes are distinct. G1.1 defines
the exact schema, duration/work units, calendars, currency precision and fixture
values. Project calculates dates and costs; the validator does not duplicate it.
Submission returns a job ID promptly; subsequent status calls avoid reliance on
an untested ChatGPT request deadline. Do not assume MCP Tasks extension support.

Use OAuth authorization-code/PKCE with issuer, audience, expiry and scope checks
at every protected boundary; verify discovery and registration in G0.3. A download
page should authenticate the same owner in the browser rather than assume the
browser inherits ChatGPT's token. If this is unusable, stop for review of a
short-lived bearer-link alternative; never silently expose schedule files.
No tokens in tool content, URLs or logs under the proposed owner-login approach.
Propose a 15-minute download authorization and 24-hour artifact retention for
owner review; enforce expiry on retrieval and cleanup, including failed outputs.

Do not attach to or quit an existing user Project session. If a new owned
instance cannot be proven isolated, fail and request operator intervention.
Timeouts quarantine the job and prevent further automation until ownership and
state are reconciled. Never kill by `WINPROJ.EXE` name. Partial outputs are not
downloadable. Reject uploads, path traversal and unbounded inputs.

## Alternatives and consequences

- Python with pywin32 is plausible but adds a separate MCP/runtime decision;
  C# keeps typed contracts and Windows automation in one language.
- A remote gateway with outbound worker polling avoids Windows ingress but adds
  hosting, credentials and an additional transport; defer unless network policy
  requires it.
- Unattended service automation is not the default given Microsoft's warnings.
  Graph Planner and renamed XML/CSV do not satisfy native MPP output.
- Existing-file editing, multi-user hosting and alternative exports are outside
  this pilot. A PDF/XML fallback cannot count as MPP acceptance.
- This proposal tightens the feasibility analysis's process-name watchdog and
  alternative-export suggestions; those are not implementation authority.

## Operator-executable live checklist and acceptance record

These are manual test steps, not an implemented probe. Record operator, UTC time,
versions, exact command once a probe exists, expected/actual results and sanitized
evidence in each task. Do not mark live checks passed from mocks.

1. **G0.1 approval:** owner reviews runtime, process boundaries, spool, single-owner
   scope, retention, licensing risk and ingress/auth questions. Record approval
   or requested changes on #14. Obtain Windows access and the environment facts
   above; never post passwords, tokens or product keys.
2. **G0.2 / #5, after approval:** in the intended interactive Windows session,
   record Windows/Project versions and COM activation. Run a separately built
   probe in a fresh output directory: create two automatically scheduled tasks,
   set a finish-to-start dependency, save as `MSProject.mpp`, close only its owned
   project, reopen and read names, relationship and calculated dates. Verify no
   existing project changed and open the result in the recipient's Project.
   Fail on unexpected prompts, shared-instance attachment or read-back mismatch.
3. **G0.3 / #9, after approval and authorized ingress setup:** register an OAuth
   protected Streamable HTTP stub in the actual ChatGPT workspace. Invoke it,
   download an innocuous fixture via the selected browser-authenticated route,
   compare its hash, and reject anonymous/wrong-owner/expired access. Record
   transport, auth configuration without secrets, file size and observed UI.
4. **Later worker tests / #4:** repeat jobs and deliberately test lock/disconnect,
   modal dialogs, timeout, crash, restart and concurrency on disposable owned
   instances. Confirm no user process/file is closed, killed or overwritten.
5. **Later integration / #3:** verify actual downloaded MPP hierarchy, dates and
   costs after reopen, including 10 work hours at $50/hour = $500 plus separate
   materials. Both G0.2 and G0.3 must pass live before architecture validation.

**Current result:** architecture accepted by the owner; G0.1's reviewed-decision
criterion passes. Windows, licensing, ChatGPT connectivity and file-download
checks are all pending; acceptance of the design does not validate these.
No service exposure or live probe has been performed. The #5 standalone
[native-MPP probe](../../probes/NativeMpp/README.md) is implemented and compiles
with the .NET 10 SDK; its non-Windows guard passes. Live execution is blocked on
interactive Windows/Project access; version selection may proceed under the
owner's latest-stable assumption, but installed versions remain unverified.
#5 remains open. Independent schedule-contract and semantic-validation work
can proceed without it; the owner explicitly authorized this while the Project
installation is pending. #9 still requires ChatGPT access and approved auth/ingress decisions.

The owner subsequently authorized a local MCP connector without Microsoft/Windows
interaction. The [stdio development harness](../LOCAL-MCP.md) wraps validation
and serves one harmless test resource, with an actual SDK client demo. It opens
no network endpoint and does not change the proposed production Streamable HTTP,
OAuth or browser-download boundaries. This is partial #9 preparation, not live
ChatGPT proof or completion of the downstream job/security tasks.
