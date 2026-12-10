---
title: Route economics - price competition and profit estimate (hand-off plan)
scope: AeroDynasty.Core (simulation), later the price popup and create-route page
status: ANSWERED 2026-12-10 (see Answers), steps 1 and 2 committed 2026-12-10 (user confirmed both work). Step 3 (the estimator) built 2026-12-10 after the flight cost redesign and confirmed in play the same day; step 4 is dropped.
---

## Instructions for the agent

1. Read `CLAUDE.md`, everything in `AeroDynasty.AI/rules/`, `context/overview.md` and `context/simulation.md`.
2. **Put the questions in part 1 to the user first.** Explain each with its scenario, let the user reason it out, push back where an answer has a consequence they may not see, and write the answers and the reasons under "Answers" below. No code before that.
3. Never compile; the user builds. Register new files in the `.csproj` immediately.
4. Do this after [core_operations_plan.md](core_operations_plan.md): it reuses `CabinFare` and the services folder, and both touch `Route.cs` and `GameTasks.cs`.

## Why

- Price plays no part in competition between airlines (bug #54), so a cheap competitor gains nothing and pricing strategy means nothing.
- Nothing can say whether a route will pay. Competitors need that to choose, and the price popup needs it to show more than "demand captured".

**Decided by the user (2026-12-10):** price counts in the competition between airlines, and so does reputation.

## How it works today

Read from `GameTasks.CalculateRouteExecutions` / `ProcessRouteGroup` and `Route.cs`:

- Once a day, all flights of all airlines arriving that day are grouped by direction (A to B). They share that direction's demand for the weekday.
- Demand is split over the cabins: First 5%, Business 10%, Premium 15%, Economy 70%. Whatever a cabin cannot place drops to the cabin below; from Economy it is lost.
- Within a cabin each **flight** gets a share by reputation only: `sqrt(overall² + cabin²)` (the player's overall is reduced by the outdated-technology drag). Twice the flights means twice the pull.
- Each flight then keeps `min(1, (market rate / fare) ^ e)` of its share, where `e` is 2.0, 1.6 or 1.1 for a Domestic, Regional or International **route destination**. Fares below the market rate gain nothing.
- Passengers are cut to whole numbers per flight (bug #58) and capped at the seats.
- A flight costs a flat $1,000 plus fuel. Owning an aircraft costs nothing.

## Part 1 - questions for the user

The proposed model: each flight's pull becomes `reputation score × (market rate / fare) ^ s`. `s` is the price sensitivity of that choice. Higher `s` means price beats reputation sooner.

### Q1. How strong is price against reputation, in Economy?

Scenario: a 5-star and a 3-star airline fly the same pair, both at or below the market rate.

| `s` | 3-star must be this much cheaper to get half | Equal reputation, one is 10% cheaper: its share | 25% cheaper: its share |
|---|---|---|---|
| 1 | 40% | 53% | 57% |
| 2 | 23% | 55% | 64% |
| 3 | 16% | 58% | 70% |
| 4 | 12% | 60% | 76% |

Recommendation: **3**. A cheap newcomer is a real threat, and reputation is still worth something.

### Q2. Do business travellers care less about price?

Scenario: the same two airlines, but the First and Business cabins. At `s` = 1.5 the 3-star needs 29% off to get half; at `s` = 1 it needs 40%.

Recommendation: Economy 3, Premium 2.5, Business 1.5, First 1.

### Q3. Should a cheap fare create new passengers?

Scenario: you halve the fare on a quiet pair nobody else flies. Today you carry exactly the same people for half the money.

Options: (a) no, cheapness only takes passengers from rivals; (b) yes, up to a limit. Recommendation: **(a)** for now. It is a separate lever and would change balance for a player flying alone.

### Q4. How much should frequency matter?

Scenario: a rival flies a pair three times a day, you once, with equal reputation and fares. Today they get three quarters.

Options: (a) keep it so; (b) each extra flight a day by the same airline counts for less. Recommendation: **(a)**.

### Q5. What happens to someone who finds a flight full?

Scenario: your 21-seater is full and a rival's 60-seater on the same day is half empty. Today your overflow drops to a cheaper cabin or vanishes.

Options: (a) first offer them a free seat in the same cabin on any other flight; (b) leave it. Recommendation: **(a)**.

### Q6. Are the costs good enough to base estimates on?

At the market rate in 1946, a DC-3 must be this full to break even: Amsterdam-Cardiff (336 km) **84%**, Amsterdam-Paris (408 km) **64%**, Amsterdam-Rome (1,309 km) **40%**. The flat $1,000 dominates and never rises with inflation.

Options: (a) the estimate mirrors today's costs, and costs are redesigned later; (b) redesign costs first. Recommendation: **(a)**.

### Q7. Who sees the estimate?

- Should the player see estimated passengers, income and result in the price popup and when creating a route? (New UI: needs a design the user approves.)
- Should easy competitors misjudge? Recommendation: one exact estimator; any deliberate error belongs to the competitor module.

### Also, unless the user objects

The price sensitivity `e` should follow each **flight's** destination, not the route's. Today the same city pair behaves differently depending on which way round the route was opened, which two competing airlines would feel.

## Answers

Given by the user 2026-12-10. The user chose from the options shown and gave no further reasons; "means" is the consequence put to them.

| Question | Answer | Means |
|---|---|---|
| Q1 price in Economy | `s` = 3 | A 3-star needs 16% off to take half from a 5-star. Above the market rate an airline pays twice: less pull, and today's overpricing penalty. |
| Q2 other cabins | Economy 3, Premium 2.5, Business 1.5, First 1 | Reputation matters most in the front cabins. |
| Q3 cheap fares create passengers | No | An airline flying alone is unaffected. |
| Q4 frequency | Keep as today | Every flight pulls equally. |
| Q5 full flight | Leave it | No spill to other flights: overflow drops a cabin or is lost, as today. |
| Q6 costs | **Redesign costs first** (not the recommendation) | The estimator (step 3) waits until flight costs have been redesigned. That design is not written yet. Steps 1 and 2 do not depend on it. |
| Q7 who sees the estimate | Not for now | No UI. Step 4 is dropped; the estimator is for competitors only. |
| Order | **Core operations first** | Finish core_operations_plan.md before step 1. When asked, the user was told phases 2 to 4 were open; 2 and 3 had in fact just been committed by another session, leaving phase 4. |

No objection was raised to `e` following each flight's destination.

Where part 2 and part 3 differ from these answers (spill, UI), the answers win.

## Part 2 - design

**One demand engine, used by both the simulation and the estimate.** A second copy of the maths would drift.

- `DemandAllocationEngine` in `Core/Services`: pure. In: the passengers wanting to fly one direction today, the market rate and `e` per cabin, and one offer per flight (reputation, fare, offered cabins, seats). Out: passengers per offer per cabin. No `GameData`, no clock, no randomness.
- `ProcessRouteGroup` builds the offers, calls the engine and keeps writing statistics and cash.
- Whole passengers are handed out by largest remainder, so none are lost to rounding (bug #58).
- `e` follows the **flight's** destination instead of the route's, so a pair behaves the same whichever way round an airline opened it.
- Costs come from one function used by both.

**Property to preserve:** an airline alone on a pair gets the same result as today (apart from rounding, the `e` rule above, and whatever Q3 to Q5 change). Its flights have equal pull, so price weighting cancels out.

**Estimator**

```csharp
public interface IRouteEstimationService
{
    RouteEstimate EstimateNewRoute(Airline owner, Airport origin, Airport destination,
                                   IReadOnlyList<CabinFare> fares, AircraftModel model, int roundTripsPerWeek);
    RouteEstimate EstimateFares(Route route, IReadOnlyList<CabinFare> fares);   // current schedule, other fares
}
```

- `RouteEstimate`: passengers and seats per cabin per week, ticket income, fuel, other costs, result, load factor, break-even load factor.
- It builds offers from every existing flight on the pair plus the proposed ones (spread evenly over the week) and runs the engine for each weekday and direction.
- Read only: nothing is added to `GameData`. This needs a static `Route.GetTargetTicketPrice(origin, destination, cabin)` that the instance method calls.
- It must accept demand already looked up, so a caller comparing many destinations reads the demand table once.
- It is a snapshot: it does not predict rivals' next moves, fuel prices or seasons. Say so wherever it is shown.

## Part 3 - steps (a commit each, user builds in between)

1. **Refactor only:** engine and cost function that reproduce today's behaviour exactly, rounding included. Same save, same figures.
2. **Apply the answers:** price in the pull, rounding, spill, `e` rule. Fix the comment on `GetDemandMultiplier`, update `simulation.md`, strike bugs #54 and #58.
3. **Estimator.** Built 2026-12-10, see "As built" below.
4. **UI**, only if Q7 says yes and after the user approves a design. Update the "Pending" note about the price popup in `known_bugs.md`.

## As built (step 3)

`IRouteEstimationService` / `RouteEstimationService` in `Core/Services`, returning `RouteEstimate`. For competitor airlines only: no view or view model uses it. How it works is in [simulation.md](simulation.md), "Route estimate".

Differences from the design in part 2:

- Both methods take an optional `PairDemand` (`RouteMarketAnalysis.GetPairDemand` / `GetPairDemandsFrom`), so comparing many destinations reads the demand table once.
- The static market rate also takes the fuel price: `Route.GetTargetTicketPrice(origin, destination, cabin, fuelPrice)` (bug #64).
- `RouteEstimate.DepartureDays` says which weekdays a new route was assumed to fly, so the caller can schedule exactly those.

Confirmed 2026-12-10 with a temporary weekly log (since removed) on the user's three routes, March to June 1951: passengers, seats, ticket income and non-fuel costs matched every week; fuel differed by a few percent, as the price moves during a week. `EstimateNewRoute` has no bookings to compare with until a competitor opens a route.

## Acceptance examples

For step 2, with Q1 = 3, Economy-only flights (so all demand reaches Economy), 100 passengers, one flight each, enough seats:

| Case | Expected |
|---|---|
| One airline alone, market rate | 100 |
| Equal reputation, one at market rate, one 10% below | 42 and 58 |
| 5-star at market rate, 3-star 16% below | about 50 and 50 |
| One airline, three flights | 34, 33, 33 (today 33, 33, 33) |

Adjust the numbers to the real answers. Until competitors exist, a rival can be added to a save by hand (routes are grouped by airline name).
