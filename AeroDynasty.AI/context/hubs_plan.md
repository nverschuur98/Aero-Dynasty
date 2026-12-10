---
title: Hubs - give airlines a hub (hand-off plan)
scope: AeroDynasty.Core (model, new game, save/load) and small App changes
status: PROPOSAL, written 2026-12-10 for hand-off to an agent. Nothing is built. It changes a model and the save format, so carry it out only when the user asks.
---

## Why

The new-game wizard makes the player pick a hub (`Step4Valid`) and then throws it away: `NewGameViewModel.CreateNewGame` (:447) passes only airline and year to `SaveGameManager.NewGame`. No airline has a hub. Competitors need one to grow from.

## Scope

- Now: one hub, the one the user selects in the wizard. No effect on demand, cost or reputation.
- Later (design for it, do not build it): several hubs, with requirements and payments before a hub can be opened.

## Before you start

- Read `CLAUDE.md`, `AeroDynasty.AI/rules/`, `context/overview.md`.
- Never compile. Register new files in the `.csproj` immediately.
- Line numbers are from commit `535ec80`.
- `OperationResult` comes from [core_operations_plan.md](core_operations_plan.md) phase 1. If this work goes first, create it as described there.

## Design

A list from the start, so a second hub later needs no new model or save format.

```csharp
// Models/AirlineModels/AirlineHub.cs
public class AirlineHub
{
    public Airport Airport { get; }
    public DateTime Since { get; }
}

// Airline
public ObservableCollection<AirlineHub> Hubs { get; }        // first entry = home hub
public AirlineHub HomeHub => Hubs.FirstOrDefault();

// Services/IHubService.cs
public interface IHubService
{
    IReadOnlyList<Airport> GetCandidates(Country homeNation, DateTime date, bool homeNationOnly);
    string CheckEstablish(Airline airline, Airport airport);   // today: airport is open, not already this airline's hub
    OperationResult Establish(Airline airline, Airport airport, DateTime since);
}
```

`CheckEstablish` and `Establish` are the only places a hub is granted, so requirements and payments slot in there later. Competitors use the same two calls.

## Steps

One commit each; the user builds in between.

### 1. Model and service (no visible change)
- Add the model and `HubService`.
- Move the candidate rule out of `NewGameViewModel.RebuildHubAirports` (:343) into `GetCandidates`. Keep its two subtleties: judge "open" by `StartDate`/`EndDate` on 1 January of the start year (not `IsActive`, the clock is not there yet), and use `AreaChangeManager.GetAreasOfNationOn` for the home nation (known bug #40).
- **User checks:** step 4 of the wizard lists the same airports.

### 2. Keep the hub
- `SaveGameManager.NewGame(airline, year, hub)`.
- `SetupGameData` reloads all airports, so the wizard's `Airport` object is stale. Find the new one by ICAO **and** period (ICAO codes are not unique, e.g. `EGLL`, `EDDF`), and establish it after `InitializeNewGameModifiers`, when airports know whether they are open.
- Save: `AirlineConverter.Write` adds `"Hubs": [ { "ICAO": "EHAM", "Since": "1946-01-01" } ]`.
- Load: airlines are read before airport activity is known, so read `Hubs` in `LoadGame` **after** `GameLoadedTasks`, resolving ICAO the way routes do (`ResolveAirportByICAO`, made shared).
- Older saves have no `Hubs`: give the player the airport most of their routes touch; with no routes, no hub.
- **User checks:** new game, save, load: the hub survives. An older save still loads.

### 3. Hub airport closes
- Next to `CloseRoutesForClosedAirports` in `GameTasks.CheckAirportActivations`: if another entry with the same ICAO is open that day (a relocation), move the hub there; otherwise remove it and log it.
- Routes to the old entry are still closed, as today. Whether routes should follow a relocation is a separate question for the user.

### 4. Show it (existing components only)
- Create route preselects the home hub as the From airport.
- Ask the user whether they also want it on the airport page ("Your hub") and as a column in the airlines table.

## Not in this plan

- Hubs for other airlines: the competitor module sets them from its profiles ([competitors.md](competitors.md)). `AirlineData.json` does not change.
- Requirements, payments, closing a hub by choice, a hub screen, any effect of a hub on play.

## Done when

- The wizard's hub is in the game, in the save and used by create route.
- `data_models.md` and `game_lifecycle.md` describe it.
