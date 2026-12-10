---
title: Create Route and Routes Overview Redesign — Plan
scope: AeroDynasty (App + WPF + a little Core) — proposal, not yet implemented
verified: 2026-12-09 against source (EditRouteViewModel/View, Routes.RoutesViewModel/View, root RoutesViewModel, MapView, Airport, RouteMarketAnalysis, Route). Forward-looking otherwise.
---

# Create Route and Routes Overview Redesign — Plan

**Status: proposal, awaiting sign-off. Nothing in this file has been built.** Follows the route planner / route page / price
popup work ([route_planner_plan.md](route_planner_plan.md), built, not yet run). Gated per [rules/proposals.md](../rules/proposals.md):
new reusable WPF components, a MapView extension, two new/replaced screens, new Core read helpers.

Sketches: boards 4 and 5 of https://claude.ai/artifact/DdWraVrPzk4XxsYEgRe1xg

## Decisions (answered 2026-12-09) and progress

**D1** yes, replace `EditRoute*` with `CreateRoute*`. **D2** show every available (researched) cabin, preset to the market price. **D3** yes, derive "airports you already fly from". **D4** attention rules confirmed (no round trips, losing money, load under 60%, seats above 150% of demand). **D5 changed:** the map keeps ONE colour (the airline colour, not built yet); only the route being created is drawn dashed (`MapView.PreviewRoute`) - no per-route colours. **D6** yes (12-month margin is a sort option, lifetime figures dropped). **D7** yes. **D8** yes, and filling percentage is sortable overall AND per cabin. **D9** yes. **D10** block creating a route that already exists.

Built (not compile-checked or run): Core helpers (`Route.GetAirlinerProblem`, `RouteMarketAnalysis` per-origin/batch/rival/served helpers, `RouteStatistics.EstimateBalanceLast30Days/GetCompletedMonthlyBalances`, `RouteStatisticsPeriod.GetFillingPercentage(cabin)`); WPF `Pill`, `Sparkline`, `NoticeSeverity.Critical`, `MapView.PreviewRoute`; App `RoutesView`/`RoutesViewModel` + `RouteRowViewModel`, `CreateRouteView`/`CreateRouteViewModel`, shared `CabinPriceCardView` (also used by the price popup); `EditRoute*` deleted; known bugs #47/#48 fixed. The sketches (boards 4 and 5) still show coloured map lines; the build keeps one colour.

## 0. Scope

1. **Create route** (replaces `Routes/EditRouteView(Model)`, the create-only page of four cascading dropdowns + a price + a distance label).
   One page, no steps: From and To cards, a destination list ranked by demand, a map, a route preview, and a footer with
   *Create route* and *Create route and plan round trips*.
2. **Routes overview** (replaces the body of `Routes/RoutesView(Model)`: a map above a 12-column table). A summary strip,
   a map coloured by how each route is doing, filter chips and sort, and one row per route with a load bar, 30-day balance,
   a 12-month balance chart and a warning tag.

## 1. Data audit

**Available** = bind today. **Derivable** = new read-only helper, no new data. **Missing** = needs a decision.

### Create route

| Design element | Source | Status |
|---|---|---|
| From / To airport pick, type-to-filter | `Airport.GetAirports()` (active airports) + existing `ComboInput` (type-to-filter, virtualised) | Available |
| Airport card: name, town, country, size, type, longest runway | `Airport.Name/Town/Country/PassengerSize/Type/Runways[].Length` | Available |
| "You already fly from here" quick picks | the airline's own routes, grouped by airport | Derivable. **There is no hub in the data** (`UserData` holds only the airline; the New Game wizard never saved its hub), so this is "airports you already fly from", not "your hub" — **D3** |
| Destination ranking by weekly demand | `RouteDemand` per ordered pair, 7 daily values; both directions summed | Derivable: one new single-pass helper (`GetWeeklyDemandFrom(origin)`); see the performance risk in section 6 |
| Distance | `GeoUtilities.CalculateDistance` | Available |
| Rivals per destination | other airlines' routes on the pair, either direction | Derivable (one pass over `GameData.Routes`, grouped by unordered pair) |
| "Fleet fit" and per-airliner flight time | owner's `Airliner`s, `AircraftModel.maxRange/minRunwayLength/CruisingSpeed`, `RouteSchedule.GetFlightDuration` | Derivable. `Airliner.CanExecuteRoute` checks **range only** (the runway part is a TODO in its own comment); the real runway/range check is private inside `Route.EnsureAirlinerRequirementsMet` → new public `Route.GetAirlinerProblem(airliner)` that returns the reason, with `EnsureAirlinerRequirementsMet` reusing it (one implementation) |
| Demand / rival seats / rival prices / market rate for the chosen pair | `RouteMarketAnalysis` + `Route.GetTargetTicketPrice`, all keyed on a `Route` | Derivable, using a **throwaway `Route`** that is never added to `GameData.Routes` (its constructor only reads `GameState`/the owner's unlocked cabins). **D9** |
| Starting price | `Route` ctor takes the Economy price; other cabins seed from their market rate and start switched off | Available. **Today the page defaults it to $0 (known bug #47)**; the redesign defaults to the market rate |
| Already-flying check | `GameData.Routes`, either direction | Derivable (also fixes known bug #48) |
| Map: candidates, click to choose, preview arc | `MapView.Airports` + `AirportClickCommand` exist (the New Game wizard uses them); a preview line for a pair that is not a route yet does not | **MapView extension** (a `PreviewRoute` property) |
| After create: open the route and its planner | root `RoutesViewModel.NavigateRoute` + `RouteViewModel.OpenScheduleCommand` | Available (wire an event up) |
| Projected income/profit for a new route | no estimator | **Missing** — deliberately not shown (parked item in `known_bugs.md`) |

### Routes overview

| Design element | Source | Status |
|---|---|---|
| Routes list, search | `GameData.Routes` owned by the user + the existing filter | Available |
| Round trips / distance | `ScheduledFlights.Count`, `Route.Distance` | Available |
| Load (rolling) | `Route.RouteStatistics.RecentMonths.FillingPercentage` | Available (`RecentMonths` exists since the rolling-window change) |
| Balance, last 30 days | the estimate currently inline in `RouteViewModel.BuildHeadlineCards` | Derivable: move that maths into one Core helper (`RouteStatistics.EstimateBalanceLast30Days`) so both screens use the same one |
| Market share | `Route.GetMarketShare(s => s.RecentMonths)` | Available (heavier: competitors' statistics) |
| 12-month balance chart | `RouteStatistics.Months` | Derivable: **completed** months only (`MonthlyBalanceTrend` includes the half-finished current month, so it isn't reused as is) |
| Warning tags: no round trips / losing money / seats above demand | schedules, balance, `RouteMarketAnalysis.GetSupplyLevel` | Derivable. Supply needs the route's weekly demand → a batch helper (one `RouteDemands` pass for all routes, like `GameTasks` does with its `neededKeys`) |
| Network totals | sums over the user's routes | Derivable |
| Map coloured per route | `MapView` draws every line the same | **MapView extension** (`RouteBrushes`: route to brush; default unchanged) |
| Old columns: lifetime balance, lifetime passengers, 12-month margin, 12-month filling % | `RouteStatistics.Lifetime*`, `Last12Months.Margin`, `Average12MonthFillingPercentage` | Available, but the sketch drops them. **D6** |

## 2. Decisions needed before build

1. **D1 Replace `EditRoute*` with `CreateRoute*`.** The old classes are misnamed (they only create). *Recommend: new `CreateRouteViewModel`/`CreateRouteView`, delete the old ones, update the root shell and bindings.*
2. **D2 Create-route prices.** Show Economy only (the only cabin a new route starts with); other cabins stay in Adjust prices. *Recommend yes; the starting price defaults to the market rate.*
3. **D3 No hub in the data.** Use "airports you already fly from" (derived), or add a real hub to `UserData`/the New Game wizard/saves (a schema change, bigger). *Recommend derive for now.*
4. **D4 Attention rules** for the "Needs attention" chip and tags: no round trips; losing money (30-day balance below zero); load below 60%; seats across all airlines above 150% of demand in any cabin (the same rule as the planner). Confirm or change.
5. **D5 Map line colours:** green for load 75% and up, gold for 60-74% or no round trips, coral for under 60% or losing money. Confirm.
6. **D6 Old table columns.** Drop lifetime balance/passengers and 12-month margin/filling, or keep them as extra sort options and row tooltips. *Recommend: 12-month margin as a sort option, the rest dropped (the route page already has the monthly tables).*
7. **D7 Refresh cadence.** Daily for the cheap, own-statistics figures (load, 30-day balance, round trips, summary strip); weekly (and on open and after any popup) for competitor- and demand-dependent ones (market share, supply warnings, the sparkline). Same split as the route page. *Recommend yes.*
8. **D8 Default sort:** balance last 30 days, best first. Other options: load, distance, round trips, 12-month margin, name.
9. **D9 Throwaway `Route` for the preview** (vs. new static pricing/competitor helpers that take two airports). *Recommend throwaway: no duplicated pricing maths.*
10. **D10 Duplicate and invalid pairs.** Hide pairs you already fly from the list (filter chip lets you show them, greyed), and block Create with the reason. *Recommend yes.*

## 3. Core changes (read-only helpers; no simulation formula changes)

- `Route.GetAirlinerProblem(Airliner)` — public, returns the reason (runway at which airport, or range) or null; `EnsureAirlinerRequirementsMet` calls it.
- `RouteMarketAnalysis`: `GetWeeklyDemandFrom(Airport origin)` (dictionary by other airport, both directions, one pass over `RouteDemands`); `GetWeeklyTotalDemand(IEnumerable<Route>)` (batch, one pass); `GetRivalsByPair()` (dictionary for the "rivals" column).
- `RouteStatistics.EstimateBalanceLast30Days()` — the maths now inline in `RouteViewModel`, moved so the route page and the overview agree; `RouteViewModel` switches to it.
- `RouteStatistics`: a completed-months projection for the sparkline (or computed in the view model; decide while building).

## 4. Reuse check, and the new components

Checked `ui_components.md` and the Routes views. Reused as is: `Wrapper`/`WrapperTitle`, `MetricCard` (summary strip), `ComboInput` (airport pickers, sort), `MenuButton` with `IsCompact`/`IsActive` (filter chips and route-list actions), `PriceInput` (starting price), `SegmentedBar` (the load bar in each row: two segments), `NoticeBar` (runway / "no airliner can fly this" messages), `PopupFooter` (the create page's footer; the name says popup, the control is generic), `MapView`, `ListView`+`GridViewHelper` (the ranking list).

**New `AeroDynasty.WPF` components** (2 or more consumers each):

| Component | What it does | Used by |
|---|---|---|
| `Sparkline` | tiny axis-less line chart of a list of numbers, stroke colour by trend | overview rows; later airliner/airport lists |
| `Pill` | small coloured label with `NoticeSeverity` (Info/Warning, plus a new Critical value) | overview warning tags, create-route airport size/type/range tags; later anywhere a status tag is wanted |

**Extended:** `MapView` gets `RouteBrushes` (route to brush; unset = today's look) and `PreviewRoute` (a dashed accent line for a pair that is not a route yet, framing both airports). `NoticeSeverity` gains `Critical` (NoticeBar styles it too).

**App:** `CreateRouteView(Model)` + `DestinationRowViewModel` (+ a small airliner-fit row); `RoutesView` rebuilt on a reworked `Routes.RoutesViewModel` + `RouteRowViewModel` (computed fields, flags) with filter/sort state; root `RoutesViewModel` navigation updated (create button on the overview, `RouteCreated(route, planRoundTrips)` bubbling). Every new `.cs`/`.xaml` gets its csproj entry the moment it is created.

## 5. Build order

0. Core helpers (section 3) + `RouteViewModel` switched to the shared 30-day balance.
1. WPF: `Sparkline`, `Pill`, `NoticeSeverity.Critical`; `MapView` extensions; docs in `ui_components.md`.
2. Routes overview (`RouteRowViewModel`, reworked `RoutesViewModel`, `RoutesView`).
3. Create route (`CreateRouteViewModel`, `DestinationRowViewModel`, `CreateRouteView`), navigation wiring, delete `EditRoute*`.
4. Docs sweep (`workflow.md`, `ui_components.md`, `known_bugs.md`: #47/#48 fixed, `data_models.md`), fold/delete this file once run.

No compiling as a verification step (CLAUDE.md); verification is by careful reading and a registration check of every new file.

## 6. Risks

- **`RouteDemands` size.** The ranking needs every pair involving the chosen origin, and the overview needs the pairs of all your routes. It is one pass over a list I cannot measure without running the game (it holds every active airport pair above the demand floor). Mitigation: one pass per origin change, cached; if it is slow, move it to a background task with a "calculating" state.
- **Refresh cost.** `Route.RouteStatistics` re-aggregates on every access. The overview computes each route's figures once per refresh and caches them in its row object, instead of the old table binding to `RouteStatistics.*` several times per row per tick.
- **Statistics vanish with the schedule.** Route totals are summed from the round trips that exist, so a route's history shrinks when round trips are removed (found earlier; the sparkline inherits it).
- **MapView with many coloured lines.** Per-route brushes mean one brush per line; fine at tens of routes, worth re-checking at hundreds.
- **Throwaway `Route` side effects.** Its constructor must never register anywhere; verified by reading, to re-verify when building.
