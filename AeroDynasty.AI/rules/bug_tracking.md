---
title: Bug Tracking Rules
scope: AeroDynasty (all projects)
---

# Bug Tracking — Log It, Don't Lose It

[context/known_bugs.md](../context/known_bugs.md) is the **single canonical registry** for every known bug across all three projects (Core, WPF, App). It existed before as a "Known bugs/dead code inventory" list buried inside `data_models.md`, scoped to that file's topic only — that meant bugs found while working on simulation, UI, or save/load had nowhere natural to go, and got lost in session summaries and chat history instead of surviving where a future session could find them. This rule exists so that stops happening.

## When Claude finds a bug
Log it in `known_bugs.md` **as soon as it's identified**, not deferred to session wrap-up:
- A new numbered entry at the end of the list (numbering is stable once assigned — never renumber existing entries, even if one gets fixed and its explanation shrinks).
- One line naming the file/class/method and the symptom is enough. Add a second line for root cause and fix approach once known, but don't wait on that to log the bug's existence.
- If it's the kind of bug that's easy to reintroduce (a subtle race, a locking-scope mistake, a rounding/truncation gotcha), say so explicitly — a "caution for next time" note earns its place far more than a terse one-liner would.

## When a bug is fixed
Mark the entry `~~struck through~~`, append the fix date, and a short note on what actually fixed it (and, if a first attempt was tried and didn't work or made things worse, say that too — it's worth knowing next time).

**Never delete an entry, fixed or not.** The point of this file is the history: what broke, why, and what actually fixed it (including a fix that turned out wrong) is exactly the context a future session needs to avoid repeating the same mistake or re-diagnosing something already understood. A resolved bug with its fix explained is more valuable sitting in this file than gone from it.

## When a fix isn't confirmed, or the root cause isn't found
Log it as **Open** (or **Open, unconfirmed** if a mitigation was applied without full certainty) rather than skipping it or waiting to be sure. Say plainly what's known, what's suspected, and what's still unexplained — a well-documented open question is far more useful to a future session than silence, and prevents re-investigating from scratch.

## Where this fits with everything else in `AeroDynasty.AI/`
- `context/*.md` files describe how the code *currently* works — update them when behavior changes.
- `known_bugs.md` describes what's *wrong* (or was wrong) with that behavior — a bug fix should usually touch both: the context file to reflect the corrected behavior, and this file to record that the bug existed and how it was resolved.
- Don't duplicate a bug's full forensic narrative into a context file's main prose — a short pointer back to its `known_bugs.md` entry is enough; keep the detailed "how we figured it out" story in one place.
