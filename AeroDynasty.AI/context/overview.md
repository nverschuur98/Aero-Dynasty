---
title: Overview
scope: AeroDynasty (all projects)
verified: 2026-08-22 (full deep-dive of Core, WPF, and App projects); index table + tiered-loading pointers updated 2026-08-28
---

# AeroDynasty — Overview

AeroDynasty is a WPF/.NET Framework MVVM airline-management/tycoon game, split across three projects (see [architecture.md](architecture.md) for boundary rules):

- **AeroDynasty.Core** — game logic, data models, JSON asset loading, the simulation loop, save/load.
- **AeroDynasty.WPF** — reusable UI components (form inputs, popups, map, menu buttons, page wrappers, route-schedule grid) and the shared visual design system (colors, icons, styles). See [ui_components.md](ui_components.md).
- **AeroDynasty** (App) — Views, ViewModels, navigation, user workflows. See [workflow.md](workflow.md).

## Core systems (see [simulation.md](simulation.md) for detail)
- **GameData** (`AeroDynasty.Core/Utilities/GameData.cs`) — singleton; loads all JSON assets into `ObservableCollection`s and registers the daily/monthly simulation tasks.
- **GameState** (`AeroDynasty.Core/Utilities/GameState.cs`) — singleton; owns the in-game clock (`CurrentDate`), pause + 1x/2x/4x/8x speed, and the daily/monthly task registries. Advances one in-game day every `1000/GameSpeed` ms of real time while unpaused (1000/500/250/125ms).
- **GameTasks** (`AeroDynasty.Core/Utilities/GameTasks.cs`) — the simulation loop: route execution (fills demand, computes revenue/cost, updates airline cash), fuel price drift, area/country change application, monthly route-demand recalculation, and monthly world-inflation compounding.
- **RouteDemand** (`AeroDynasty.Core/Models/RouteModels/RouteDemand.cs`) — computes passenger demand between airport pairs from distance/size/type weights and distributes it across days of the week.
- **GlobalModifiers** (`AeroDynasty.Core/Models/Core/GlobalModifiers.cs`) — year-keyed fuel price / global passenger maps with smoothed random-walk updates, plus a compounding `InflationIndex`.
- **SaveGameManager** (`AeroDynasty.Core/Utilities/SaveGameManager.cs`) — new game setup and JSON save/load via custom `JsonConverter<T>`s.
- **ResearchManager** (`AeroDynasty.Core/Utilities/ResearchManager.cs`) — the Technology/Research subsystem: monthly research-point accrual + budget charge, unlock/effect application, the outdated-tech reputation drag. See [technology.md](technology.md).

## JSON assets (`AeroDynasty.Core/Assets/`)
`AirlineData.json`, `AirportData.json`, `AreaChangeData.json`, `AreaData.json`, `CostData.json`, `CountryData.json`, `GlobalData.json`, `InflationData.json`, `ManufacturerData.json`, `TechnologyData.json` — all parsed by hand in `GameData` using `System.Text.Json`'s `JsonDocument`/`JsonElement` (no attribute-based DTOs). See [data_models.md](data_models.md). (`InflationData.json` was dormant until the tech system's inflation feature wired it in 2026-08-29.)

## Navigation & UI architecture (see [workflow.md](workflow.md))
Single-window, ViewModel-first navigation via implicit `DataTemplate` selection (`AeroDynasty/Views/ViewModelBindings.xaml` maps each ViewModel type to its View). No `Frame`/`Page` navigation. Each feature section has a two-tier "shell → nested page" ViewModel structure, plus a third popup tier for modal workflows (all wired through C# events, never parent back-references).

## Design philosophy (intended)
- Strict MVVM; strict Core/WPF/App separation; data-driven simulation; reuse before creation.
- **Reality check (found during the deep dive):** the intended "Models are simple POCOs, no business logic" rule is **not** consistently followed today — see the "Known deviations from intended architecture" section in [architecture.md](architecture.md) and the per-class notes in [data_models.md](data_models.md). Treat these as existing, load-bearing behavior to preserve, not as guaranteed contracts — don't assume a model is side-effect-free without checking.

## Where to look for what
Per [rules/token_optimization.md](../rules/token_optimization.md): the `rules/` rows below should already be in context (tier 0, read every session). The `context/*.md` rows are load-on-demand (tier 1) — read only the specific file a task actually touches, not the whole list.

| Question | File | Tier |
|---|---|---|
| Project boundaries, dependency rules, MVVM enforcement | [architecture.md](architecture.md) | 1 |
| Every model class, its fields, and its real behavior | [data_models.md](data_models.md) | 1 |
| **Every known bug across the whole app — open and fixed, with root causes** | [known_bugs.md](known_bugs.md) | 1 |
| GameState/GameTasks/RouteDemand/GlobalModifiers mechanics | [simulation.md](simulation.md) | 1 |
| App startup, New/Load/Save Game, the sim clock — current, verified | [game_lifecycle.md](game_lifecycle.md) | 1 |
| Game lifecycle redesign — main menu, no new-game-while-running, off-thread setup/sim (**proposal**) | [game_lifecycle_plan.md](game_lifecycle_plan.md) | 1 |
| Route planner / route page / price popup redesign — data audit, decisions, component plan (**proposal**) | [route_planner_plan.md](route_planner_plan.md) | 1 |
| Create route + Routes overview redesign — data audit, decisions, component plan (**proposal**) | [route_screens_plan.md](route_screens_plan.md) | 1 |
| Competitor airlines (AI) — what the user wants, proposed shape, cooldown, open points (**discussion**) | [competitors.md](competitors.md) | 1 |
| Core services plan: game logic moved out of the App (done) | [core_operations_plan.md](core_operations_plan.md) | 1 |
| Price competition between airlines + route profit estimate for competitors (built; as-built: simulation.md) | [route_economics_plan.md](route_economics_plan.md) | 1 |
| Itemised flight costs, idle-aircraft storage, operating-expenses difficulty (**proposal**, ask its decisions first) | [flight_costs_plan.md](flight_costs_plan.md) | 1 |
| Flight cost data: MTOW, crew, production end, historical cost trends and curve values, with sources (**research**) | [flight_costs_data_research.md](flight_costs_data_research.md) | 1 |
| Service levels and Maintenance screen: sketch, decisions, phases (**closed** 2026-12-10, built and tested; as-built: data_models.md, simulation.md, workflow.md) | [service_maintenance_plan.md](service_maintenance_plan.md) | 1 |
| Airline hubs: plan, built 2026-12-10 (as-built: data_models.md, game_lifecycle.md) | [hubs_plan.md](hubs_plan.md) | 1 |
| Airliner buying pages: manufacturer, cabin configurator, basket, fleet (**proposal**, ask its approvals first) | [airliner_pages_plan.md](airliner_pages_plan.md) | 1 |
| Used airliner market: design numbers, page, test list (built 2026-12-10, untested; as-built: data_models.md, simulation.md, workflow.md) | [used_market_plan.md](used_market_plan.md) | 1 |
| Every reusable AeroDynasty.WPF component + the color/icon/style system | [ui_components.md](ui_components.md) | 1 |
| Navigation mechanism, ViewModel hierarchy, per-screen behavior | [workflow.md](workflow.md) | 1 |
| Technology/Research system — as-built (v1 shipped 2026-08-29) + design backlog | [technology.md](technology.md) | 1 |
| Coding conventions | [rules/coding_style.md](../rules/coding_style.md) | 0 |
| Reuse-before-create rules | [rules/component_reuse.md](../rules/component_reuse.md) | 0 |
| What requires asking permission before implementing | [rules/proposals.md](../rules/proposals.md) | 0 |
| **When/how to log a bug — read this the moment you find one** | [rules/bug_tracking.md](../rules/bug_tracking.md) | 0 |
| How to approach a new feature/bug-fix/docs/refactor request | [rules/request_handling.md](../rules/request_handling.md) | 0 |
| The tiered loading policy itself | [rules/token_optimization.md](../rules/token_optimization.md) | 0 |
