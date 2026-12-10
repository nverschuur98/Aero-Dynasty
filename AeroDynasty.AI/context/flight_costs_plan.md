---
title: Flight cost system - implementation plan
scope: AeroDynasty.Core (costs, statistics, save, difficulty), AeroDynasty.Core/Assets, small App changes (statements, New Game wizard)
status: PROPOSAL, written 2026-12-10. Phases 0 to 8 built 2026-12-10 (the balance pass is not yet played by the user). D1 decided (see part 0); Rates and curves approved (part 5). D2 to D4 are open, ask them before the phase that needs them.
---

# Flight cost system

Replaces `fuel + a flat $1,000 per leg` with eight itemised, historically driven costs, adds an *Operating expenses* difficulty setting and a monthly storage cost for idle aircraft. It is the cost redesign that [route_economics_plan.md](route_economics_plan.md) (Q6) puts before the route estimator.

## Instructions for the agent

1. Read `CLAUDE.md`, everything in `AeroDynasty.AI/rules/`, `context/overview.md` and `context/simulation.md`.
2. Never compile; the user builds and tests between phases. One commit per phase.
3. Register every new `.cs` and `.json` file in the `.csproj` immediately (`<Compile>`, or `<Content>` copied to output like the other assets).
4. Per [proposals.md](../rules/proposals.md) this touches JSON schemas, simulation formulas, a new service and a new monthly task. Approval of this plan covers its shape; data values and rates still get shown to the user before they go in.
5. Money stays in `Price`. Costs are negative amounts, as the statistics store them today.

## Fixed by the user

- Components: Fuel, Flight crew, Cabin crew, Maintenance, Airport fees, Navigation fees, Passenger handling, Catering.
- Not flight costs: insurance, sales commissions, research, marketing, general overhead.
- Idle aircraft pay a monthly preservation/storage cost, outside the flight costs.
- One generic historical mechanism, not one per cost type.
- A new difficulty modifier, *Operating expenses*.

## 0. Findings and open decisions

Found while reading the code. The first three change the design.

1. **Fuel is already a historical, nominal price** (`GlobalData.json`: 0.04 in 1946, 3.5 in 2016). Multiplying it by inflation or a historical curve would count the same rise twice. Fuel therefore gets only the difficulty modifier.
2. **`InflationIndex` is relative to the start year, not to 1946** (known_bugs #60). A 1990 start has index 1.0; a game played from 1946 to 1990 has about 6.4. Costs written in 1946 dollars would be about 6 times too cheap in a late start.
3. **Monthly tasks can fire one day after loading a save** (known_bugs #59). A monthly storage charge would be taken twice.
4. Aircraft data had **no MTOW and no crew counts**, and an unused `OperatingCostRate` of 0 for all 42 aircraft (changed in phase 4).
5. Difficulty is **UI only**: `GameDifficulty` and four sliders live in `NewGameViewModel`, nothing reaches Core, and nothing is saved.

| # | Decision | Recommendation | Needed by |
|---|---|---|---|
| D1 | Which price level do costs use? | **Decided by the user 2026-12-10:** `InflationIndex`, seeded at New Game from the start year (see below). | Phase 0 |
| D2 | Storage cost: charged on aircraft idle at the month change, or per idle day? | At the month change. Simple; it can be dodged by unscheduling and rescheduling around the 1st, which is acceptable for now. | Phase 10 |
| D3 | What counts as idle? | An airliner with no scheduled flight on any route (assigned but unscheduled is idle). | Phase 10 |
| D4 | Difficulty values | Relaxed 0.85, Standard 1.00, Hard 1.15, slider 0.5 to 1.5. It applies to every airline. | Phase 9 |
| D5 | Starting rates and curves | **Approved by the user 2026-12-10**, two rates retuned in phase 8 (part 5). | Phase 8 |

### D1: seeding the index

- At New Game, `InflationIndex` = the product of `(1 + rate / 100)` over the years **1947 to the start year**. A 1946 start stays 1.0. This matches `CalculateInflation`, which first applies a rate in January 1947, so a new game and a played-through game agree.
- A year missing from `InflationData.json` is skipped, as `CalculateInflation` does.
- Loaded games keep their saved index.
- **Added by the user 2026-12-10:** all money follows inflation. A data-file aircraft price is the price at introduction and inflates from then (1946 at the earliest, there are no earlier figures). Starting cash scales to the start year; the research budget cap rises and a budget dollar buys fewer points; the flat $1,000 follows the index until phase 7 removes it. New money amounts must follow the same rule.

## 1. System architecture

```
Assets/CostData.json ──► GameData.LoadCostData ──► CostModifiers (rates + historical curves)
Assets/ManufacturerData.json ──► AircraftModel (+ MTOW, crew)
DifficultySettings (save) ─┐
GlobalModifiers (fuel, InflationIndex) ─┤
                                        ▼
                         CostEnvironment  (immutable snapshot, built once per simulated day)
                                        ▼
FlightCostInput (per leg) ──► IFlightCostService.Calculate ──► FlightCostBreakdown
                                        ▼
     ProcessRouteGroup ──► RouteStatistics (per category) + airline cash

Monthly: FleetUpkeepService ──► idle airliners ──► airline cash + AirlineFinances
```

- `FlightCostService` stays **stateless and pure**: everything it needs arrives as arguments. No `GameData`, no clock. The parallel route groups can share it, and the later estimator gets the same figures as the simulation.
- It takes an `AircraftModel` and a production date, never an `Airliner`, so it can price an aircraft nobody owns yet.
- New logic does not go into `GameTasks` (no god classes); only the call site changes there.

## 2. Cost calculation flow

Once per day, in `CalculateRouteExecutions`, before the route groups run:

```
env = CostEnvironment(date, fuelPrice, inflationIndex, historical multipliers for that year, difficulty)
```

Per leg, in `ProcessRouteGroup`, after the passengers are allocated:

```
cost = base amount × price level × historical modifier × difficulty × airline modifier
fuel = distance × FuelConsumptionRate × current fuel price × difficulty
```

*Airline modifier* is 1.0 for everyone today. It is the one seam where contracts and technology effects will plug in.

Definitions:

- `blockHours = leg.FlightDuration + GroundHours` (0.25 h of taxi per leg, so very short flights are not nearly free)
- `tonnes = MaximumTakeoffWeight / 1000`
- One leg is one departure. A round trip pays everything twice.
- `passengers` is the sum of what boarded this leg.

| Category | Base amount (1946 dollars) |
|---|---|
| Fuel | see above (no price level, no historical curve) |
| FlightCrew | `model.FlightCrew × FlightCrewHourly × blockHours` |
| CabinCrew | `cabinCrew × CabinCrewHourly × blockHours` |
| Maintenance | `tonnes × MaintenancePerTonneHour × blockHours × engineFactor × ageFactor × productionFactor` |
| AirportFees | `tonnes × AirportPerTonne` |
| NavigationFees | `NavigationUnitRate × (distance / 100) × sqrt(tonnes / 50)` |
| PassengerHandling | `passengers × HandlingPerPassenger` |
| Catering | `passengers × CateringPerPassenger` |

**Cabin crew.** `model.CabinCrew` is the typical period crew, not a minimum. Decided by the user 2026-12-10: the game treats 0 as no service, and must always allow -1 / +1 crew for worse / better service. The service setting itself is not built yet.

**Maintenance factors**

- `engineFactor`: from `CostData.json` per `EngineType` (start: Prop 1.0, TurboProp 0.85, Jet 0.75).
- `ageFactor`: from `Airliner.ProductionDate`. 1.0 for the first 5 years, then +2.5% a year, capped at 2.0.
- `productionFactor`: 1.0 while the type is built; 1.25 once `date.Year > model.ProductionEndYear`. **Decided by the user 2026-12-10:** the real end of production, not the aircraft's `Period.To`.

A leg with no passengers still pays everything except handling and catering. Legs are charged on their arrival day, as today.

**Later extensions, not built now**

- Maintenance contracts and catering contracts: an airline-level `CostCategoryModifier` on `Maintenance` or `Catering`.
- A/B/C/D checks: the hourly amount becomes a smaller line-maintenance rate, and checks become dated events per airliner. That needs flight hours and cycles on `Airliner`. They cannot be reconstructed for the past, so the check design must accept starting them from zero or estimating them from age.

## 3. New models and enums

```csharp
// Enums/CostEnums.cs - saved positionally, so append only, never reorder
public enum CostCategory
{
    Fuel, FlightCrew, CabinCrew, Maintenance, AirportFees, NavigationFees,
    PassengerHandling, Catering,
    Unitemised,      // history from before this system
    Preservation     // idle aircraft; never part of a flight
}

// Models/Core/HistoricalCurve.cs - year/multiplier points, linear between, flat beyond the ends
public class HistoricalCurve { double At(DateTime date); }

// Models/Core/CostModifiers.cs - what CostData.json loads into
public class CostModifiers
{
    FlightCostRates Rates;
    Dictionary<CostCategory, HistoricalCurve> Curves;   // missing category = 1.0
}

// Models/Core/CostCategoryModifier.cs - one factor on one category, for contracts and technology later
public class CostCategoryModifier { CostCategory Category; double Factor; }

// Models/Core/DifficultySettings.cs
public class DifficultySettings { double OperatingExpenses = 1.0; }

// Services
public class FlightCostInput      // distance, flightDuration, AircraftModel, productionDate, cabinCrew, passengers
public class CostEnvironment      // date, fuelPrice, priceLevel, multiplier per category, difficulty
public class FlightCostBreakdown  // Price this[CostCategory]; Price Total
public interface IFlightCostService
{
    FlightCostBreakdown Calculate(FlightCostInput input, CostEnvironment environment);
}
```

`CostCategoryModifier` has no source in this plan. Add the class only when the first contract or effect needs it; until then `CostEnvironment` has one method that returns the combined factor for a category, which is where it will go.

## 4. Changes to existing models

| File | Change |
|---|---|
| `AircraftModel` | Add `MaximumTakeoffWeight` (kg), `FlightCrew`, `CabinCrew`, `ProductionEndYear`. Remove `OperatingCostRate`. |
| `IFlightCostService` / `FlightCostService` | Replace `GetFuelCosts` and `GetAirlinerCosts` with `Calculate`. |
| `GameTasks.CalculateRouteExecutions` / `ProcessRouteGroup` | Build the environment once; pass it down; one breakdown per leg; balance = ticket income + total. |
| `GameData` | `LoadCostData`, new aircraft fields, `Difficulty` property reset by `SetupGameData`, register the monthly upkeep task. |
| `RouteStatisticsPeriod` | `Dictionary<CostCategory, Price> Costs`, all keys pre-seeded like `ByClass`. `FuelCosts` and `AirlinerCosts` become read-only sums (`Fuel`; everything else). |
| `RouteStatistics` | `UpdateCurrentMonth` takes a breakdown; `Add` and the January year roll-up loop over categories. |
| `SaveGameManager` | Period rows, difficulty block (part 8). `NewGame` also takes the difficulty. |
| `AirlineFinances` | New line key `FleetStorageCosts`. |

New files: `Enums/CostEnums.cs`, `Models/Core/HistoricalCurve.cs`, `CostModifiers.cs`, `DifficultySettings.cs`, `Services/FlightCostInput.cs`, `CostEnvironment.cs`, `FlightCostBreakdown.cs`, `Services/IFleetUpkeepService.cs`, `FleetUpkeepService.cs`.

## 5. Configuration and data files

### ManufacturerData.json (per aircraft)

```json
"MaximumTakeoffWeight": 11430,
"FlightCrew": 2,
"CabinCrew": 1,
"ProductionEndYear": 1943
```

- **Decided by the user 2026-12-10:** crew counts are period airline practice, not the legal minimum. Proposed values, with sources, are in the value sheet in [flight_costs_data_research.md](flight_costs_data_research.md).
- Written as numbers. `OperatingCostRate` is removed in the same change.
- `ProductionEndYear`: from section 6 of the research note. 12 types have no verified year and use `Period.From` + 5; they are listed there.
- All 42 entries need values from a source, shown to the user before they go in. Cargo types get `CabinCrew` 0. The values were approved by the user 2026-12-10 (value sheet in flight_costs_data_research.md). Early long-range types have three to five on the flight deck (radio operator, flight engineer, navigator), which is what makes the field worth having.
- The loader reads them with `GetProperty` (required): a missing value should fail loudly, not price an aircraft at zero.

### CostData.json (new)

**Approved by the user 2026-12-10**, with `AirportPerTonne` (was 15) and `MaintenancePerTonneHour` (was 6) retuned in the phase 8 balance pass. The block below is what the file holds now.

```json
{
  "Rates": {
    "GroundHours": 0.25,
    "FlightCrewHourly": 35, "CabinCrewHourly": 15,
    "MaintenancePerTonneHour": 7.5,
    "MaintenanceEngineFactor": { "Prop": 1.0, "TurboProp": 0.85, "Jet": 0.75 },
    "MaintenanceAgeFreeYears": 5, "MaintenanceAgePerYear": 0.025, "MaintenanceAgeCap": 2.0,
    "OutOfProductionFactor": 1.25,
    "AirportPerTonne": 8, "NavigationUnitRate": 20,
    "HandlingPerPassenger": 5, "CateringPerPassenger": 2.5,
    "PreservationPerTonneMonth": 20
  },
  "HistoricalModifiers": {
    "FlightCrew":        { "1946": 1.0, "1960": 1.5,  "1980": 2.5,  "2000": 2.4 },
    "CabinCrew":         { "1946": 1.0, "1960": 1.5,  "1980": 2.6,  "2000": 2.3 },
    "Maintenance":       { "1946": 1.0, "1960": 0.8,  "1980": 0.55, "2000": 0.45 },
    "AirportFees":       { "1946": 1.0, "1960": 1.6,  "1980": 3.4,  "2000": 4.4 },
    "NavigationFees":    { "1970": 0.0, "1971": 0.15, "1973": 0.3,  "1975": 0.6, "1981": 1.0, "1995": 1.5, "2005": 1.6 },
    "PassengerHandling": { "1946": 1.0, "1960": 0.95, "1980": 0.9,  "2000": 0.65 },
    "Catering":          { "1946": 1.0, "1960": 1.3,  "1980": 1.15, "2000": 0.5 }
  }
}
```

The rates are **game-balance values, not historical research**; the curves are derived from the research (section 8b there). Break-even load factors **with the first values (15 and 6)**, from a model outside the game (new aircraft, every seat Economy at the market fare, no age or out-of-production surcharge):

| Flight | Flat charge | With the first values |
|---|---|---|
| 1946 DC-3, 408 km | 64% | 31% |
| 1946 DC-3, 1,309 km | 40% | 36% |
| 1946 Constellation, 4,500 km | 11% | 41% |
| 1950 Stratocruiser, 5,500 km | 23% | 57% |
| 1960 Caravelle, 1,300 km | 26% | 41% |
| 1980 DC-3, 408 km | 54% | 60% |
| 2000 Caravelle, 1,300 km | 15% | 39% |

Short flights get cheaper and long ones dearer, because most costs now grow with flight time while the flat charge did not. The balance pass below replaces this table.

### Phase 8: balance pass

Break-even load per leg with the game's cost and advisory fare formulas, calculated outside the game: every seat Economy at the advisory fare, a new airframe, the out-of-production factor applied, fuel at the year's `GlobalData.json` value (0.04 in 1946, 1.01 in 1980). Aircraft purchase is not a cost.

| Flight | 15 and 6 | 8 and 7.5 |
|---|---|---|
| 1946 DC-3, EHAM-LFPB 408 km | 33% | 30% |
| 1946 DC-3, EHAM-LEMD 1,461 km | 46% | 47% |
| 1946 Constellation, EGLL-EBBR 351 km | 58% | 47% |
| 1946 Constellation, EGLL-CYQX 3,772 km | 29% | 31% |
| 1946 Constellation, KEWR-KSFO 4,118 km | 41% | 44% |
| 1980 F27, EHAM-LFPG 398 km | 84% | 59% |
| 1980 F27, EHAM-LEMD 1,461 km | 52% | 44% |
| 1980 Caravelle, EHAM-LFPG 398 km | 101% | 69% |
| 1980 Caravelle, EHAM-LEMD 1,461 km | 59% | 48% |

- The problem was airport fees on short routes: a weight-only charge per departure against a fare that shrinks with distance (65 to 71% of costs on the 1980 short flights).
- The old "1980 DC-3, 408 km, 60%" row only holds with Le Bourget's market multiplier, and LFPB closes at the end of 1979. EHAM-LFPG gives 94% with the old values and 75% now (34-year-old airframe).
- Left as is: a 20-year-old airframe moves the 1980 break-even by only about 1 point, because maintenance is a small share of costs by then.
- 1980 fuel drifts from 1.01 towards about 0.75 during the year (known_bugs #62), which lowers fares: the short Caravelle flight then needs 79%.

## 6. Historical modifier architecture

One mechanism for every category: a `HistoricalCurve` keyed by `CostCategory`.

- A curve is the **real** price of that cost relative to 1946, **after inflation**. Inflation comes from `InflationIndex`; a curve that included it would double count.
- Sparse points (a handful per category), linear between them, flat before the first and after the last. No random walk: unlike fuel, these do not need to jitter, and nothing about them has to be saved.
- `Fuel` has no curve. A category without one is 1.0, so the system works with an empty file and curves can be added one at a time.
- `Preservation` uses the same table.
- Evaluated once per day into `CostEnvironment`.

The approved curves are in part 5. Navigation fees are zero until 1970 (no joint route charges existed before 1971); their unit rate is the 1981 level.

Note for balancing: advisory fares do not fall in real terms over the decades (they only follow fuel and inflation), so any curve that falls makes later eras more profitable.

## 7. Difficulty integration

- **Where:** `DifficultySettings` in Core, held as `GameData.Instance.Difficulty`. It is a rule of the world, not part of `UserData` or of one airline.
- **Set:** `SaveGameManager.NewGame(airline, startYear, hub, difficulty)`. `SetupGameData` resets it first, so one session's setting cannot leak into the next.
- **Used:** read into `CostEnvironment`; multiplies every flight cost including fuel, and preservation. It does not change fares, research or aircraft prices.
- **Saved:** `"Difficulty": { "OperatingExpenses": 1.0 }` in the `GameData` block. Only the number is stored; the preset name is a wizard convenience and stays in the App.
- **UI:** one more slider in the wizard's difficulty grid, "Operating expenses", set by the preset buttons (D4), shown in the step 5 summary. The note "Difficulty is captured but not yet applied" is changed to say that only this slider is applied. The other four stay inert.
- Campaign mode, when it exists, passes its own value.

## 8. Savegame compatibility

Nothing existing becomes unreadable. Saves refer to aircraft by model name, so the new aircraft fields need no migration, and `ProductionDate` is already saved for the age factor.

**Period rows.** Today: `[ "yyyy-MM", airlinerCosts, fuelCosts, classRows ]`. Append a fifth element:

```
[ "yyyy-MM", otherCostsTotal, fuelCosts, classRows,
  [ flightCrew, cabinCrew, maintenance, airport, navigation, handling, catering ] ]
```

- Element 1 stays "all non-fuel costs", so totals and balances are right in either direction: an older build ignores the fifth element.
- On load: `Unitemised = element1 - sum(element4)`. A four-element row puts the whole amount in `Unitemised`. No invented breakdown for old history.
- `IsZero` and `MergePeriods` cover the new values.

| Field | Missing in an old save | Handling |
|---|---|---|
| Period cost breakdown | yes | all of it `Unitemised` |
| `Difficulty` | yes | `TryGetProperty`, default 1.0 |
| `Finances.FleetStorageCosts` | yes | starts empty; the finances block is already saved by key, so no converter change |
| `InflationIndex` | no (1.0 default if very old) | keep the saved value, even where seeding (D1) would give a different one |

What does change for a loaded game: its running costs. A save that was profitable on the flat charge may not be with itemised costs. No compensation is planned.

## 9. Statistics impacts

| Place | Change |
|---|---|
| `RouteStatisticsPeriod`, `RouteStatistics`, `RouteSchedule.Statistics` | per-category storage and roll-ups (part 4) |
| `StatementBuilder.Sum` | sum every category (it copies only the two today) |
| `FinanceViewModel` | one line per category under a "Flight costs" parent, replacing "Airliner costs" and "Fuel costs". **Decided by the user 2026-12-10:** the per-aircraft-type view is dropped |
| `FinanceViewModel`, Company section | "Fleet storage" line; **net result and company-cost total must include it** (today they add only research); adjust `UntrackedCompanyLines` if one of those placeholders was meant for this |
| `RouteViewModel` | the same lines in the route statement (the per-airliner view is dropped too); chart series and donut slices per category (**decided by the user 2026-12-10**, not grouped) |
| `Balance`, `Margin`, 30-day estimate, overview chart | no change; they use the totals |

`Unitemised` is shown as "Other (before itemised costs)" and only when it is not zero.

The row list was shown to the user and chosen before phase 3. A per-airliner cost view (age against maintenance) is a later maintenance screen, not part of this.

### Preservation cost: where it goes

Not in `ProcessRouteGroup` (an idle aircraft has no leg) and not in `GameTasks`. A new `FleetUpkeepService.ProcessMonthly`, registered with `RegisterMonthlyTask` next to `ResearchManager.ProcessMonthly`, following the same pattern:

```
for each airline: for each owned airliner with no scheduled flight:
    charge = tonnes × PreservationPerTonneMonth × price level × historical(Preservation) × difficulty
airline.addCash(total); airline.Finances[AirlineFinances.FleetStorageCosts].Add(monthStart, total)
```

It must stay synchronous (no `await` before the cash is booked): `addCash` and `HistorySeries` are not thread-safe, and today the monthly cash writer finishes on one thread before the next starts.

## 10. Implementation phases

Each is one commit, built and tested by the user before the next. Docs (`simulation.md`, `data_models.md`) are updated in the phase that changes the behaviour.

| Phase | Work | Test |
|---|---|---|
| **0. Prerequisites** (built) | Fix #59 (month tracking). Fix #60 per D1, all money indexed. | Load a mid-year save, run a day: no extra research charge. New 1990 game: fares match a long-played game's order of magnitude. |
| **1. Refactor only** (built) | `CostCategory`, breakdown, input, environment, `Calculate`. The flat 1,000 is returned as `Unitemised`, fuel as now. | Same save, same days: identical figures. |
| **2. Statistics and save** (built) | Per-category storage, roll-ups, fifth row element. | Old save loads with the same totals; save and reload keeps them; January roll-up unchanged. |
| **3. Statement rows** (built) | Finance and route pages show per category (mostly zero). | Totals equal the old two lines. |
| **4. Aircraft data** (built) | MTOW, crew and production end year for 42 aircraft (values approved first), model and loader, remove `OperatingCostRate`. | Game loads; spot-check values. No cost change. |
| **5. Cost data and curves** (built) | `CostData.json`, `CostModifiers`, `FlightCostRates`, `HistoricalCurve`, loaded into the environment; not charged yet. Curves step once a year. | The game log gets a `Cost environment` line on the first day run and every new game year: check a 1946 and a 1980 start. |
| **6. Departure and passenger costs** (built) | Airport, navigation, handling, catering. The flat charge stays, so this interim balance is not for playing. | One DC-3 leg by hand against the statement. |
| **7. Crew and maintenance** (built) | Flight crew, cabin crew, maintenance with its three factors. **Remove the flat charge.** | Old aircraft and out-of-production types cost more; a jet and a piston compared. |
| **8. Balance pass** (built) | Tune rates and curves against break-even loads for four aircraft types and two eras (D5). Data only. | The user plays. |
| **9. Difficulty** | `DifficultySettings`, save block, `NewGame` parameter, wizard slider and summary. | Hard versus Relaxed on the same leg differs by exactly the ratio; survives save and load. |
| **10. Idle aircraft** | `FleetUpkeepService`, finance line, net result. | Buy an aircraft, leave it unscheduled over a month change: one charge. Schedule it: none. |
| **11. Hand over** | Close out the docs; [route_economics_plan.md](route_economics_plan.md) step 3 (estimator) can start, calling the same `Calculate`. | - |

Phase 9 can move to any point after 1, and phase 10 to any point after 5.

## Out of scope

Insurance, commissions, research, marketing, overhead; contracts, service levels and A/B/C/D checks (seams only); airport-specific fee levels; overflight charges by country; aircraft ownership, leasing and depreciation; the route estimator.
