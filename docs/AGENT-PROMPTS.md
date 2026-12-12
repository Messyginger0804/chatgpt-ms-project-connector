# Agent Work Prompts

These are portable task prompts, not installed agent definitions. Select a suitable existing implementation or review agent; they do not require a particular provider or model.

## Master kickoff prompt

> We are building a ChatGPT MCP connector that generates native Microsoft Project `.mpp` files using installed Microsoft Project on Windows. The mega goal is a downloadable, valid, cost-loaded Integrated Master Schedule from plain-language project instructions.
>
> Read `README.md`, `client-requirements-transcript.md`, `docs/DELIVERY-PLAN.md`, and `docs/reference/integration-feasibility.md`. Consult the local official reference snapshots for API details.
>
> Start with G0.1 only: propose the architecture, language/runtime, component contracts, Windows session requirements, authentication/file-delivery approach, and the smallest feasibility probes. Label verified facts, recommendations, and live-test unknowns. Do not build the full application or treat a mock as proof of native MPP generation. Return the proposed decision and exact next work unit for approval. Do not commit, push, deploy, or change shared infrastructure.

## Reusable bounded implementation prompt

Copy this prompt and substitute one goal ID from the delivery plan.

> Implement **[GOAL ID AND TITLE]** from `docs/DELIVERY-PLAN.md`, and nothing beyond that goal.
>
> Read the project README, client transcript, relevant reference documentation, approved architecture decisions, and prerequisite goal results. Confirm dependencies are satisfied; if missing decisions block correct work, stop and list them rather than inventing contracts.
>
> Before editing, identify the files you will own, acceptance checks, and platform requirements. Preserve unrelated changes. Do not modify shared interfaces without explicit coordination. Use the smallest maintainable implementation and add tests for success and failure behavior.
>
> Use validated structured inputs, not arbitrary code execution. Do not expose unrestricted filesystem access, print credentials, open public network access, alter licensing settings, or kill an existing user-owned Project process. Do not commit, push, create issues, or deploy unless separately authorized.
>
> Run available checks. On Linux, use adapter tests where appropriate but explicitly mark Windows COM, native MPP read-back, and live ChatGPT tests as pending if unavailable. A fake adapter or renamed file is not acceptance evidence.
>
> Return: goal ID; changed files; behavior delivered; commands and results; live checks passed versus pending; blockers; interface changes; and the next eligible goal. Stop when this goal is complete.

## Goal-specific instructions

Append the matching instruction to the bounded implementation prompt:

| Goal | Additional instruction |
|---|---|
| G0.2 | Build only the minimal Windows probe and its run instructions. Never overwrite or close a pre-existing user project. |
| G0.3 | Use an innocuous fixture artifact. Prove actual user download rather than assuming a tool response creates a ChatGPT attachment. |
| G1.1 | Specify work versus duration, dependency semantics, calendar assumptions, money precision, and stable identifiers explicitly. |
| G1.2 | Test invalid graphs and inconsistent inputs; avoid reimplementing Microsoft's scheduling calculations. |
| G2.1 | Verify saved-and-reopened values, not only successful COM method returns. |
| G2.2 | Include 10 work hours at $50/hour plus a separate material cost; verify totals and avoid summary-task double-counting. |
| G2.3 | Track connector-owned processes and artifacts; use failure injection to test safe cleanup and serialized execution. |
| G3.1 | Follow the selected SDK and supported transport; test tool schemas and job-state transitions. |
| G3.2 | Test ownership and expiration at both the job and download boundaries. |
| G4.1 | Write realistic user prompts, explicit missing-information cases, and expected structured outcomes. |
| G4.2 | Require live ChatGPT, the Windows worker, and Microsoft Project read-back. Report blocked acceptance honestly. |
| G5.1 | Document steps observed to work, including session startup and failure recovery, without including credentials. |

## Independent review prompt

> Review the changes for **[GOAL ID]** against its acceptance criteria and the approved architecture. Read the diff and relevant documentation without editing files. Focus on correctness, security, Project scheduling/cost semantics, ownership of files/processes, and unsupported claims of live verification.
>
> Return actionable findings with severity, file/line, consequence, and a verification or remediation suggestion. Separate blockers from optional improvements. Do not approve Windows or ChatGPT acceptance without actual recorded evidence. Do not commit, push, or deploy.
