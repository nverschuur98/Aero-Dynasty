---
title: Service levels and Maintenance screen - implementation plan
scope: AeroDynasty.Core (service levels, costs, demand, save), AeroDynasty (two Management pages, popups)
status: CLOSED 2026-12-10. Phases 0-6 built; the user confirmed all testing completed. Standard stays not deletable, as built. Anything further (see Out of scope, and D4) is new work.
---

# Service levels and Maintenance

## Instructions for the agent

1. Read `CLAUDE.md`, `AeroDynasty.AI/rules/`, `context/overview.md`, then `context/ui_components.md`, `context/workflow.md` and `context/simulation.md`.
2. Never compile. Register every new `.cs`/`.xaml` in its `.csproj` at once. One commit per phase.
3. **Stop after every phase marked "user tests"** and wait.
4. Money stays in `Price`. Log bugs in `known_bugs.md` as you find them.

## 1. The agreed screens

Design canvas: https://claude.ai/artifact/LVNNBLxxZpcrPuiRju75DD (artboards `Service v2`, `New level popup`, `Delete level popup`, `Maintenance`; the comment threads hold the user's feedback). Figures on it are examples.

**Management > Service**
- Buttons: `+ New level`, `Save` (edits are a draft until saved).
- One column per service level, name editable in the heading.
- Summary rows: Passenger appeal (stars, 1-5), Crew cost per passenger `≈ $x per flight hour`, Catering per passenger `≈ $x per flight`, Routes (count, `See routes` right-aligned). Figures are normal table size, not headline numbers.
- Cabin crew: dropdown None / Reduced / Standard / Extra.
- Catering: dropdown None / Basic / Full per cabin; a cabin not yet researched shows "Locked".
- `Delete` under each column.

**Popups** (`ModalService`)
- Routes of a level: route list with an inline level dropdown per row; a moved route stays listed until the popup closes.
- New level: Name and "Copy settings from" only.
- Delete level: confirmation, number of routes, "Move these routes to". `Standard` cannot be deleted (assumption told to the user, not yet answered).

**Management > Maintenance**
- Tabs: Fleet, `Checks · later`, `Contracts · later` (the later two are inert).
- Filters: All, Surcharged, Not assigned (with counts).
- Cards: Maintenance last month, Average fleet age, Not assigned aircraft.
- Table: Aircraft, Type, Age, Age surcharge, Out of production, Per block hour (maintenance only), Status (`Assigned flights` / `Not assigned`).

## 2. Data check

| Needed | Available? | Where / what to do |
|---|---|---|
| Typical cabin crew per type | Yes | `AircraftModel.CabinCrew`; 0 = cargo, stays 0 at every level |
| Crew and catering rates | Yes | `CostData.json` `CabinCrewHourly`, `CateringPerPassenger`, historical curves |
| Passengers per cabin per leg | Yes | `classResults` in `GameTasks.ProcessRouteGroup`; same in the estimator |
| One seam for flight inputs | Yes | `Services/FlightInputs.cs` (`BuildCostInput`, `BuildDemandOffer`), used by the simulation **and** `RouteEstimationService`. Pass the service level through here only |
| Star display | Yes | `Shared:StarRating` (draws in `LightAccentBrush`; the sketch's gold is not required) |
| Tabs, tables, popups, filters | Yes | `AppTabControlStyle`, `RecordTable` (fleet and route popup), `ModalService`, compact `MenuButton`s, `MetricCard` |
| Cabin unlocks | Yes | `Airline.UnlockedCabinClasses` |
| Service levels, route assignment | **No** | New model and save fields |
| Catering level price differences | **No** | New values in `CostData.json` (D2) |
| Service effect on demand, star formula | **No** | New (D1) |
| Age / out-of-production surcharge for the screen | Partly | Private methods in `FlightCostService` (`GetAgeFactor`, `GetProductionFactor`). Expose through the service; do not copy the formulas |
| Maintenance per block hour | Partly | Add a method on the same service so the screen and the simulation agree |
| Maintenance last month | Yes, with a gap | Sum `RouteSchedule.Statistics` previous month over the player's routes. Removed flights lose their history (bug #51) |
| Assigned or not | Yes | Any `ScheduledFlights` entry with that airliner |
| Flight hours / cycles for checks | **No** | Out of scope; see part 6 |

The level matrix has no existing component (`StatementTable` and `RecordTable` do not take dropdowns per cell). Build it as plain XAML (an `ItemsControl` of level columns beside a label column) inside the App view; no new WPF component without asking. With more than three or four levels the page must scroll sideways, as Finance does.

## 3. Decisions to ask the user

**Answered 2026-12-10:** D1 and D2 as recommended. **D3 differs from the recommendation:** the `hot_meal_service` reputation bonus applies only on routes with catering Basic or Full (do this in phase 3). Bug #39 no longer happens. **D4 answered 2026-12-10: no.** Assigning a service level from the route page or create route is kept for later.

**D1. How service affects passengers (before phase 3).** Important: `DemandAllocationEngine` gives an airline that is alone on a city pair the same passengers whatever its reputation score. A score factor alone would make "no crew, no catering" free money on every monopoly route.
Recommendation, per cabin: `stars = 3.0 + crew (None -1.0, Reduced -0.5, Standard 0, Extra +0.5) + catering (None -0.5, Basic 0, Full +1.0)`, clamped 1-5. `factor = 1 + 0.1 x (stars - 3)`. Multiply the pull score by it, and below 3 stars also multiply the cabin's `DemandMultiplier` by it. Standard = exactly today's behaviour. The column shows the cabins' average weighted by `_classDemandShare`.

**D2. Catering cost per level (before phase 3).** Recommendation: factor on `CateringPerPassenger` of None 0, Basic 1.0, Full 2.4, same in every cabin, stored in `CostData.json`. New field, so show the values first.

**D3. Research bonus (before phase 3).** `hot_meal_service` gives a permanent reputation bonus even with catering None. Recommendation: leave it for v1 and note it.

**D4. Assigning from the route page / create route (before phase 5).** Asked on the sketch, not answered. Recommendation: not in v1; the popup is enough and new routes start on Standard.

## 4. Bugs to look at first

| Bug | Blocks? | Action |
|---|---|---|
| #39 no active airports after New Game | **Would block testing** if still present | Ask the user in phase 0; fix first if it still happens |
| #37 data race on research set inside parallel route groups | No | Do not repeat the pattern: levels are immutable and swapped whole on Save, so the parallel groups never see a half-edited one. Its cheap fix may go in phase 3, which touches the same lines |
| #51 removed flights erase history | No | Maintenance "last month" can be low after rescheduling. Say so in a tooltip; the fix is its own task |
| #49 Finance label column | No | Likely moot after `StatementTable`; ignore |
| #59/#60 month and inflation | Fixed | - |

Nothing else open touches these screens.

## 5. Design

```
Enums/ServiceEnums.cs        CabinCrewLevel { Reduced.. }, CateringLevel
Models/AirlineModels/ServiceLevel.cs   Id, Name, Crew, Catering per CabinClass (immutable)
Services/IServiceLevelService + ServiceLevelService
    Create(airline, name, copyFrom), Save, Delete(level, moveTo), Assign(route, level),
    GetCrew(level, model), GetAppeal(level, cabin)
Airline.ServiceLevels        always holds Standard (first, not deletable)
Route.ServiceLevel           defaults to the owner's Standard
```

- Crew: None = 0, Reduced = `max(0, typical - 1)`, Standard = typical, Extra = typical + 1; typical 0 stays 0.
- `FlightCostInput` takes the crew count and the catering-weighted passengers (sum over cabins of passengers x level factor). Handling still uses real passengers.
- Estimates on screen: crew per passenger per flight hour = average over the player's fleet of `crew x rate / seats`; catering = rate x factor, weighted by demand share. A fleet of none shows a dash.
- Save: `"ServiceLevels"` on each airline and `"ServiceLevel": id` on each route, both read with `TryGetProperty`, so old saves load on Standard. Names are unique per airline; routes reference the id so renaming is safe.
- Competitor airlines stay on Standard.
- App: `ServiceViewModel`/`ServiceView`, `MaintenanceViewModel`/`MaintenanceView`, three popup view models under `ViewModels/Management/Popup`; nav entries in `ManagementViewModel`/`ManagementView`; `DataTemplate`s in `ViewModelBindings.xaml`. Card layout: Title, one separator, buttons or tabs, content.

New service, model and save fields are proposal-gated: the user's request to implement this plan covers their shape; D1 and D2 values still need a yes.

## 6. Phases

| Phase | Work | User tests |
|---|---|---|
| 0 | Ask about #39 and D1-D3 | - |
| 1 | **Maintenance page**: expose surcharge and per-block-hour methods, view model, view, nav. Read only, no save changes | Yes: figures against a known old and new aircraft; filters |
| 2 | Service levels model, service, save/load, Standard seeded | Yes: old save loads; new level survives save and load |
| 3 | Costs and demand use the level (`FlightInputs`, `FlightCostInput`, `FlightCostService`, `CostData.json`) | Yes: Standard gives the same figures as before; None lowers cost and passengers, also on a route without competitors |
| 4 | Service page: matrix, Save, estimates, stars | Yes |
| 5 | The three popups | Yes: move, create, delete with routes |
| 6 | Finalize: update `data_models.md`, `simulation.md`, `workflow.md`, `ui_components.md`, this file's status, `overview.md`; mark bugs | - |

## Changes after the phase 5 test (2026-12-10)

- Combo boxes showed class names (known_bugs #69).
- Cabin crew None forces catering None in every cabin, in Core and on the page (#70).
- Routes popup shows airport names; a click opens the route, asking first if the page has unsaved edits.
- Delete buttons are red (`MenuButton.IsDestructive`); Save and Create are primary.

## Out of scope

A/B/C/D checks, maintenance contracts, per-airliner flight hours and cycles (they cannot be reconstructed for the past, so start recording them as soon as checks are designed), idle storage cost and the difficulty setting (phases 9 and 10 of [flight_costs_plan.md](flight_costs_plan.md)), competitor service choices.
