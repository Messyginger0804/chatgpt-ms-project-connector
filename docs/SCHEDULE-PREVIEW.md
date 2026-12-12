# Local schedule review preview

Review a validated schedule without Microsoft Project or ChatGPT. The output is
a standalone HTML file: no external assets, network requests, server
or application sign-in are needed to open it.

## Run

From the repository root, with Docker available:

```sh
mkdir -p .local-artifacts
make -s preview > .local-artifacts/schedule-preview.html
```

The default input is [the labor/material example](../fixtures/labor-materials.json).
For another schedule:

```sh
make -s preview SCHEDULE=fixtures/multi-phase.json > .local-artifacts/multi-phase-preview.html
```

Open the HTML file in a browser. `SCHEDULE` is a local file path; the helper mounts
it and the source read-only, builds in disposable container storage, and writes
HTML to stdout. Build messages and validation failures go to stderr. Shell `>`
creates/truncates its destination before running the command; choose a new output
filename or use your shell's noclobber option to protect an existing file.
`.local-artifacts/` is ignored by Git.

With .NET 10 installed, the same CLI works directly on Windows or Linux:

```sh
dotnet build src/ScheduleValidation/ScheduleValidation.csproj -c Release
dotnet src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll --preview fixtures/labor-materials.json
```

Exit codes: **0** = HTML emitted, **1** = rejected schedule (JSON validation
report on stderr, no HTML), **2** = usage or file-access failure. The existing
validator invocation without `--preview` continues returning its JSON report.

## What it shows

- Task hierarchy from parent IDs, including summaries, milestones, optional WBS,
  supplied durations and calendar IDs. Siblings retain input order.
- Dependency endpoints, FS/SS/FF/SF types and signed lag in minutes.
- Assignments with resources, input hours/quantities, allocation units and rates.
- Separate labor/material estimates for tasks, summary rollups and the project.
- Calendar names and exception counts, plus assumptions requiring review.
- JC's Schedule Lab branding with 12 hype lines and 12 playful Dilt roasts.
  **Hype JC** and **Roast Dilt** select their respective pools; automatic rotation
  mixes both. Consecutive lines do not repeat.
  Quotes rotate every 25–45 seconds while the page is visible; toggle **Auto hype**
  off to pause them. **Enable voice**
  opts into occasional spoken hype; **Mute voice** stops it. Audio is off on
  load, stops when the page is hidden, and is not remembered across reloads.
  Only fixed hype/roast catchphrases are spoken, never schedule content. Speech uses an
  on-device browser voice when available; unsupported browsers remain text-only.
  The report remains readable with JavaScript disabled, and hype is hidden in print.

For the labor/material fixture: **10 work hours × USD 50/hour = USD 500 labor**,
and **3 panels × USD 25/panel = USD 75 materials**, totaling **USD 575**.
Allocation units describe availability; they do not multiply already-supplied
work hours again. Task duration is not substituted for assigned work.

Summary rows roll up descendants; project totals count each assignment once.
Decimal arithmetic is used without intermediate currency rounding. Display
values round half away from zero using the input currency precision, so rounded
line items may not sum exactly to a rounded total.

## Boundaries

These are **input-based estimates, not Microsoft Project-verified costs**.
Unassigned tasks are not priced; zero does not establish that a task is free.
V1 has no fixed-cost, tax or overtime fields.

The preview does not calculate task dates, critical path, calendar effects,
resource leveling, a Gantt chart or native `.mpp` output. The project start is
the requested input date, not an inferred task date. It neither changes the
schedule nor calls COM, ChatGPT or MCP. All schedule text is HTML-encoded; a
restrictive content security policy provides defense in depth. Only the fixed
branding script is allowed by its SHA-256 hash; schedule text never enters that
script. No external scripts, audio files or voice services are requested.

### Humor inspiration

The personalized lines were written for this preview after browsing
[Mantelligence's funny compliments](https://mantelligence.com/funny-compliments),
[Your Teen's friendly roasts](https://yourteenmag.com/family-life/communication/good-roasts)
and [Chandler Dean's roast-writing advice at McSweeney's](https://www.mcsweeneys.net/articles/how-to-roast-your-friend-just-enough-that-theyll-want-to-remain-your-friend).
These are inspiration sources, not claims about either person or a reproduced
joke collection. The jokes focus on fictional planning habits and exaggerated
praise. The preview does not fetch jokes or contact those sites at runtime.

Opening or sharing the preview reveals the schedule's task names, rates and
assumptions. Keep real client previews private.

## Checks

`make check` runs preview tests alongside the existing suites. Tests cover fixture
rendering, hierarchy ordering and rollups, labor/material arithmetic, allocation,
rounding/culture, HTML injection, invalid/oversized input and actual CLI exit and
output behavior. The existing hosted Windows/Linux test matrix discovers these
tests; local Linux results alone are not Windows verification.
