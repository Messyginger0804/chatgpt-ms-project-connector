# Schedule contract v1 (#13)

[JSON Schema](../contracts/schedule-v1.schema.json) is the structural source of
truth, using draft 2020-12 with **format assertions enabled**. This is a contract
for new schedules, not a working Project adapter. Unknown properties are rejected.
Breaking changes require a new schema version; do not silently reinterpret v1.

## Identity, hierarchy and dates

- `id` is stable within its entity collection, case-sensitive and independent of
  position. References use IDs, never names, WBS codes or Microsoft row numbers.
- `parentId: null` identifies a root; other parents must be summary tasks.
  Input array order defines sibling display order, not identity.
- `wbsCode` is an optional display code; Project row IDs are output-only.
  Supplied WBS codes must be unique.
- Summary dates/costs roll up in Project; no direct duration, work or cost loading.
  Milestones have zero duration implicitly; only ordinary tasks take assignments.
- `startDate` and exception dates use Gregorian `YYYY-MM-DD`. Calendars use local
  wall-clock working minutes, not UTC elapsed time; Project calculates actual
  dates. No promised finish dates are encoded or calculated by validation.
- Every task explicitly selects a calendar. `week` contains ISO days 1–7
  (Monday–Sunday), each once. Intervals are half-open minute offsets since
  midnight, e.g. `[540,1020]` = 09:00–17:00. Empty intervals mean nonworking.
  Intervals must be increasing/nonoverlapping; overnight shifts must be split.
  Exceptions override the entire date, including empty holiday intervals.
  V1 requires at least one regular weekly working interval per calendar.
- `minutesPerDay`/`minutesPerWeek` are explicit duration conversion settings, not
  guesses from shifts. V1 uses the same conversion settings across calendars
  because Project settings are project-wide; actual shifts may differ.

## Duration, work, dependencies and money

- Durations carry a decimal `value` and unit: minutes/hours/days/weeks. Hours
  mean 60 working minutes; days/weeks use the explicit calendar conversion
  settings. Elapsed durations, months and ambiguous strings are unsupported.
- `workHours` is assigned person-effort, **not** task duration. `units` is a
  positive allocation fraction at most 1 (`"0.5"` = 50%). Work and material
  assignments are discriminated; materials use `quantity` and a resource unit.
- Task type and effort-driven behavior are explicit. Fixed-work requires
  effort-driven true and at least one work assignment. Multiple assignments may cause Project to recalculate
  duration; validation does not implement that engine or promise exact dates.
- Dependencies use from=predecessor, to=successor, FS/SS/FF/SF, and signed integer
  **working-minute** lag. Negative lag is explicit lead. Links to summaries,
  duplicate endpoint pairs, self-links and cycles are unsupported.
- Quantities/rates are decimal strings (up to nine integer/four fraction digits),
  avoiding binary floating-point ambiguity. One currency per schedule: ISO
  three-letter code and explicitly supplied decimal places (0–4); the caller
  must confirm these describe a real currency. Rate precision must not exceed
  those places. Use decimal arithmetic; round each assignment once to the
  currency places, midpoint away from zero, then sum leaf assignments only.
- Do not supply precomputed task costs as well as assignments. Fixed costs,
  overtime, rate escalation, taxes and currency conversion are outside v1.
- [Basic example](../fixtures/basic.json) and
  [labor/material example](../fixtures/labor-materials.json) are synthetic,
  reviewable inputs, not confirmed client schedules. The latter represents
  **10 work hours × USD 50.00/hour = USD 500.00 labor**, plus
  **3 panels × USD 25.00 = USD 75.00 materials**, expected total USD 575.00.
  These arithmetic expectations do not prove Project's saved costs.

## Validation and review

Required information cannot be replaced by an assumption or a silent default.
`assumptions` lists proposed choices for user review, never evidence of approval.
Schema validation checks shape/types/units; #12 supplies reference, cycle,
calendar and assignment semantics. Both must pass before automation. User
review/clarification precedes generation; validation success alone is not approval.

Run contract checks from the repository root:

```sh
# In a virtual environment if the pinned test dependency is not installed:
python3 -m pip install -r tests/requirements.txt
python3 -m unittest discover -s tests -p 'test_*.py' -v
```

Python is only a development-time independent schema checker. The planned
runtime remains C#/.NET. Native MPP, calculated dates and costs still require
Windows save/reopen tests; live ChatGPT download testing remains separate.

## C# semantic validator and command (#12)

The C# validator embeds this schema using JsonSchema.Net (dependency lock files
included), then checks references/uniqueness, hierarchy and dependency cycles,
intervals/overrides, common calendar conversion settings, positive quantities,
allocation fractions, resource-kind consistency, rate precision and fixed-work
requirements. It rejects duplicate JSON properties, inputs over 1 MiB and
nesting deeper than 32. It preserves explicit assumptions for review. It does
not modify the input, calculate dates/costs, approve assumptions or invoke COM.

With .NET 10 SDK, from the repo root:

```sh
dotnet run --project src/ScheduleValidation -- fixtures/labor-materials.json
dotnet test tests/ScheduleValidation.Tests -c Release
```

The command writes a JSON report with `isValid`, `errors` and `assumptions`.
Errors have JSON Pointer `path`, stable `code` and a human-readable `message`.
Graph-cycle errors identify `/tasks` or `/dependencies`; reference/assignment
errors identify individual fields. Exit 0 = valid; 1 = invalid; 2 = CLI usage,
unreadable file or pre-read file-size rejection. Assumptions are never approvals.
This is an operator-local file command, not a remotely exposed file-read tool.

Without .NET installed locally, `make check` runs Python contract checks and an
isolated, digest-pinned .NET SDK container (Docker required). The container copies
only contract/fixture/source/test directories to tmpfs; source is mounted
read-only, no network service/port or shared database is created, and container
build outputs disappear on exit. Package restore uses public NuGet feeds.
