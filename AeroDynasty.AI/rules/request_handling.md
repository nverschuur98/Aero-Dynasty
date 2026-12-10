---
title: Request Handling Rules — How To Approach New Requests
scope: AeroDynasty (all projects)
---

# Request Handling

Split out of `context/workflow.md` on 2026-08-28 — this is behavioral ("how to work"), not descriptive ("how the app works"), so it belongs in `rules/` with everything else of that kind, not mixed into a context file.

## New Feature Requests
1. Read [context/overview.md](../context/overview.md) if it isn't already in context, then the specific `context/*.md` file(s) the request actually touches — see [token_optimization.md](token_optimization.md) for the full loading policy.
2. Ask clarifying questions if the request is ambiguous.
3. Identify existing components/ViewModels/patterns to reuse — check [ui_components.md](../context/ui_components.md) and [workflow.md](../context/workflow.md)'s shell/list/detail table for the closest existing shape — before proposing anything new. See [component_reuse.md](component_reuse.md).
4. Propose the architecture (which tier — shell/list/detail/popup — the new screen belongs in; which existing patterns it follows).
5. Ask permission before: creating new systems, creating new UI components, modifying JSON schemas, modifying simulation behavior — see [proposals.md](proposals.md).
6. Generate diffs for small changes; full files only when creating new files or rewriting the majority of an existing one.

## Bug Fix Requests
1. Ask for reproduction steps if not given.
2. Check [known_bugs.md](../context/known_bugs.md) first — the fix may already be understood, or the bug already logged as open with useful leads, before reading any code.
3. Identify and read only the relevant files.
4. Propose the fix; simulation-formula or schema changes still require permission even as a "bug fix" if they change game behavior other systems depend on (see [proposals.md](proposals.md)) — a pure logic-error fix (null check, off-by-one, wrong exception type) does not.
5. Generate a diff.
6. Log the bug (if not already logged) and mark it fixed once done — see [bug_tracking.md](bug_tracking.md). This step is not optional and not deferred to session wrap-up.

## Documentation Requests
- Generate/update `.md` files under `AeroDynasty.AI/`, following the existing structure (`context/` for what-is, `rules/` for how-to-behave — a file that's actually behavioral doesn't belong in `context/` even if it's convenient to leave it there, per this exact file's own history).
- Keep documentation concise, technical, and grounded in verified source reads — don't describe intended/idealized behavior as if it were confirmed fact; call out where reality diverges (as this file set does throughout).
- When source changes invalidate a doc, update the relevant file in the same change rather than letting it drift (see [token_optimization.md](token_optimization.md)).
- Keep `context/overview.md`'s "Where to look for what" table current when adding, splitting, or renaming a doc — it's the only thing that makes a new file discoverable.

## Refactor Requests
- Ask permission before large refactors (crossing the Core/WPF/App boundary, touching more than one class's public shape, or touching anything in [architecture.md](../context/architecture.md)'s "known deviations" list).
- Maintain MVVM boundaries and the shell/list/detail/popup hierarchy described in [workflow.md](../context/workflow.md) — don't collapse or rename tiers without discussing it, since the same-name-in-different-namespace convention is intentional, not a smell to "clean up."
- Small, single-file refactors that don't change public shape or cross project boundaries don't need permission.
