# CLAUDE.md

Instructions for Claude Code sessions working in this repository. This file is the entry point — read it first, every session; it's short on purpose, since its cost is paid every time regardless of task.

## What this is
AeroDynasty — a WPF/.NET Framework 4.7.2 MVVM airline-management/tycoon game, three projects (Core/WPF/App). For anything beyond that one-line orientation, go straight to the index below rather than exploring the repo cold.

## Read this next — tiered, don't load it all at once
This repo's real documentation lives in `AeroDynasty.AI/`, and it's loaded in two tiers (full policy: [`AeroDynasty.AI/rules/token_optimization.md`](AeroDynasty.AI/rules/token_optimization.md)):
1. **Tier 0 (read now, alongside this file):** every file in [`AeroDynasty.AI/rules/`](AeroDynasty.AI/rules) plus [`AeroDynasty.AI/context/overview.md`](AeroDynasty.AI/context/overview.md) — small, and relevant regardless of task. `overview.md`'s "Where to look for what" table is the index to everything else.
2. **Tier 1 (load on demand):** every other file in `AeroDynasty.AI/context/` — architecture, data models, simulation mechanics, UI components, navigation, known bugs, the technology system. Read *only* the specific one(s) `overview.md`'s table points you to for the current task, not the whole folder.

Two of these matter enough to name here directly:
- **[`AeroDynasty.AI/context/known_bugs.md`](AeroDynasty.AI/context/known_bugs.md)** (tier 1, but check it early) — the single registry of every known bug across all three projects, open and fixed, with root causes and what actually fixed them. Check it before debugging something that might already be documented.
- **[`AeroDynasty.AI/rules/bug_tracking.md`](AeroDynasty.AI/rules/bug_tracking.md)** — **the moment you find a bug, log it in `known_bugs.md`**, don't wait until a session wraps up. When one gets fixed, mark it `~~struck through~~` with the date and what fixed it - never delete an entry. This is a standing rule, not a one-time ask.

## Critical gotchas — easy to lose an entire turn to these
- **Never build/compile the solution as a verification step.** Verify changes by careful reading instead - the user has been explicit and consistent about this across many sessions; compiling to check your own work wastes time and tokens. (Building because the user explicitly asks you to run/test something is a different situation and is fine.)
- **The `.csproj` files are old-style, with no auto-glob.** Every new `.cs`/`.xaml` file must be registered in the relevant project's `.csproj` (`<Compile>`/`<Page>` entries) *immediately* when created, or a later build cascades into confusing, seemingly-unrelated downstream errors that don't obviously trace back to the missing registration.

## Established conventions worth following without re-deriving
- **Money math stays in `Price`** - use its operators (`+`, `-`, `*`, unary `-`) and helpers like `Airline.addCash(Price)`/`SubtractCash(Price)`; only unwrap `.Amount` at a genuine unit boundary (e.g. formatting for display, JSON serialization). Currencies/exchange rates are expected to live in `Price` later, so code that unwraps early will need revisiting.
- **Wrapper-card layout**: every card built on the shared `Wrapper`/`WrapperTitle` pattern goes Title → one separator → buttons → content. Never add a second divider.
- Match the density and voice of comments already in a file you're editing - this codebase's comment style is intentionally thorough (see any recently-touched file in `Core/Utilities` for the calibration), not terse.
- Component reuse is a hard rule, not a suggestion - see [`AeroDynasty.AI/rules/component_reuse.md`](AeroDynasty.AI/rules/component_reuse.md) before writing new UI or a new service/utility.

## Current direction
UI work is proceeding map-centric: Routes is done, Airports (with filters) is next, then a full-screen Home map. A KSP-style technology/research system is designed but mostly not built yet, staged (mockup → plan → build), proposals-gated - see `overview.md`'s table for its docs rather than a hardcoded path here (it's been split/renamed before and will be again).

## Commits
Make sure that you create logical Git Commits so that the versioning of the application stays traceble
