---
title: Competitor airlines - design notes
scope: A future AeroDynasty.Competitors module
status: DISCUSSION, started 2026-12-10. Nothing here is approved to build.
---

## What the user has asked for

- Cleanly separated from the game, so it can be switched off without touching game code.
- Several profiles as JSON files in the asset folders: generic ones that fit any airline, and specific ones (KLM, Pan Am) that behave more like the real airline.
- Competitors act only through Core.
- A **cooldown** between decisions, shorter meaning more aggressive: Easy every 4 weeks, Normal every 2 weeks, Hard every week.
- One turn can do several things at once, such as opening a route and assigning an airliner.
- Price and reputation both count when passengers choose.

## Proposed shape (Claude's recommendation, not yet confirmed)

- Its own project, `AeroDynasty.Competitors` (`AeroDynasty.AI` is the docs folder). The App references it, it references Core, Core never references it.
- Core offers three neutral hooks: day finished, game saved, game loaded.
  - "Day finished" is raised after `await Task.WhenAll` in `GameState.StartGameTimer`. A competitor must **not** be one more daily task: daily tasks run alongside each other, and flight processing can be on worker threads.
- Its own state (profile per airline, next turn date) in a file beside the save.
- It catches its own errors; the game loop only catches cancellation.
- Every action is logged with the reason for it.

Profiles hold preferences and limits, never logic:

```json
{
  "Id": "klm",
  "Extends": "generic-flag-carrier",
  "Airlines": ["KLM Royal Dutch Airlines"],
  "Hubs": ["EHAM"],
  "Network": { "LongHaulShare": 0.6 },
  "Risk":    { "CashReserveMonths": 6, "CloseAfterLossMonths": 12 },
  "Eras":    [ { "From": 1960, "Network": { "LongHaulShare": 0.5 } } ]
}
```

## Turns and cooldown

- Each competitor has a saved "next turn" date, so loading a game does not reset it.
- Interval by difficulty: 28, 14 or 7 days.
- First turns are spread over the first interval, so they do not all act on one day.
- A turn: look at its routes, adjust (fares, frequency, closing), then at most one expansion: buy an aircraft if needed, open the route, assign, schedule, set fares.
- An expansion is checked in full before the first step, so a competitor never ends up with an aircraft and nowhere to fly it.

Open:
1. May a profile also scale the interval (a pushy airline acting every 10 days on Normal)?
2. Do urgent events (a route closed by an airport shutting, cash running out) skip the cooldown?
3. One expansion per turn at every difficulty, or more on Hard?

## Choosing routes

The estimator exists. `RouteMarketAnalysis.GetDestinations` gives the candidates and `GetPairDemandsFrom` their demand (one read of the demand table each), then `IRouteEstimationService.EstimateNewRoute` per destination and aircraft model, after `Route.GetAirlinerProblem` rules out what cannot fly. It does not subtract the price of the aircraft, and it is exact: any misjudging on easy difficulty is the module's to add.

## Difficulty

The wizard collects a preset and a "Competitor airlines" slider and drops both (`NewGameViewModel.CreateNewGame`). They need to become a saved game setting. The presets set the slider to 0.30 (Relaxed), 0.50 (Standard) and 0.75 (Hard); a custom value can take the nearest of the three.

## Assumed until the user says otherwise

- "Off" means they stop deciding; routes they already have keep flying.
- They start with no aircraft or routes, like the player.
- Same rules and prices as the player; difficulty changes how often they decide, and perhaps how well.

## Needed first

| Plan | Why |
|---|---|
| [core_operations_plan.md](core_operations_plan.md) | Competitors can only act through Core. |
| [route_economics_plan.md](route_economics_plan.md) | Price competition, and an estimate to choose routes with. **Both built** (2026-12-10): the estimate is `IRouteEstimationService` in `Core/Services`, see [simulation.md](simulation.md), "Route estimate". |
| [hubs_plan.md](hubs_plan.md) | Somewhere to grow from. |

## Gaps to decide later

- Aircraft cannot be sold, so a competitor closing a route keeps the aircraft.
- Closing a route erases its history (known bug #51).
- Research works for any airline in Core (`ResearchManager`); the module still has to choose a budget and what to unlock. Not researching costs reputation (outdated-tech drag).
- A competitor must be an airline listed in `AirlineData.json`, because saves match airlines by name.

## Build order, once the three plans are done

1. The module, hooks, on/off switch and one generic profile that only expands.
2. Reviewing: repricing, changing frequency, closing.
3. KLM and Pan Am profiles, and the wizard's difficulty settings.
