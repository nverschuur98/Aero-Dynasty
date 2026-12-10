---
title: Technology / Research System — Design
scope: AeroDynasty.Core (Technology model + research subsystem), AeroDynasty (Management > Finance/Research screens)
status: **v1 BUILT** (2026-08-29) — Management section with Finance income-statement + Research tech-tree screens; research-point budget → monthly accrual → node unlocks → cabin unlocks + reputation bumps; outdated-tech reputation drag; world inflation + inflation-indexed pricing; save/load. See "As built (v1)" below. Pending: a build + play-through, and bug #37.
---

# Technology / Research System — Design

A KSP-style **sideways technology tree** (roots on the left, progressing right roughly by era) that the
player unlocks over the 1946→present game timeline. Nodes give passenger comforts, airport/back-office
capabilities, and operational improvements — mostly expressed as nudges to the airline's `Rating`
reputations (overall + per `CabinClass`), plus cost/capacity/route side-effects.

**v1 shipped 2026-08-29.** This file is now the as-built reference **plus** the design backlog: the
["As built (v1)"](#as-built-v1) section is the current code; everything after it is design rationale
and the node/effect backlog for future work. (The step-by-step build log lived in a `technology_plan.md`
that was removed once v1 was complete — `git log` has it if needed.)

## As built (v1)

**Data.** `AeroDynasty.Core/Assets/TechnologyData.json` — a flat `{ "Technologies": [...] }` list.
Per node: `ID`, `Name`, `Description`, `Branch` (`TechnologyBranch` enum name), `Column` + `Row`
(canvas position — `Row` is the sub-row *within the node's branch band*, not a global grid row),
`RequiredTechnologyIDs` (AND-only), `AvailableDate`, optional `ExpectedDate`, `ResearchCost` (points),
optional `IsResearched` (pre-researched baseline nodes), `Effects[]`. Loaded by
`GameData.LoadTechnologies()` → `GameData.Technologies` (`List<Technology>`).

**Models** (`AeroDynasty.Core/Models/`): `TechnologyModels/Technology.cs` (`_BaseModel`; only
`IsResearched` mutates at runtime), `TechnologyModels/TechnologyEffect.cs` (`Type` +
`CabinClass?` + `Amount`), `TechnologyModels/ResearchProgram.cs` (`MonthlyBudget` `Price`,
`ResearchPoints` `double`, `MonthlyPointYield()`; `PointsPerDollar = 0.005` per 1946 dollar, `BudgetMax` = 250,000 x `InflationIndex`),
`Core/HistorySeries.cs` (see "Generalised history model" below), `AirlineModels/AirlineFinances.cs`.
Enums in `Enums/TechnologyEnums.cs`: `TechnologyBranch`, `TechnologyEffectType`
(`UnlocksCabinClass`, `Reputation`, `ClassReputation` — the only effect types wired in v1).

**`Airline` gained:** `Research` (`ResearchProgram`), `ResearchedTechnologyIDs` (`HashSet<string>` —
**the only record**; `Technology` itself holds no runtime state), `UnlockedCabinClasses` (`HashSet<CabinClass>`,
`Economy` always in it), `Finances` (`AirlineFinances`).

**Subsystem:** `AeroDynasty.Core/Utilities/ResearchManager.cs` — `public static`.
- Since 2026-12-10 every airline follows the same rules, so competitor airlines can research. An
  airline with a zero `MonthlyBudget` does not research (no points, charge or cost history). The
  budget is held between 0 and `BudgetMax` by `ResearchProgram` itself.
- `ProcessMonthly()` — registered monthly task, for every airline. Accrues points from the budget, charges the budget as
  a company cost into `Airline.Finances["ResearchCosts"]` (via `addCash(MonthlyBudget * -1)`, never
  `SubtractCash` — research is allowed to run cash negative), and each **January** calls
  `ApplyInflationIndexing` (below).
- `GetState(airline, tech)` (`TechnologyState`: Researched / Available / Locked; Available ignores
  points) and `GetAvailableTechnologies(airline)` — what an airline can choose from.
- `CheckResearch(airline, tech)` / `Research(airline, tech)` — gates on `AvailableDate`, all
  prerequisites researched, and point balance; the action deducts points, records the ID and applies
  effects, and returns an `OperationResult`. A refused call changes nothing (so a click on any node is
  harmless). UI thread only.
- `ApplyEffects` — `UnlocksCabinClass` → `Airline.UnlockedCabinClasses.Add`; `Reputation` /
  `ClassReputation` → mutate the stored `Rating` **once** (`new Rating(current + Amount)`, clamps
  1.0–5.0). Never re-applied on load (the saved `Rating` already includes it).
- `GetOutdatedTechDrag(Airline)` / `OutdatedTechnologies(Airline)` — the "outdated technology"
  reputation drag: `min(1.0, 0.1 × count of techs that are available, past `ExpectedDate`, and not
  researched)`. Applies to **every airline**, so not researching has a price.
  `GameTasks.CalculateRouteExecutions`' per-leg score uses
  `overall = max(0, OverallReputation.Value − GetOutdatedTechDrag(owner))`. **Bug #37:** that read is
  from parallel batches while `Research` can mutate the set — race, low probability, cheap hoist
  fix noted in `known_bugs.md`.

**World inflation** (step 8): `GlobalModifiers.InflationIndex` (`double`, price level relative to 1946, seeded from the start year) compounds by
each year's rate every January via `GameTasks.CalculateInflation` (monthly task, acts in January
only), reading `GameData.Inflations` (`LoadInflations()` ← `Assets/InflationData.json`'s
`inflation_data` map). `Route.GetTargetTicketPrice(class)` is multiplied by `InflationIndex` so the
advisory/market rate tracks inflation **for everyone**. The `inflation_indexed_pricing` node
additionally makes `ResearchManager.ApplyInflationIndexing` run each January: for every route of an
airline that has it, per class, `route.GetTicketPrice(class).calcInflation(thatYear'sRate)` — so its
nominal fares keep step with the rising target instead of eroding.

**Screens** (App, `Management` section — replaced the dead "Finances" nav button): `ManagementViewModel`
shell → `Management.FinanceViewModel` (airline-wide income statement; flight lines from
`RouteStatistics.Aggregate` across owned routes, company lines from `Airline.Finances`, `Research
costs` real + Staff/Loan/Leasing/Marketing/Overhead/Landing as `—` placeholders) and
`Management.ResearchViewModel` (budget slider + points/drag readout in its own `Page:Wrapper`; the
tree canvas below). `TechNodeViewModel` / `TechBandViewModel` drive the tree: branches render as
stacked full-width horizontal bands (name label + zebra tint), nodes positioned by `Column` × spacing
and `Row` within the band, connectors are cubic Béziers confined to one inter-column gap + a straight
run. Strict 3-state look (Researched / Available / Locked), **no per-branch colour**. Node cards
always show the availability year ("n/a" if ≤ 1946) and a description tooltip via `AppTooltip`
(shared with the map).

**Save/load:** `SaveGameManager.AirlineConverter` round-trips `ResearchedTechnologyIDs`,
`UnlockedCabinClasses`, `Research` (budget + points), and `Finances` (per-series compact positional
arrays, skip-zero, via `WriteHistorySeries` / `ReadHistorySeriesInto`). Every read block is
`TryGetProperty`-guarded, so pre-feature saves load unchanged. `GlobalModifiersConverter` round-trips
`InflationIndex` (old saves default to 1.0).

### Generalised history model

`HistorySeries` (`Models/Core/HistorySeries.cs`, `_BaseModel`) + co-located `HistoryEntry` — one
reusable scalar-metric-over-game-time type (user decision: "one model for all historical data"). Keeps
~13 rolling months of detail; older months fold into per-year totals (`Roll`). `CurrentMonth` / `Ytd`
/ `Last12Months` / `LifetimeTotal` / `ValueForMonth(date)` are all date-filtered computed reads;
`static Aggregate(...)` sums many series. `AirlineFinances` is a string-keyed set of these for
company P&L lines (v1: only `"ResearchCosts"`). **Not thread-safe** — v1 only writes it from the
single-threaded monthly task. `RouteStatistics` is **not** migrated onto this in v1 (it keeps its
lock / per-class shape / converter) — that's a deliberate later step.

## Naming (decided 2026-08-28)

| Thing | Name |
|---|---|
| Left-menu button under the **Management** section | **Research** |
| The tree canvas / page content | **Technology Tree** |
| Model class | `Technology` (`AeroDynasty.Core/Models/TechnologyModels/Technology.cs`) |
| Branch enum | `TechnologyBranch` (`AeroDynasty.Core/Enums/TechnologyEnums.cs`) |
| Data file | `TechnologyData.json` — **JSON** (decided 2026-08-28), loaded by a new `GameData` loader following the existing `JsonDocument` pattern. User originally asked for XML; chose JSON to avoid a second parsing approach per `rules/coding_style.md`. |

Rationale: "Research" is the management *activity* (assign staff, spend budget, accrue points),
parallel to "Finance". The player *does* research and *owns* technologies.

## v1 scope — "thinnest slice" (decided 2026-08-28)

Prove the core loop, not the whole tree. v1 = tree UI + research-point accrual/spend + unlock + the
outdated-tech reputation penalty, with only a **handful** of real nodes wired to effects (effects can
be just reputation nudges + cabin-class unlocks for now). The full node inventory below is the
backlog to draw from, not the v1 target. FlightOperations / Sustainability branches are out of v1.
AI-airline adoption is out of v1 (player-only).

## Flagship v1 node — `inflation_indexed_pricing` (user-requested 2026-08-28, "add directly")

**Intent:** while researched, the player's route ticket prices auto-escalate each year by that year's
inflation rate, so nominal fares keep pace and real yield doesn't quietly erode over the decades.
Purely the CPI index — **not** demand-responsive, **not** fuel-linked:
- demand/load-based pricing = `dynamic_pricing_engine` (+ `computerised_yield_management`), later nodes.
- fuel-linked pricing = a separate later node (`fuel_indexed_pricing`, TBD). Note `GetTargetTicketPrice`
  already folds in a clamped `fuelMultiplier` today; that stays as-is for now — the future node is about
  the *player's set price* tracking fuel, the same way this node makes it track inflation.

**Dormant infra it activates (all already in the repo, unused):**
- `AeroDynasty.Core/Assets/InflationData.json` — `{ "inflation_data": { "<year>": <annual %> } }`,
  1946–2099 (real-ish US CPI; flat 3.5% projected from 2027). Already a `<Content>` in the csproj.
- `GameData.cs:50` — `//public Dictionary<int, double> Inflations { get; private set; }`, commented out;
  needs a loader like the other year-keyed maps.
- `Price.calcInflation(double percentage)` — `Amount *= (100 + percentage) / 100.0`. Exists, no callers.

**Built as:** branch `Distribution`, `AvailableDate` 1946-01-01, **`ExpectedDate` = null** (optimisation
lever, not a comfort standard — no lag penalty for skipping it), no prerequisite, `ResearchCost` 400.

**Design questions — resolved as built** (see "As built (v1)" above):
1. *Player-only or whole-economy?* → **whole-economy**: `Route.GetTargetTicketPrice` × `InflationIndex`
   for every airline, so the advisory rate never drifts away from the player's escalating fares. The
   node adds the player's *own* `GetTicketPrice` escalation on top. (Since 2026-12-10 the flat
   $1000/flight, aircraft prices, starting cash and research money follow the index too.)
2. *Cadence* → **annual, each January** (`GameTasks.CalculateInflation` + `ResearchManager` both act on `Month == 1`).
3. *Scope* → every `GetTicketPrice(class)` on the routes of an airline that researched it.

## Research-points economy (design — built in v1, see "As built")

- The player sets a **monthly research budget** (a slider — "how many people assigned to R&D").
- That budget is a recurring **company cost** (shows on the Finance page) and converts to
  **research points** accrued each month (`PointsPerDollar = 0.005`).
- Unlocking a `Technology` **spends research points**, never cash — a cash windfall must not let the
  player buy the whole tree at once.

## Date gates & the "expected date" decay

| Field | Meaning |
|---|---|
| `AvailableDate` | Hard gate. Earliest the tech can be researched. |
| `ExpectedDate` (nullable) | Soft gate. From here on, **not** having it accrues a growing "outdated technology" reputation penalty. Null ⇒ optional forever, never penalised (strategy forks). |
| `matureBy` *(future, not on the model yet)* | The *bonus* for having it fades to 0 here — it becomes table stakes. Keeps late-game reputation from ballooning. |
| `mandatoryFrom` *(future)* | Hard regulatory consequence (fines, lost interline revenue, route access) — separate from the soft reputation ramp. e.g. e-tickets 2008, Stage 3 noise. |

**Decay rule (fuller design, mostly backlog):** have it & `now < expected` → full bonus (+ a temporary
"innovator" boost if adopted well early). `expected ≤ now < matureBy` → bonus decays to 0. Missing it
& `now ≥ expected` → penalty ramps 0 → −maxPenalty over ~3 yrs, then holds; applies to overall and/or
the targeted class; cap the total drag. World events can pull `expected` earlier.

**What v1 actually built:** just the missing-it penalty, as a flat step — `min(1.0, 0.1 × count of
overdue-unresearched nodes)` subtracted from *effective* overall reputation in the demand cascade (the
earned `Rating` is never mutated). No bonus side, no `matureBy`, no ramp, no innovator boost, AI
exempt. The rest is post-v1.

## Requirement types (design vocabulary — v1 built AND-only `RequiredTechnologyIDs`; the rest are backlog)

`RequiresTech` (AND) · `RequiresAnyTech` (OR) · `MinDate` · `RequiresLicense` (supplier contract,
ETOPS/CAT III cert, alliance/bank partner) · `RequiresFleetCapability` (jet / widebody / modern cabin
power, with a `minShare`) · `RequiresHubFacility` (check-in hall, terminal space) · `RequiresCompanySize`
(fleet/revenue/route count) · `MutuallyExclusiveWith` (strategy forks).

## Effect vocabulary (v1 built `UnlocksCabinClass` + `Reputation` + `ClassReputation`; the rest are backlog)

`Reputation` / `ClassReputation` delta · `DemandModifier` · `PricePremiumTolerance` · `SeatDensityModifier`
(slimline +seats, lie-flat −seats) · `OperatingCostModifier` (catering / maintenance / fuel-from-weight /
staff) · `AncillaryRevenue` (enable paid Wi-Fi, buy-on-board, seat selection, duty-free) ·
`DistributionCostModifier` (e-tickets / GDS / NDC) · `RouteCapability` (ETOPS unlocks overwater twins;
long-range unlocks distance) · `ReliabilityModifier` (autoland, predictive maintenance) ·
`TurnaroundModifier` (mobile BP, biometric) · `Compliance` (SAF, noise, CORSIA) ·
`UnlocksCabinClass` (Business / Premium Economy nodes gate whether that cabin can be sold — ties into
`Route.CabinClassAvailability`, the existing `_PeriodModel` placeholder on `Route.cs`).

## Era bands (horizontal axis guidance)

Piston `1946–58` · Early Jet `58–70` · Widebody `70–79` · Deregulation `79–90` · Digital `90–05` ·
Connected `05–15` · Modern `15–26`.

## Brainstormed node inventory (2026-08-28 — content to draw from, not final)

Format: `id` — `available` / `expected` · prereqs · effect sketch. `⚔` = strategy fork (no `expected`,
optional forever).

### Branch: Seating (`TechnologyBranch.Seating`)
- `two_class_cabin` — start · root · baseline Economy + First
- `sleeper_berths` — 1946 · root · First rep +, density −−, obsolete ~1960
- `tourist_economy_fare` — 1952 / 1958 · two_class_cabin · dense Economy, demand + at low yield
- `reclining_economy_seat` — 1958 / 1968 · tourist_economy_fare · Economy rep +
- `adjustable_headrest` — 1965 / 1975 · reclining_economy_seat · Economy rep +
- `first_class_lounge` — 1971 · needs widebody · First rep ++, density −
- `business_class` — 1978 / 1985 · reclining_economy_seat + (widebody OR convertible cabin) · **unlocks Business cabin**, price premium +, density −
- `cradle_recliner_business` — 1985 / 1992 · business_class · Business rep +
- `angled_lie_flat_business` — 1998 / 2005 · cradle_recliner_business · Business rep +, density −
- `full_flat_bed_business` — 2000 / 2010 · angled_lie_flat_business · Business rep ++, density −−, premium +
- `reverse_herringbone_business` — 2010 / 2018 · full_flat_bed_business · Business rep + (all-aisle-access)
- `business_suite_door` — 2017 / 2024 · reverse_herringbone_business · Business rep +
- `premium_economy` — 1991 / 2005 · reclining_economy_seat · **unlocks Premium Economy cabin**
- `dedicated_pe_seat` — 2003 / 2012 · premium_economy · PE rep +
- `first_class_suites` — 2007 / 2015 · full_flat_bed_business · First rep ++
- `private_apartment` — 2014 · first_class_suites + company size · First rep +++, marketing, tiny capacity
- `slimline_economy_seat` — 2010 / 2016 · adjustable_headrest · density +, fuel/weight −, Economy rep − unless paired ↓
- `ergonomic_slimline` — 2015 / 2020 · slimline_economy_seat · negates the comfort hit
- `extra_legroom_rows` ⚔ — 2005 · reclining_economy_seat · ancillary (paid seat selection)
- `basic_economy_fare` ⚔ — 2012 · tourist_economy_fare · ancillary +, Economy rep − ; pairs with buy-on-board

### Branch: Entertainment (`TechnologyBranch.Entertainment` — IFE + connectivity)
- `onboard_reading` — start · root
- `shared_movie_screen` — 1961 / 1970 · onboard_reading · all-class rep +
- `audio_channels` — 1975 / 1983 · shared_movie_screen · rep +
- `overhead_crt_monitors` — 1982 / 1990 · shared_movie_screen · rep +
- `personal_seatback_screen` — 1990 / 2000 · overhead_crt_monitors + fleet power · rep ++
- `avod` — 1998 / 2007 · personal_seatback_screen · rep +
- `large_touchscreen_ife` — 2010 / 2017 · avod · rep +
- `oled_4k_seatback` — 2022 / 2028 · large_touchscreen_ife · rep +
- `bluetooth_audio_seat` — 2021 / 2026 · personal_seatback_screen · rep +
- `stream_to_device_ife` — 2013 / 2020 · overhead_crt_monitors (alt path) · low capex, weight −, rep neutral
- `inseat_telephone` — 1984 · overhead_crt_monitors · biz rep +, obsolete ~2006
- `inseat_laptop_power` — 2001 / 2010 · personal_seatback_screen · Business/First rep +
- `usb_a_charging` — 2011 / 2017 · inseat_laptop_power · rep +
- `usb_c_fast_charging` — 2019 / 2025 · usb_a_charging + modern cabin power (minShare 0.5) · rep +
- `atg_wifi` — 2008 / 2016 · inseat_laptop_power · Business rep +, **ancillary: paid Wi-Fi**
- `ku_band_wifi` — 2011 / 2018 · atg_wifi + satellite bandwidth licence · Wi-Fi over water / long-haul
- `ka_band_wifi` — 2015 / 2022 · ku_band_wifi · rep +
- `free_messaging_tier` — 2018 / 2024 · ku_band_wifi · rep +
- `free_full_wifi` — 2022 / 2028 · ka_band_wifi · rep ++, ancillary −, demand/loyalty +
- `leo_starlink_wifi` — 2023 / 2029 · ka_band_wifi · rep ++, retires older Wi-Fi capex

### Branch: CabinComfort (`TechnologyBranch.CabinComfort`)
- `cabin_heating` — start · root
- `air_conditioning` — 1958 / 1968 · cabin_heating · all-class rep +
- `no_smoking_section` — 1988 / 1998 · air_conditioning · rep + (health)
- `full_smoking_ban` — 1995 / 2000 · no_smoking_section · becomes baseline (`mandatoryFrom` ~2000)
- `quiet_cabin_insulation` — 2000 / 2010 · air_conditioning · rep +
- `led_mood_lighting` — 2005 / 2013 · air_conditioning · rep +
- `hepa_air_filtration` — 2003 / 2021 (expected jumps forward on pandemic event) · air_conditioning · rep +, big protection in health events
- `lower_cabin_altitude` — 2011 / 2019 · modern composite fleet · long-haul rep +, fatigue −
- `dimming_windows` — 2011 / 2019 · modern fleet · rep +
- `antimicrobial_surfaces` — 2021 / 2027 · hepa_air_filtration · rep +

### Branch: Catering (`TechnologyBranch.Catering`)
- `complimentary_water_coffee` — start · root
- `onboard_bar_service` — 1949 / 1958 · root · rep +
- `hot_meal_service` — 1955 / 1963 · onboard_bar_service · all-class rep +
- `multi_course_first_dining` — 1958 / 1968 · hot_meal_service · First rep ++
- `choice_of_entree` — 1970 / 1980 · hot_meal_service · rep +
- `special_dietary_meals` — 1972 / 1985 · hot_meal_service · rep + (inclusion)
- `business_dedicated_menu` — 1980 / 1988 · hot_meal_service + business_class · Business rep +
- `espresso_barista` — 1995 / 2005 · business_dedicated_menu · Business/First rep +
- `celebrity_chef_program` — 1997 / 2008 · espresso_barista + company size · Business/First rep ++, catering cost +
- `dine_on_demand` — 2005 / 2014 · multi_course_first_dining · First/Business rep +
- `onboard_bar_lounge_area` — 2008 · business_dedicated_menu + widebody · Business/First rep +, density −
- `buy_on_board` ⚔ — 2003 · hot_meal_service · Economy rep −, catering cost −−, **ancillary: onboard retail**; mutually exclusive with complimentary-hot-meal upgrades
- `premium_buy_on_board` ⚔ — 2010 · buy_on_board · softens rep hit, ancillary +
- `preorder_meal_app` — 2015 / 2022 · choice_of_entree · waste −, rep +
- `sustainable_catering` — 2019 / 2026 · preorder_meal_app · rep + (green)

### Branch: Distribution (`TechnologyBranch.Distribution` — booking & ticketing, the paper → e-wallet spine)
- `paper_tickets_phone_res` — start · root
- `inflation_indexed_pricing` — 1946 / 1950 · root · **v1 flagship** — auto-escalates the player's ticket prices by annual CPI (not demand, not fuel). See the "Flagship v1 node" section above.
- `electromechanical_reservisor` — 1952 / 1960 · root · overbooking errors −
- `computerised_reservation_system` — 1964 / 1974 · electromechanical_reservisor · capacity mgmt +, booking cost −, demand +
- `travel_agent_gds` — 1978 / 1986 · computerised_reservation_system · reach/demand +, distribution cost + (GDS fees)
- `computerised_yield_management` — 1985 / 1993 · computerised_reservation_system · revenue + (ties to the pricing sim)
- `own_call_centre` — 1982 / 1990 · computerised_reservation_system · distribution cost −
- `airline_website_booking` — 1996 / 2003 · computerised_reservation_system · distribution cost −−, demand +, GDS dependency −
- `electronic_ticket` — 1994 / 2004 · computerised_reservation_system (+ website optional) · `mandatoryFrom 2008` · distribution cost −, rep +; post-2008 laggards lose interline revenue
- `online_seat_selection` — 2000 / 2008 · electronic_ticket · **ancillary revenue**
- `mobile_web_booking` — 2003 / 2010 · airline_website_booking
- `native_app_booking` — 2010 / 2016 · mobile_web_booking · demand +, distribution cost −
- `mobile_boarding_pass` — 2008 / 2014 · electronic_ticket · airport cost −, rep +
- `ewallet_pass` — 2013 / 2020 · mobile_boarding_pass · rep +, loyalty/convenience +
- `dynamic_pricing_engine` — 2012 / 2020 · computerised_yield_management · revenue +
- `fuel_indexed_pricing` — TBD · computerised_yield_management · sibling of `inflation_indexed_pricing` — auto-tracks the player's set price to fuel-price movement (see "Flagship v1 node"). Post-v1.
- `ndc_direct_distribution` — 2015 / 2024 · electronic_ticket + airline_website_booking · distribution cost −, ancillary attach +
- `continuous_ai_pricing` — 2020 / 2028 · dynamic_pricing_engine · revenue +
- `biometric_digital_id` — 2021 / 2029 · ewallet_pass + airport-participation licence · airport friction −, rep +

### Branch: Airport (`TechnologyBranch.Airport` — check-in, boarding, baggage)
- `manual_checkin_counter` — start · root
- `computerised_departure_control` — 1970 / 1980 · root · mishandled bags −, boarding faster
- `barcode_boarding_pass_scan` — 1990 / 1998 · computerised_departure_control · boarding speed +, fraud −
- `self_service_kiosk` — 2000 / 2007 · computerised_departure_control + hub facility · labour cost −, rep +
- `online_checkin` — 2001 / 2008 · computerised_departure_control · labour −, rep +
- `common_use_kiosk` — 2005 / 2013 · self_service_kiosk · cheap kiosk presence at more airports
- `automated_bag_drop` — 2010 / 2018 · self_service_kiosk + hub facility · labour −, throughput +
- `conveyor_bag_sortation` — 1960 / 1970 · root · mishandled −
- `barcode_bag_tags` — 1991 / 2000 · conveyor_bag_sortation · mishandled −−
- `rfid_bag_tags` — 2010 / 2020 · barcode_bag_tags · mishandled −−, rep +
- `realtime_bag_tracking_app` — 2016 / 2023 · rfid_bag_tags + native_app_booking · rep +
- `electronic_bag_tags` — 2013 / 2022 · barcode_bag_tags · labour −, rep +
- `biometric_boarding` — 2017 / 2026 · barcode_boarding_pass_scan + airport-participation licence · turnaround −, rep +
- `automated_boarding_egates` — 2018 / 2027 · biometric_boarding · labour −, turnaround −

### Branch: Loyalty (`TechnologyBranch.Loyalty` — loyalty & ground product)
- `first_class_lounge_ground` — 1946 · needs hub · First rep +
- `special_assistance_program` — 1955 / 1970 · root · rep + (family/accessibility)
- `frequent_flyer_program` — 1981 / 1986 · root · repeat demand +, yield +
- `tiered_elite_status` — 1985 / 1992 · frequent_flyer_program · high-value pax retention +
- `cobranded_credit_card` — 1987 / 1995 · frequent_flyer_program + bank-partner licence · non-ticket revenue +
- `airline_alliance` — 1997 / 2005 · frequent_flyer_program + alliance licence · network demand +, lounge reciprocity
- `points_marketplace` — 2010 / 2018 · tiered_elite_status · engagement +
- `revenue_based_loyalty` — 2015 / 2023 · points_marketplace + data platform · yield +
- `business_class_lounge` — 1980 / 1988 · first_class_lounge_ground + business_class · Business rep +
- `flagship_premium_lounge` — 2000 / 2010 · business_class_lounge + company size · First/Business rep ++
- `arrivals_lounge_showers` — 2005 / 2015 · flagship_premium_lounge · First/Business rep +
- `private_terminal` ⚔ — 2004 · flagship_premium_lounge + company size · First rep +++, marketing
- `fast_track_security` — 2003 / 2012 · airport licence · Business/First rep +, sellable to Economy (ancillary)

### Branch: FlightOperations (`TechnologyBranch.FlightOperations` — optional scope; route access / reliability, not comfort)
- `manual_flight_planning` — start · root
- `ground_based_nav_vor` — 1955 / 1965 · root · reliability +
- `inertial_navigation` — 1970 / 1980 · ground_based_nav_vor · oceanic route accuracy
- `computerised_flight_planning` — 1978 / 1988 · inertial_navigation · fuel burn −, dispatch reliability +
- `cat_iii_autoland` — 1985 / 1995 · computerised_flight_planning · weather cancellations/diversions −−
- `etops_120` — 1985 / 1992 · computerised_flight_planning + regulator licence · **unlocks twin-engine overwater routes**
- `etops_180_plus` — 1988 · etops_120 · longer overwater routings
- `rnav_fms` — 1985 / 1995 · computerised_flight_planning · shorter tracks, fuel −
- `acars_datalink` — 1980 / 1990 · computerised_flight_planning · ops efficiency +
- `rnp_ar_approaches` — 2005 / 2015 · rnav_fms · access to hard airports, weather cancels −
- `electronic_flight_bag` — 2010 / 2018 · acars_datalink · weight −, dispatch efficiency +
- `predictive_maintenance` — 2012 / 2020 · electronic_flight_bag · AOG events −, dispatch reliability +
- `ai_ops_recovery` — 2018 / 2027 · predictive_maintenance · delay propagation −

### Branch: Sustainability (`TechnologyBranch.Sustainability` — optional scope; late-game reputation + regulation)
- `fuel_efficiency_program` — 1990 / 2000 · (opens late) · fuel −
- `stage3_noise_compliance` — 1990 / 2002 · regulator · `mandatoryFrom` — airport access, night slots
- `fuel_hedging_desk` — 1995 · fuel_efficiency_program · fuel-cost volatility − (ties into GlobalModifiers fuel logic)
- `carbon_offset_program` — 2007 / 2016 · fuel_efficiency_program · rep + (green segment)
- `single_use_plastic_reduction` — 2018 / 2024 · carbon_offset_program · rep +
- `paperless_cabin_ops` — 2015 / 2022 · electronic_flight_bag · cost −, rep +
- `electric_gse` — 2016 / 2025 · carbon_offset_program · rep +, airport cost −
- `saf_blending` — 2019 / 2026 (expected accelerates with EU/regulatory events) · fuel_efficiency_program + SAF supply agreement · fuel cost +, rep ++, satisfies ReFuelEU
- `corsia_compliance_reporting` — 2019 / 2024 · regulator · `mandatoryFrom` — avoids penalty
- `contrail_avoidance_routing` — 2024 / 2030 · ai_ops_recovery · rep + (green), tiny fuel +

## Data file shape (illustrative — fuller than v1)

The full design: one file, branches carrying swim-lane metadata (name, colour, lane), nodes carrying
layout `column`/`row`, prerequisites, the date gates, a cost block, and an effects block. **v1 omits
the `Branches` array** (enum + colour map in the view) **and the `Adoption`/`LagPenalty` blocks** — it
loads `Column`/`Row`, `RequiredTechnologyIDs`, `AvailableDate`, `ExpectedDate`, `ResearchCost`, and a
minimal `Effects` list (`UnlocksCabinClass`, `ClassReputation`/`Reputation`). Illustrative (JSON form):

```jsonc
{
  "Branches": [
    { "ID": "seating", "Name": "Seating & Class Product", "Color": "#4E79A7", "Lane": 0 }
    // ...
  ],
  "Technologies": [
    {
      "ID": "business_class",
      "Branch": "Seating",
      "Name": "Business Class",
      "Description": "A dedicated mid-tier cabin between Economy and First.",
      "Column": 6, "Row": 1,
      "RequiredTechnologyIDs": ["reclining_economy_seat"],
      "AvailableDate": "1978-01-01",
      "ExpectedDate": "1985-01-01",
      "ResearchCost": 1200,
      "Effects": [
        { "Type": "UnlocksCabinClass", "Class": "Business" },
        { "Type": "ClassReputation", "Class": "Business", "Bonus": 0.4 }
      ]
    }
  ]
}
```

## Related hooks in the codebase

- **Cabin unlocks (v1):** `Airline.UnlockedCabinClasses` gates which classes a route may sell;
  `Route.SetClassEnabled` refuses a non-Economy class the owner hasn't unlocked, and the Edit Route
  popup disables the checkbox for locked classes. The older `Route.CabinClassAvailability`
  (`_PeriodModel` placeholder for "technology-unlock-by-year") is **not** what v1 uses — a future pass
  could route through it instead of the `HashSet` + guard.
- `Rating` + `Airline.OverallReputation` / `GetReputation(CabinClass)` — what tech reputation effects
  nudge (mutated once at unlock). The outdated-tech drag is applied as a *separate* live subtraction
  in the demand cascade, not a `Rating` mutation — so full `base + Σbonus − Σpenalty` decomposition is
  still unbuilt.

## Decisions locked

- **Data format:** JSON (`TechnologyData.json`), `GameData` loader, existing `JsonDocument` pattern
  (user first asked for XML; JSON chosen to avoid a second parsing approach).
- **v1 scope:** thinnest slice — the loop + a handful of nodes; effect types limited to cabin unlock +
  reputation bump.
- **Every airline** can research and takes the outdated-tech drag (changed 2026-12-10; v1 was
  player-only).
- **Research state** = `Airline.ResearchedTechnologyIDs`, nowhere else.
- **Reputation effects** mutate the stored `Rating` once at unlock, never re-applied on load.
- **Outdated-tech drag** = flat "effective score" subtraction in the cascade, not a full reputation
  decomposition.
- **Monthly research charge** via `addCash(budget * -1)` (not `SubtractCash`, which throws when broke).
- **`inflation_indexed_pricing`** has no `ExpectedDate` (no lag penalty); the world's `InflationIndex`
  scales `GetTargetTicketPrice` for everyone.

## Still open (revisit after v1)

- Effect-model depth beyond reputation nudges + cabin-class unlocks (seat density, ancillary revenue,
  route capability, compliance).
- Full reputation decomposition (`base + Σ(tech bonuses) − Σ(lag penalties, capped)`) — v1 uses the
  flat effective-score drag instead; the earned `Rating` is never mutated by the *drag*.
- Migrating `RouteStatistics`/`RouteStatisticsPeriod` onto the generalised `HistorySeries` model —
  deliberate later step, not v1.
- Should cabin-unlock nodes (`first_class_service`, `business_class`) carry an `ExpectedDate` penalty
  at all? A carrier that deliberately skips a premium cabin eats a permanent small drag for it.
- Bug #37 (outdated-tech drag read race) — cheap hoist fix pending.
- Competitor airlines still need to decide a research budget and what to unlock (competitor module).
  Until they do, their fares do not follow inflation.
- Cash cost layers on tech beyond research points (from the original brainstorm, deferred): one-time
  `adoptionCost` (systems + training + certification), `perAircraftCost` + retrofit `downtimeDays`
  (Wi-Fi installs, seat swaps — new deliveries can come factory-fitted), and `recurringCost` (annual:
  satellite bandwidth, content licensing, lounge leases; negative = net saving vs what it replaces).
  v1 gates unlocks on research points only.
- "Innovator" temporary reputation bonus for adopting a node well before its `ExpectedDate`, and the
  `MandatoryPenalty` detail for `mandatoryFrom` breaches (lost interline revenue / route access, e.g.
  paper tickets post-2008) — designed in the decay section, not wired in v1.
