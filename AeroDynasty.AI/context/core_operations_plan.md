---
title: Core operations - move game logic out of the App (hand-off plan)
scope: AeroDynasty.Core and the App project
status: IN PROGRESS (user asked to carry it out 2026-12-10). Phases 0 and 1 committed (build and test results not recorded here). Phases 2 to 4 not started; ask before phase 5.
---

## Why

Competitor airlines will be a separate module that can only use `AeroDynasty.Core` (see [competitors.md](competitors.md)). Today several actions and game rules exist only inside the App's view models. A competitor could not perform them, or would need its own copy of the rules, which would drift from the player's.

After this plan, the player's screens and the competitors go through the same Core code and play by the same rules.

## Before you start

- Read `CLAUDE.md`, everything in `AeroDynasty.AI/rules/`, and `context/overview.md`.
- Never compile. The user builds and tests after each phase.
- Old-style `.csproj`: register every added or removed file immediately.
- Line numbers are from commit `535ec80`. Find by method name if they moved.
- `rules/proposals.md`: being asked to carry out this plan covers the services named here. Anything beyond them needs a new question.
- Nothing the player sees should change, except the bugs listed under the phases.

## The problems

### A. Actions only the App can perform

| # | Action | Where it lives today | Why it is a problem |
|---|---|---|---|
| A1 | Open a route | `CreateRouteViewModel.Create` (:387) builds it, prices it and adds it to `GameData.Routes`. "One route per city pair" is checked only here (:374). | Core cannot open a route; another caller could create duplicates. |
| A2 | Close a route | `RouteViewModel.ConfirmDeleteRoute` (:739), copied in `GameTasks.CloseRoutesForClosedAirports` (:438) | Two copies already. |
| A3 | Assign an airliner | `RouteViewModel.AssignAirliner` (:805), `RoutePlannerViewModel.ConfirmAddAirliner` (:303). Core's `Route.AssignAirliner` (:380) accepts anything: null, another airline's aircraft, the same one twice. | The rules live in how the pick lists are filled, not in the action. |
| A4 | Remove round trips | `RoutePlannerViewModel.RemovePattern` (:688) edits `ScheduledFlights` directly | No Core operation to fly a route less often. |
| A5 | Set fares and cabins | `RoutePricesViewModel.Save` (:100), `CreateRouteViewModel.Create` (:395). "Price cannot be negative" is only in `CabinPriceRowViewModel` (:55). `Route.SetClassEnabled` (:205) silently ignores a locked cabin. | A caller can set a negative fare and gets no answer when refused. |
| A6 | Buy aircraft | `ManufacturerViewModel.OrderCart` (:110) plus `AircraftCartItem.BuyAircrafts` (:61), a private method behind an `ICommand` on a cart line. It stops silently and does not check the model is on sale. | Not callable, no result. |

### B. Rules and judgements worked out in the App

| # | Rule | Where | Why a competitor needs it |
|---|---|---|---|
| B1 | Can this aircraft fly this pair? Three versions: `Airliner.CanExecuteRoute` (:64, range only), `CreateRouteViewModel` (:249, inline), `Route.GetAirlinerProblem` (:293, range and runway) | Core and App | Must also work for a model not yet bought. Causes bug #56. |
| B2 | Longest runway of an airport | `AirportCardViewModel` (:47), `Route` (:299) | Duplicated. |
| B3 | Destination scouting: demand, distance, rivals, already served | `CreateRouteViewModel.RebuildDestinations` (:218) | This is how a competitor chooses where to fly. |
| B4 | How busy an aircraft is | `RoutePlannerViewModel.RebuildAirliners` (:239) | Finding idle aircraft. |
| B5 | Which aircraft can be added to a route | `RoutePlannerViewModel.EligibleAirliners` (:87), `AddAirlinerToRoutePopupViewModel` (:29) | Duplicated. |
| B6 | Route health: losing money, low load, seats above demand, no flights | `RouteRowViewModel` (:28, :179, :193) | The competitor's review step. |
| B7 | Seats against demand per cabin | `RoutePlannerViewModel.RefreshMarket` (:600), `RoutePricesViewModel` (:57), `RouteRowViewModel.UpdateHeavy` (:172) | Three copies of one loop. |
| B8 | An airline's combined route result | `FinanceViewModel.BuildTable` (:115), `RoutesViewModel.UpdateSummary` (:232), `AirlineRowViewModel.UpdateCounts` (:52) | "Can I afford to grow?" |
| B9 | Which airports can be a hub | `NewGameViewModel.RebuildHubAirports` (:343) | Handled by [hubs_plan.md](hubs_plan.md). |
| B10 | Research budget and technology state | `ResearchViewModel` (:110), `TechNodeViewModel.Recompute` (:79) | Low: competitors do not research. |
| B11 | New game throws away hub, difficulty, mode and name | `NewGameViewModel.CreateNewGame` (:447) | Hub: [hubs_plan.md](hubs_plan.md). Difficulty: [competitors.md](competitors.md). |

### C. Related gaps, NOT part of this plan

- There is no way to sell or dispose of an aircraft.
- Closing a route erases its history (known bug #51). Competitors closing routes will make this more visible.
- Flight demand, price competition and profit estimates: [route_economics_plan.md](route_economics_plan.md).

## Design

New folder `AeroDynasty.Core/Services/`. Stateless, instantiable classes behind interfaces (`rules/coding_style.md`). View models create them; the competitor module receives them.

Rules for every operation:

1. It takes the airline or route it acts for. Nothing in a service reads `UserData.Airline`.
2. A `Check...` method changes nothing and returns the problem as a sentence the player could read, or `null` (the shape of `Route.GetAirlinerProblem`). The action runs the check itself and returns an `OperationResult` (`Success`, `Reason`).
3. All or nothing: check everything before changing anything.
4. Money stays in `Price`.
5. Save loading keeps building objects directly (`RouteConverter`), so older or unusual saves still load.
6. UI thread only. Services change `ObservableCollection`s the screens are bound to. Daily tasks run on the UI thread; monthly tasks run in `Task.Run`.

```csharp
public interface IRouteService
{
    IReadOnlyList<Route> GetRoutes(Airline airline);
    RouteStatistics GetNetworkStatistics(Airline airline);

    string CheckCreate(Airline owner, Airport origin, Airport destination);   // active, different, pair not served
    OperationResult<Route> Create(Airline owner, Airport origin, Airport destination, IReadOnlyList<CabinFare> fares);
    void Close(Route route);

    string CheckAssign(Route route, Airliner airliner);                       // not null, owned, not already on it, can fly it
    OperationResult Assign(Route route, Airliner airliner);
    void Unassign(Route route, Airliner airliner);

    string CheckFares(Airline owner, IReadOnlyList<CabinFare> fares);         // offered => researched and price > 0
    OperationResult SetFares(Route route, IReadOnlyList<CabinFare> fares);

    // wraps Route.AddSchedules; the airliner must be assigned to the route
    IReadOnlyList<(DayOfWeek Day, string Reason)> AddRoundTrips(Route route, Airliner airliner, IEnumerable<DayOfWeek> days, TimeSpan departure);
    void RemoveRoundTrips(Route route, IEnumerable<RouteSchedule> roundTrips);
}

public interface IFleetService
{
    IReadOnlyList<AircraftModel> GetModelsOnSale();
    IReadOnlyList<Airliner> GetFleet(Airline airline);
    IReadOnlyList<Airliner> GetAssignable(Route route);
    double GetWeeklyUtilisation(Airliner airliner);                           // 0..1, across all routes

    string CheckPurchase(Airline buyer, IReadOnlyList<(AircraftModel Model, int Count)> order);
    OperationResult<IReadOnlyList<Airliner>> Purchase(Airline buyer, IReadOnlyList<(AircraftModel Model, int Count)> order);
}
```

`CabinFare` is a small class: cabin, price, offered. One class per file.

**Why the checks are separate from the actions:** a competitor's turn does several things at once (open a route, buy an aircraft, assign it, schedule it). It must be able to ask about all of them before doing the first, so it never ends up with a new aircraft and no route to fly.

## Phases

One or more commits per phase. Stop after each so the user can build and test.

### Phase 0 - two bugs competitors would make routine
- Bug #53 (cash race): collect each leg's balance in `GameTasks`, apply one total per airline after `await RunBatched`.
- Bug #55 (market share ignores a rival flying the pair the other way round): `Route.GetMarketShare` uses `RouteMarketAnalysis.GetCompetitorRoutes`. Delete the unused `RouteViewModel.Competitors`.
- **User checks:** cash still moves as before with 8 or more route directions flying in a day.

### Phase 1 - shared rules (B1, B2)
- `Airport.LongestRunwayLength`.
- Static `Route.GetAirlinerProblem(Airport origin, Airport destination, AircraftModel model)`; the instance method calls it.
- Delete `Airliner.CanExecuteRoute`; callers use `GetAirlinerProblem` (fixes bug #56).
- Add `OperationResult`.
- **User checks:** the planner no longer offers an aircraft that cannot use the runway.

### Phase 2 - routes (A1 to A5)
- `IRouteService` / `RouteService`; rewire the places in A1 to A5. `CloseRoutesForClosedAirports` calls `Close` and keeps its log line.
- Reject another airline's aircraft in `Route.EvaluateSchedules` (the add path only, not the loader).
- Delete the add-airliner popup, which nothing can open (no XAML binds `OpenAddAirlinerCommand`): its view model, view and code-behind, three entries in `AeroDynasty.csproj`, its template in `Views/ViewModelBindings.xaml`, and `OpenAddAirliner*` / `AssignAirliner` in `RouteViewModel`.
- **User checks:** create, reprice, assign, schedule, remove round trips and delete all behave as before; creating a pair you already fly is refused.

### Phase 3 - buying (A6)
- `IFleetService` / `FleetService`; `AircraftCartItem` becomes plain data (remove `BuyAircraftsCommand`).
- Bug #57: `Airline.SufficientCash` accepts an exact amount; the whole order succeeds or nothing is bought; on failure keep the cart and show the reason; re-check the order button when cash changes.
- **User checks:** order with plenty of cash, with exactly enough, and with too little.

### Phase 4 - questions the screens answer (B3 to B8)
- In the existing `RouteMarketAnalysis` (read only): `GetDestinations(airline, origin)` returning airport, distance, weekly demand, rivals, served; `GetCabinMarket(route, weeklyDemand)`; `GetRouteIssues(route, weeklyDemand)` returning flags, with the thresholds (low load 60, good load 75) as constants.
- View models keep only wording and colours.
- `GetDestinations` reads the whole demand table once per origin (over a million entries). Note this for the competitor module; do not add caching unless it is measured slow.
- **User checks:** routes overview, route page, create route and planner show the same numbers as before.

### Phase 5 - optional, ask first (B10)
- Clamp the research budget in Core; move technology state into `ResearchManager`.

## Done when

- A project referencing only Core can perform every action in table A.
- The App project no longer contains `GameData.Instance.Routes.Add` or `.Remove`, `GameData.Instance.Airliners.Add`, `ScheduledFlights.Remove`, `.AssignAirliner(` or `SubtractCash(`. `SetTicketPrice` / `SetClassEnabled` remain only on the throwaway preview route in `CreateRouteViewModel`.
- Bugs #53, #55, #56 and #57 are struck through in `known_bugs.md` with the date.
- `architecture.md` and `data_models.md` describe the services.
