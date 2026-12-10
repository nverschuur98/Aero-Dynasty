---
title: Route Planner, Route Page and Price Popup Redesign — Plan
scope: AeroDynasty (App + WPF + a little Core) — proposal, not yet implemented
verified: 2026-12-09 against source (Route, RouteSchedule, RouteLeg, Airliner, RouteStatistics*, GameTasks.ProcessRouteGroup, the Routes views/VMs, ModalHost). Forward-looking otherwise.
---

# Route Planner, Route Page and Price Popup Redesign — Plan

**Status: proposal, awaiting sign-off. Nothing here is built.** It touches several gated categories at once
([rules/proposals.md](../rules/proposals.md)): new reusable WPF components, two new popup workflows, new Core
helpers, and (if chosen) simulation-adjacent code. Once built, fold the as-built parts into `workflow.md` /
`ui_components.md` and delete this file (same convention as `technology_plan.md`).

Mockup (three boards, approved piece by piece in review comments): https://claude.ai/artifact/DdWraVrPzk4XxsYEgRe1xg

## Decisions (answered 2026-12-09) and progress

Answers to section 2: **D1** add `Currency` to `Price`, static USD `$` for now (per-country currencies and changing exchange rates come later, not now). **D2** keep the mockup; only Economy seats exist today, other cabins come later. **D3** parked on the to-do list (see `known_bugs.md` Pending). **D4** base share. **D5** round trips (33, not 66 legs): the UI says "round trips" everywhere. **D6** existing donut. **D7** fix bugs #43/#44 first. **D8** yes, and the warning compares **total supply including competitors** with demand. **D9** list all four cabins on the price popup; a cabin can only be enabled once the airline has researched it (a locked cabin is shown but not enabled). **D10** yes.

Progress:
- Phase 0 **done** (not compile-checked): `Currency` + `Price`, bugs #43/#44 fixed, `RouteSchedule`/`Route` scheduling helpers, `RouteMarketAnalysis`, docs in `data_models.md`/`known_bugs.md`.
- Phase 1 **done** (not compile-checked): the eight WPF components + `PriceInput`/`MenuButton`/`ModalHost` extensions, registered in the csproj, documented in `ui_components.md`.
- Phase 2 **done**: `RoutePlannerView(Model)` (+ `Planner*` row classes), wired from the route page's "Plan round trips"; `RouteScheduleView(Model)` deleted; bug #45 fixed.
- Phase 3 **done**: `RoutePricesView(Model)` + `CabinPriceRowViewModel`, wired from "Adjust prices"; `EditRoutePopup*`/`EditClassPricingRow` deleted.
- Phase 4 **done**: `RouteView.xaml` rebuilt (headline cards, round-trips timetable, pricing gauges, market share by cabin, existing statistics tabs kept); the Assigned Airliners table, the Route Schedule section, the Competitors table and the pricing DataGrid are gone.
- **Left for you to decide / do:** nothing has been compiled or run (per CLAUDE.md). `AddAirlinerToRoutePopup*` and the old `RouteSchedule`/`RouteScheduleWeek` controls are now unused and can be deleted. Once you have run it and are happy, fold this file into `workflow.md`/`ui_components.md` and delete it.

## 0. Scope

1. **Route Planner** popup. Replaces `Routes/Popup/RouteScheduleView(Model)`. Flow top to bottom: route info,
   airliner picker, selected airliner details (rotation, seat config), schedule (days, departure time),
   week preview, seats-vs-demand footer.
2. **Route page** (`Routes/RouteView.xaml`) redesigned around flights, not airliners.
3. **Adjust Prices** popup. Replaces `Routes/Popup/EditRoutePopupView(Model)` + `EditClassPricingRow`.

## 1. Data audit

**Available** = bind today. **Derivable** = needs a new read-only Core helper, no new data. **Missing** = needs a decision.

### Planner

| Design element | Source | Status |
|---|---|---|
| Route names, ICAO, distance | `Route.Origin/Destination/Distance` | Available |
| Airliners on the route, registration, model | `Route.AssignedAirliners`, `Airliner.Registration/Model.Name` | Available |
| Cruise speed, range, runway | `AircraftModel.CruisingSpeed/maxRange/minRunwayLength` | Available |
| Cabin config (J24 / Y156), tech-gated | `Airliner.GetSeats(CabinClass)`, `Airline.UnlockedCabinClasses` | Available, **but every airliner is all-Economy**: the ctor seeds Economy = `maxPax`, the rest 0, and nothing in the UI calls `SetSeats`. The config line will always read `Y<maxPax>` until a seat-config flow exists. **Decision D2.** |
| Flight time each way | `RouteLeg.FlightDuration` = ceil(distance / cruise speed), no taxi/climb | Derivable (only reachable by constructing a `RouteSchedule`; wants a pure helper) |
| Turnaround 30 min | `RouteSchedule.TurnaroundTime`, **and a second hardcoded 30 in `Route.SchedulesOverlap`** | Available (collapse to one constant) |
| Rotation length, max rotations/day, "21% busy" | computed from flight time + turnaround; busy% from the airliner's schedules | Derivable. Busy% must be airliner-wide across routes (bug #44) |
| Week preview of existing flights | `Route.ScheduledFlights` | Available (midnight-crossing is wrong today, bug #43) |
| Next-free departure suggestions | none | Derivable: new `Route.GetFreeDepartureSlots`. Correct only once #43/#44 are fixed |
| Add many days at once, all-or-nothing | `Route.AddSchedule` adds one and throws | Derivable: new `Route.AddSchedules` that validates all first |
| Rejection reasons shown to the player | exceptions exist, but `RouteScheduleViewModel` swallows them (bug #45) | Available once surfaced |
| Own seats / week per cabin | sum of `ScheduledFlights` x 2 legs x `GetSeats(c)` | Derivable |
| Competitor seats / week per cabin | other owners' routes on the same city pair, same sum | Derivable. Note `GetMarketShare`/`Competitors` match `Origin==Origin && Destination==Destination` only, so a competitor's route filed in the reverse orientation is missed even though its legs compete in the sim (which groups by leg). New helpers should match by leg orientation. **Verify the existing Competitors filter too.** |
| Estimated demand / week per cabin | `RouteDemand[day]` per ordered pair x class share | Derivable, with a catch: the 70/15/10/5 class shares are a private constant in `GameTasks`, and the sim *cascades* unplaced higher-class demand downward. **Decision D4.** |
| Oversupply warning | none | New rule (thresholds are my proposal, see D8) |

### Route page

| Design element | Source | Status |
|---|---|---|
| Monthly balance, vs last month | `RouteStatistics.CurrentMonth/PreviousMonth.Balance` | Available |
| Load factor | `CurrentMonth.FillingPercentage` (NaN with zero seats) | Available, handle NaN |
| Market share | `Route.GetMarketShare` | Available |
| Market share per cabin, per airline (stacked bars) | `RouteStatisticsPeriod.ByClass[c].Passengers` on own and competitor routes | Derivable: `GetMarketShare(period, cabinClass)` overload |
| Flights per week | `ScheduledFlights.Count` = **rotations** (today's page shows 33 for the sketch's 66 flights) | Available, **unit needs a call: D5** |
| Timetable blocks coloured by load | `RouteSchedule.Statistics.CurrentMonth.FillingPercentage` | Available. Load is per rotation (both legs mixed), NaN for a new rotation, so the legend needs a grey "no data yet" state |
| Pricing vs market | `GetTicketPrice/GetTargetTicketPrice/GetDemandMultiplier` | Available |
| Trend chart, income vs expenses | `MultiTrendChart`, `DonutChart` + existing series | Available |
| **"Where the money goes": fuel / crew and handling / airport fees / other** | only `AirlinerCosts` and `FuelCosts` exist | **Missing.** The sketch invented those categories. **Decision D6** |
| Map strip | `MapView.Routes` | Available |

### Adjust Prices popup

| Design element | Source | Status |
|---|---|---|
| Price per cabin, enabled flag, locked cabins | `Route.Get/SetTicketPrice`, `IsClassEnabled/SetClassEnabled`, `UnlockedCabinClasses` | Available. The sketch has no enable toggle but today's Edit Route popup does: **D9** |
| Market rate, quick-set | `GetTargetTicketPrice` | Available |
| **Currency symbol** | `Price` has no currency; `ToString("C2")` + `App.xaml.cs` forces en-US, so the app shows `$`. The sketch's euro sign is wrong today | **Missing: D1** |
| Demand captured at the typed price | `GetDemandMultiplier` reads the *stored* price | Derivable: overload taking a candidate `Price` (same formula) |
| **Estimated load and weekly income before/after** | none. `GameTasks.ProcessRouteGroup` splits the pool by reputation score among competitors, caps by seats, per day. No side-effect-free estimator exists | **Missing: D3** |

## 2. Decisions needed before build

1. **D1 Currency.** Keep `$` (what the app shows now, from one formatting place) or add a currency to `Price`
   (the long-planned change, much larger). *Recommend: `$` now, symbol read from one helper.*
2. **D2 Seat config.** Show it as-is (Y-only until a seat-config feature exists), or build that feature first.
   *Recommend: as-is; seat config is its own project (the `Wizard` was meant for it).*
3. **D3 Load and income projection on price change.** (A) drop them: show demand captured + price vs market only.
   (B) write an estimator beside the sim (drift risk). (C) refactor `ProcessRouteGroup` into a pure allocator both
   use (touches gated route-execution logic). *Recommend A now, C later.*
4. **D4 Demand per cabin.** Show base demand (share x total) and ignore the downward cascade, or model the cascade.
   Needs the class-share table exposed from `GameTasks`. *Recommend base demand, labelled so.*
5. **D5 "Flights" unit.** Count legs (66, how you talk about it) or rotations (33, what the page shows today).
   *Recommend legs, with "x rotations" as the caption.*
6. **D6 Cost breakdown.** Use the existing income/airliner-cost/fuel donut, or add crew/fees/other to the sim.
   *Recommend the existing donut; a richer cost model is a sim change.*
7. **D7 Fix bugs #43/#44 first.** The planner's free-slot suggestions and conflict preview are only trustworthy
   after midnight handling and airliner-wide double-booking are fixed. It changes which schedules are accepted.
   *Recommend yes, as Phase 0.*
8. **D8 Warning rule.** Proposal: own + competitor seats above 150% of demand = "oversupplied" warning; below
   50% = "undersupplied" note.
9. **D9 Cabin enable/disable.** Add a per-cabin toggle on each price card so nothing is lost versus Edit Route.
   *Recommend yes.*
10. **D10 Airliner assignment moves into the planner** (inline picker + remove per airliner), and the Assigned
    Airliners table leaves the route page. `ModalService` shows one modal at a time, so inline avoids modal-in-modal.

Defaults I will use unless told otherwise: departure time snaps to 5 minutes (suggestions round up to the next 5);
popup inner cards use `Wrapper` plus a small caps label (no title separator, a deliberate deviation from the
page-level wrapper-card rule, as the New Game cards did); the old `RouteSchedule`/`RouteScheduleWeek` controls are
left in place until you say to delete them (the new timetable makes bug #14 moot).

## 3. Core changes (small, read-only helpers plus the bug fixes)

- `RouteLeg`/`RouteSchedule`: wrap arrival across midnight (bug #43); single turnaround constant; a pure rotation-duration helper.
- `Route`: airliner-wide availability (bug #44); `GetFreeDepartureSlots`, `AddSchedules` (atomic, per-day failure reasons); `GetDemandMultiplier(class, Price)` overload; `GetMarketShare(period, class)`.
- New read-only static `RouteMarketAnalysis` (Core/Utilities): weekly own seats, competitor seats and base demand per cabin; shares exposed from the class-share table. Stateless, no tasks registered.
- No change to any simulation formula. D3(C) would be the one exception, and is not recommended now.

## 4. Reuse check, and the new components

Checked: `ui_components.md`, `AeroDynasty.WPF/Views`, and the Routes views/VMs.
Reused as-is: `Wrapper`/`WrapperTitle`, `MenuButton`, `ModalService`, `MapView`, `MultiTrendChart`, `DonutChart`, `ComboInput`, `TextInput`.
Extended (no fork): `PriceInput` (currency prefix, integrated up/down stepper, restyle to the form family, `Step`/`Minimum`), `MenuButton` (compact chip size, existing `IsActive`), `ModalHost`/`ModalService` (large size; today capped at 640 wide x 560 tall, the sketches are about 1200 x 820).

**New `AeroDynasty.WPF` components** (each with 2 or more consumers, so each earns its place):

| Component | What it does | Used by |
|---|---|---|
| `SegmentedBar` (+ `BarSegment`) | proportional segments with labels | rotation bar (planner), market share per cabin (route page), seat split |
| `WeekTimetable` (+ `TimetableItem`) | Mon-Sun grid of blocks, `Orientation` horizontal (days as rows) or vertical (days as columns), splits blocks that cross midnight, ghost style for "will be added" | planner week preview, route page flights timetable |
| `DayPicker` | seven toggle chips + Weekdays/Every day/Weekend/Clear presets | planner (reusable for later scheduling) |
| `TimeInput` | HH:mm field, 5-minute stepper | planner |
| `MetricCard` | label, big value, caption, optional progress bar | route page KPI row (4x), popup footers |
| `MarketGauge` | gradient bar with markers for market, current and new value | prices popup (per cabin), route page pricing |
| `NoticeBar` | info/warning strip | oversupply warning, above-market warning, locked-cabin note |
| `PopupFooter` | summary slot + primary/secondary buttons | planner, prices (later: add airliner, other popups) |

**New App views/VMs** (the views only compose the components above):
`Routes/Popup/RoutePlannerView(Model)`, `Routes/Popup/RoutePricesView(Model)` (+ a per-cabin row VM), reworked
`RouteView.xaml` / `RouteViewModel`, `ViewModelBindings.xaml` entries. Retired once replaced:
`RouteScheduleView(Model)`, `EditRoutePopupView(Model)`, `EditClassPricingRow`, `ClassPricingRow`.
Every new `.cs`/`.xaml` gets its csproj entry the moment it is created.

## 5. Build order

0. Core: bug fixes #43/#44/#45 and the helpers in section 3. Docs touched: `data_models.md`, `simulation.md`, `known_bugs.md`.
1. WPF components, one at a time, each registered in `AeroDynasty.WPF.csproj` and added to `ui_components.md`; `PriceInput`/`MenuButton`/`ModalHost` extensions.
2. Route Planner popup.
3. Adjust Prices popup; retire `EditRoutePopup*`.
4. Route page.
5. Docs sweep (`workflow.md` Routes row, `ui_components.md`, `overview.md`), then fold this file in and delete it.

No compiling as a verification step ([CLAUDE.md](../../CLAUDE.md)); verification is by careful reading, and you run it.

## 6. Risks

- Popup size: the planner is wide, `ModalHost` was built for small dialogs; scroll behaviour needs care.
- `WeekTimetable` must handle a block crossing midnight on its own, independent of bug #43.
- Free-slot suggestions and competitor seats are only as right as the overlap and competitor-matching logic under them.
- `PriceInput` is used elsewhere; the restyle must not break those call sites.
