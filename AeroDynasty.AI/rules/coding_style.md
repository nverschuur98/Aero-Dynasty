---
title: Coding Style
scope: AeroDynasty (all projects)
---

# Coding Style

## Naming
- PascalCase for classes, methods, properties, public fields.
- camelCase for private fields and locals (some existing code uses a leading underscore for private fields/backing fields, e.g. `_currentFuelPrice`, `_instance` — treat `_camelCase` as the accepted private-field convention).
- snake_case is NOT allowed anywhere in C# code.
- Suffix classes by role where appropriate: `ViewModel`, `Manager`, `Data` (e.g. `SaveGameManager`, `GameData`, `GameState`). The template additionally asks for `Service`/`Engine` suffixes going forward for new service-style classes — none exist yet, so apply this to new code rather than renaming existing classes.
- Base/internal-only classes are prefixed with `_` (e.g. `_BaseModel`, `_BaseViewModel`, `_PeriodModel`) — follow this convention for future shared base classes.

## Structure
- One class per file, file name matches class name.
- No god classes. `GameData` and `GameTasks` are already large or approaching it — do not keep adding unrelated responsibilities to these two; extract new simulation subsystems into new Core classes (with permission, see [proposals](proposals.md)).
- No UI logic in AeroDynasty.Core.
- No business/simulation logic in Views or in AeroDynasty.WPF components.

## Patterns
- Prefer services over static helpers for new subsystems. Existing code leans on singletons (`GameData.Instance`, `GameState.Instance`) and `internal static` task methods (`GameTasks`) — this is the established pattern; don't rewrite it as part of unrelated changes, but new orthogonal subsystems should prefer an instantiable service/class over another static singleton where practical.
- Prefer composition over inheritance, except for the existing shared base classes (`_BaseModel`, `_BaseViewModel`, `_PeriodModel`) which exist specifically to share `INotifyPropertyChanged` plumbing and period-activation logic — reuse those rather than reimplementing.
- Use interfaces for new Core services. Existing models/utilities are concrete classes with no interfaces; introducing interfaces is fine for new, testable services but is not required for simple POCO models.

## WPF
- No code-behind beyond `InitializeComponent()` and trivial UI glue (e.g. wiring a DependencyProperty, forwarding a routed event). Business/game logic in a `.xaml.cs` file behind an App view is a violation and should be moved to the corresponding ViewModel.
- Bindings must go through ViewModels (`DataContext`), not through code-behind field access.
- Reusable, styleable controls live in AeroDynasty.WPF as `UserControl`s with `DependencyProperty`s for anything a consumer needs to bind.

## JSON / Data Loading
- All JSON asset parsing happens in `GameData` using `System.Text.Json` (`JsonDocument`/`JsonElement`), not a serialization attribute/DTO approach. Follow this existing pattern for new asset types rather than introducing a second JSON library or a `System.Text.Json` source-generated/attribute-based model.
- Loaded models remain plain POCOs (see [data_models.md](../context/data_models.md)) — no parsing/game logic inside the model constructors beyond simple derived-field computation.
