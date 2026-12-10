---
title: Token Optimization Rules
scope: AeroDynasty (all projects)
---

# Token Optimization — Tiered Loading

Rewritten 2026-08-28. The previous version of this rule said "read all `.md` files in `AeroDynasty.AI/` at session start" — that was fine when the folder was small, but it means session-start cost grows forever as these docs get *more* useful, which is backwards: better documentation should make sessions cheaper, not more expensive. The fix is to split "always relevant" from "relevant if the task touches it" and only pay for the second tier when it's actually needed.

## Tier 0 — always in context, every session (cheap, ~20KB total)
- `/CLAUDE.md` — loaded automatically by Claude Code itself, nothing to do here.
- Every file in `AeroDynasty.AI/rules/` — small and behavioral; a rule that only applies to *some* tasks still needs to be known before you can tell which task you're in.
- `AeroDynasty.AI/context/overview.md` — the index. Not detail itself, just the map to it (the "Where to look for what" table).

If these aren't already in context at the start of a non-trivial task, read them first, together, before doing anything else.

## Tier 1 — load on demand, per task
Everything else in `AeroDynasty.AI/context/` (`architecture.md`, `data_models.md`, `simulation.md`, `ui_components.md`, `workflow.md`, `known_bugs.md`, `technology.md`). Use `overview.md`'s table to pick exactly the file(s) the current task touches — a UI bug doesn't need `simulation.md`; a route-demand change doesn't need `ui_components.md`. Read only those, not the whole tier.

**This is not optional-but-recommended — reading tier 1 wholesale defeats the entire reason these files are split by topic.** If a task turns out to touch a second area partway through, read that file too at that point; don't pre-load it "just in case."

## Also
- Read repo folder structure (`Glob`/directory listing) if the request touches an area not covered by any tier-1 doc, or if a doc's own content suggests it may be stale (check git history / recent commits for the affected files first).
- Read `.cs`/`.xaml` files only when the task actually requires their current exact content (implementing a change, verifying a claim before recommending it, debugging) — the docs are a mental model, not a replacement for reading load-bearing source before acting on it. A doc can go stale; verify anything you're about to change or state as fact.
- Reuse existing components/services (see [component_reuse.md](component_reuse.md)) instead of re-deriving equivalents.
- Ask permission before scanning substantially more of the repo than the task requires (e.g. don't read every ViewModel to fix one bug).
- Generate diffs (via Edit) for small, targeted changes; full files (via Write) only when creating a new file or rewriting the majority of an existing one.
- For multi-file investigations larger than ~3 targeted lookups, delegate to a search/explore agent rather than reading files serially in the main conversation.

## Keeping these docs cheap to use — applies to whoever edits them, human or AI
- Each `context/*.md` file stays scoped to one topic (see its `scope:` frontmatter) so tier-1 loading can stay selective. If a file starts covering two genres that change at different rates (e.g. descriptive context vs. behavioral rules), split it — see `workflow.md`/`rules/request_handling.md` for the precedent. A transient split can also be merged back: `technology.md` was split into `technology.md` + `technology_plan.md` while the feature was under construction (2026-08-28), then the plan was folded back and deleted once v1 shipped (2026-08-29) — a live build tracker earns its own file *during* a build, not after.
- A file mixing multiple top-level (`#`) documents is a signal it should probably be two files, not one — that's what the split above was watching for.
- When source code changes in a way that invalidates a doc (new model field, new ViewModel, new component, changed simulation formula, a component deleted/renamed), update the relevant tier-1 file in the same change rather than letting it drift - and update `overview.md`'s table too if the change adds, removes, or renames a file.
- Keep tier 0 lean on purpose - its cost is paid on *every* session regardless of task, so it's the one place where "worth restating for clarity" loses to "already said once, point there instead."
