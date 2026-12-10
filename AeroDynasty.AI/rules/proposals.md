---
title: Proposal / Permission Rules
scope: AeroDynasty (all projects)
---

# Proposals — Ask Before Implementing

Claude must always ask permission before implementing, not just before finishing, any of the following. Propose the approach, name the files/classes affected, and wait for explicit go-ahead.

## New Systems
- New simulation subsystems (anything that would register a new daily/monthly task in `GameState`/`GameTasks`, or a new class alongside `RouteDemand`/`GlobalModifiers`).
- New infrastructure subsystems (e.g. a new persistence mechanism alongside `SaveGameManager`).
- New services, managers, or engines of any kind.

## JSON Schema Changes
- Adding, removing, or renaming fields in any `AeroDynasty.Core/Assets/*.json` file.
- Restructuring an existing schema (e.g. changing `Period`/`Coordinates`/`Runways` shape on `AirportData.json`).
- New model fields may be *proposed* freely, but must not be implemented (model property + loader change + JSON edit) until approved.

## Simulation Behavior Changes
- Fuel price logic (`GlobalModifiers.UpdateFuelPrice`).
- Passenger drift logic (`GlobalModifiers.UpdateGlobalPassengers`).
- Route demand logic (`RouteDemand` — base factor weights, distance scaling, daily distribution tables).
- Financial/route-execution logic (`GameTasks.CalculateRouteExecutions` — ticket revenue, fuel cost, airliner cost formulas).

## UI Components
- New reusable AeroDynasty.WPF components.
- New complex Views/ViewModels (a new top-level screen or a new popup workflow).

## Not gated (may proceed without asking)
- Bug fixes that don't change simulation formulas or schemas (e.g. null checks, off-by-one fixes, exception handling).
- Refactors confined to a single existing file/class that don't cross the Core/WPF/App boundary — though large refactors still require permission per [workflow.md](../context/workflow.md).
- Documentation updates to this `AeroDynasty.AI/` folder.
