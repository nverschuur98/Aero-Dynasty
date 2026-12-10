---
title: Architecture
scope: AeroDynasty (all projects)
verified: 2026-08-22 (full deep-dive of Core, WPF, and App projects)
---

# Architecture

## Project boundaries (intended)
- **Core**: no UI dependencies, pure logic/models/services.
- **WPF**: reusable UI components only, no game logic.
- **App**: Views, ViewModels, navigation, user workflows.

**Reality check:** Core has two small `System.Windows.Data`/`ICollectionView` usages (`CollectionViewSource.GetDefaultView` in `Airport.GetAirports`, `AircraftModel.GetAircraftModels`, `Country.GetCountries`, `RouteDemand.GetRouteDemands`) — a WPF-namespace dependency inside Core. This is established, repeated, working convention (four classes use the identical pattern) — don't "fix" it as a drive-by cleanup; it would require introducing an abstraction across the whole codebase. Flag it if asked, but treat as intentional given how consistently it's used.

## MVVM enforcement (intended)
- Models: Core only. ViewModels: App only. Views: App only. UI components: WPF only.
- No business logic in Views. No UI logic in Core.

**Reality check — models are not simple POCOs today.** Verified during the deep dive, ranked by how much simulation/business logic they contain:
1. `RouteStatistics` (Core/Models/RouteModels) — thread-locked (`lock (_monthLock)`) year rollups, 13-month ring-buffer trimming, multi-field financial aggregation.
2. `Route` — scheduling-conflict detection (`SchedulesOverlap`, hardcoded 30-min turnaround), requirement validation (runway length, range), throws `ApplicationException` on violation.
3. `Registration` — fleet-wide scan to allocate the next registration number, base-26 encode/decode algorithms.
4. `Airline` — cash balance arithmetic/validation with thrown exceptions (`SufficientCash`/`SubtractCash`).
6. `Price.calcInflation` — inflation math on the money type itself.
7. `RouteLeg`/`RouteSchedule` — flight-time and day-rollover computation (defensible as derived properties, but non-trivial).

**Do not "fix" this as an unprompted refactor.** It's the established pattern the rest of the codebase (ViewModels, `GameTasks`) already depends on. Any change to move this logic elsewhere is a **simulation-behavior-adjacent architectural change** and requires permission first (see [proposals.md](../rules/proposals.md)) — moving `Route.AddSchedule`'s validation out of the model, for example, would ripple into every caller.

**WPF code-behind logic beyond trivial glue** (see [ui_components.md](ui_components.md) for detail): `MapView` (projection math, pan/zoom, marker/line drawing — extensive but justified, it's literally the drawing logic), `PriceInput` (currency input masking), `RouteSchedule`/`RouteScheduleWeek` (proportional layout math, day-of-week filtering — arguably belongs in a value converter, but is presentation logic, not business logic, so it doesn't cross the Core/WPF boundary rule).

## Dependency rules
- App → WPF: allowed and used extensively (every reusable control).
- App → Core: allowed and used extensively (`GameData.Instance`, `GameState.Instance` referenced directly from ViewModels — no DI container, no repository layer).
- WPF → Core: **not allowed** per the rule, but WPF components do bind to Core model types in their DPs (e.g. `MapView.Airport` is typed `AeroDynasty.Core.Models.AirportModels.Airport`, `RouteSchedule.RouteScheduleItem` is typed `AeroDynasty.Core.Models.RouteModels.RouteSchedule`). This is a **type-level reference to Core models**, not a call into Core game logic/services — WPF components don't call `GameData.Instance` or any Core method beyond reading properties on the model they're handed. Treat "WPF → Core not allowed" as "WPF must not depend on Core services/game logic," not as "WPF components can never be typed against a Core model" — the latter is already how the app works throughout.
- Core → WPF: not allowed; confirmed true except for the two `System.Windows.Data` usages noted above.

## Core services (`Core/Services`, added 2026-12-10)
The actions an airline performs live here, so the player's screens and (later) competitor airlines play by the same rules. Stateless, instantiable classes behind interfaces; view models create their own.
- `IRouteService` / `RouteService`: open and close a route, assign and unassign airliners, set fares, add and remove round trips. `CloseRoutesForClosedAirports` closes through it too.
- Contract: a `Check...` method changes nothing and returns a readable problem or null; the action runs it itself, returns an `OperationResult` and does all or nothing. Nothing in a service reads `UserData.Airline`. UI thread only (bound `ObservableCollection`s).
- `ResearchManager` (static, in `Utilities`) follows the same contract: `CheckResearch` / `Research` act for the airline passed in.
- App code must not edit `GameData.Routes`, `Route.ScheduledFlights` or `Route.AssignedAirliners` itself. The one exception is `CreateRouteViewModel`'s throwaway preview route. Save loading (`RouteConverter`) builds routes directly on purpose.
- `IFleetService` / `FleetService`: models on sale, an airline's fleet, which airliners can join a route, weekly utilisation, buying aircraft. App code must not add to `GameData.Airliners` or take the money itself.
- `IHubService` / `HubService`: which airports can be a hub, and granting one. `CheckEstablish` / `Establish` are where requirements and payments for a hub belong.
- `IDemandAllocationEngine` / `DemandAllocationEngine` and `IFlightCostService` / `FlightCostService`: who boards which flight, and what a leg costs. Pure; the daily simulation uses them, and an estimate must use the same ones rather than copy the maths.

## Simulation rules
- All simulation logic lives in Core (true, aside from the model-embedded logic noted above, which is still within Core).
- `GameState` drives ticks (`RegisterDailyTask`/`RegisterMonthlyTask`, `StartGameTimer` loop advancing ~1 in-game day per 250ms real time while unpaused).
- `GameTasks` executes the registered daily/monthly tasks (route execution, fuel price, area changes, is-active checks, route demand).
- `RouteDemand` and `GlobalModifiers` are largely pure calculators (demand/fuel/passenger math), though both hold mutable state (`RouteDemand._dailyDemand` array, `GlobalModifiers.CurrentFuelPrice`/`CurrentGlobalPassengers`) that's updated in place rather than being stateless functions — "pure" here means "no side effects outside their own state," not "referentially transparent."

## Scalability / code-quality notes worth knowing before extending
- `GameData` and `GameTasks` are already large, multi-responsibility classes (all JSON loading + task registration in one; all daily/monthly simulation steps in another). Don't add unrelated responsibilities to either — extract new simulation subsystems into new Core classes (with permission). Precedent: `RouteDemandScheduler` (`Core/Utilities`, added 2026-08-24) was extracted out of `GameTasks` specifically to own the January route-demand precompute/atomic-swap lifecycle - see [simulation.md](simulation.md) for detail. `GameLogger` (`Core/Utilities`) is a second, much smaller example - a dedicated always-on file logger split out rather than added as more static methods on an existing class.
- `_BaseModel` (`Core/Models`) and `_BaseViewModel` (`Core/Utilities`) are byte-for-byte duplicate `INotifyPropertyChanged` implementations in different namespaces, rather than one sharing the other. Known duplication, not yet consolidated.
- `INotifyPropertyChanged` coverage is inconsistent: `Airline`, `Price`, `UserData`, `Route`, `AircraftOrderLine` (via `_BaseModel`) and `GameState` all notify; `Airliner` and `Country` are similarly "live"/UI-bound entities but **do not** implement `INotifyPropertyChanged` at all — bindings to their properties won't auto-update if those properties change after construction.
- `RelayCommand`/`RelayCommand<T>.CanExecuteChanged` is declared but never raised (explicitly stripped per an in-code comment) — `CanExecute` re-evaluation depends on manual property-changed-driven rebinding, not automatic command requery. Keep this in mind before wiring a new command's enabled state.
- Two known incomplete/buggy areas in `SaveGameManager`: `CountryConverter.Read`/`AirportConverter.Read` both throw `NotImplementedException` and are excluded from the load converter set; `LoadGame`'s deserialized `airliners`/`routes` locals are discarded and never assigned — loading only "works" because `AirlinerConverter`/`RouteConverter` mutate `GameData.Instance` as a side effect inside `Read`. See [known_bugs.md](known_bugs.md) for the full, continuously-updated bug registry (not just from the original deep dive).

## Applying these rules going forward
- Prefer composition over inheritance, but reuse the existing shared bases (`_BaseModel`, `_BaseViewModel`, `_PeriodModel`) rather than reinventing them.
- Prefer services over static helpers for genuinely new subsystems; the existing singleton (`GameData.Instance`/`GameState.Instance`) + static-task-method (`GameTasks`) pattern is established and shouldn't be replaced piecemeal.
- New Core services should use interfaces where testability matters; existing models don't need retrofitted interfaces.
