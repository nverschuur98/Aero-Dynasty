---
title: Flight cost system - data research
scope: Data and balancing inputs for the new flight cost system (research only, nothing implemented)
status: RESEARCH 2026-12-10. Value sheet and production end years entered in ManufacturerData.json the same day (flight_costs_plan.md phase 4); sections 1 and 2 describe the data before that.
---

# Flight cost system: data research

Data for [flight_costs_plan.md](flight_costs_plan.md), which was written in a parallel session while this research ran. The plan fixes the design (eight categories, base amounts in **1946 dollars**, curves relative to **1946**, `MaximumTakeoffWeight` / `FlightCrew` / `CabinCrew` per aircraft). This document supplies sourced values and a check on the plan's estimates; section 8b converts the findings into the plan's terms. Today a leg costs fuel plus a flat $1,000 in 1946 money, indexed to inflation.

**Start with the value sheet below.** Open for phase 8: the plan's rates are far above the historical ones (section 8b).

## How to read this

| Mark | Meaning |
|---|---|
| **High** | Read in the text of the cited page or report |
| **Medium** | Read only through the fetch or search tool's own summary of the page, or the source describes a different variant |
| **Low** | Estimate. Not stated by a source |
| **NV** | Not verified. No source found |

For modifiers and rates: **F** = historical fact from a source, **D** = estimate derived from facts (arithmetic shown), **G** = game balancing recommendation.

Aircraft figures come from English Wikipedia (one secondary source per value, not cross-checked), so "High" means "the page says this", not "certified". The FAA type certificate data sheets would be the primary source for US types; they were not consulted. Report text for [C1], [C2], [C3] was extracted from PDF; [C2] and [C3] are scans, so their tables carry OCR risk.

## Value sheet (approved 2026-12-10)

Crew counts are **period airline practice** (decided by the user 2026-12-10). One number per aircraft for typical service. No mark = from a source for this type; \* = derived (another variant, or total crew minus cockpit crew); ? = estimate.

| # | Aircraft | MTOW kg | Flight crew | Cabin crew |
|---|---|---|---|---|
| 1 | Boeing 377 | 67132 | 4 | 3 |
| 2 | Boeing 314 | 38102 | 8 | 2 |
| 3 | Boeing 307 | 20412 | 3 | 2 |
| 4 | Boeing 247 | 6192 | 2 | 1 |
| 5 | DC-3 | 11431 | 2 | 1? |
| 6 | DC-3C | 11431? | 2? | 1? |
| 7 | DC-3T (cargo) | 14061? | 2? | 0 |
| 8 | DC-4 (C-54) | 33112\* | 4 | 2? |
| 9 | DC-4-1009 | 33112 | 4 | 2? |
| 10 | DC-6A (cargo) | 48625 | 3 | 0 |
| 11 | DC-6B | 48534 | 3 | 4? |
| 12 | DC-6C | 48625? | 3 | 4? |
| 13 | DC-2 | 8419 | 2 | 1\* |
| 14 | DC-1 | 7938 | 2 | 1 |
| 15 | DC-5 | 9072 | 2\* | 1\* |
| 16 | DC-6 | 44090 | 3 | 3? |
| 17 | Super DC-3 | 14061\* | 2? | 1? |
| 18 | DC-7 | 55430 | 3 | 4\* |
| 19 | L-10 Electra | 4581 | 2 | 0? |
| 20 | L-12 Electra Junior | 3924 | 2 | 0? |
| 21 | L-049 Constellation | 39122 | 4 | 3 |
| 22 | L-1049 Super Constellation | 54431 | 5 | 4? |
| 23 | Lodestar | 9525\* | 2\* | 1\* |
| 24 | C-46 (cargo) | 20412 | 2? | 0 |
| 25 | CV-340 | 21320 | 2 | 2 |
| 26 | CV-440 | 22544 | 2 | 2\* |
| 27 | Avro York | 29484 | 4 | 1\* |
| 28 | Viking 1B | 15422 | 3 | 1? |
| 29 | Viscount 700 | 27216\* | 2 | 2? |
| 30 | Bristol 170 (cargo) | 19958 | 2 | 0 |
| 31 | Britannia | 83915 | 4? | 4\* |
| 32 | Fokker F.XII | 7251 | 2 | 1? |
| 33 | Fokker F27 | 19773 | 2 | 2? |
| 34 | Ju 52/3m | 10500\* | 2 | 1\* |
| 35 | SM.95 | 21655 | 4\* | 1\* |
| 36 | Languedoc | 20577 | 4\* | 1\* |
| 37 | Caravelle | 43500 | 3 | 3\* |
| 38 | Br.763 | 50000 | 3 | 4? |
| 39 | Hermes IV | 37195 | 5 | 3\* |
| 40 | Sandringham | 27216 | 4? | 2\* |
| 41 | Il-14 | 18000 | 4 | 1 |
| 42 | Tu-104 | 78100\* | 5 | 3\* |

## 1. Existing relevant data in the repository

**Per aircraft** (`Core/Assets/ManufacturerData.json`, 42 models):

| Field | Loaded by the game | Use for costs |
|---|---|---|
| `AircraftType`, `EngineType` | yes | cargo vs passenger, piston / turboprop / jet factors |
| `CruisingSpeed` | yes | block time per leg |
| `maxPax`, `maxCargo` | yes | cabin crew, handling, catering |
| `maxRange`, `minRunwayLength` | yes | no direct use |
| `FuelConsumptionRate` (L/km) | yes | fuel cost (already used) |
| `Price` | yes | ownership, insurance |
| `OperatingCostRate` | yes | 0 for all 42, never used |
| `Period.From` / `To` | yes | game availability. **`To` is not the production end year** |
| `TotalBuilt`, `Nickname` | **no** (JSON only) | rarity / spare-parts factor |

**World data:** `GlobalData.json` (yearly fuel price and passengers), `InflationData.json` (yearly CPI %), `GlobalModifiers.InflationIndex` (price level relative to 1946, seeded at New Game since 2026-12-10; `GetPriceLevel(rates, year)`).

**Not present anywhere:** MTOW, empty weight, landing weight, engine count, flight crew, cabin crew, production end year, any crew / maintenance / fee / handling / catering rate, aircraft ownership cost, airport or navigation charge.

`maxPax`, `EngineType` and `CruisingSpeed` were reused below and not researched again.

| # | Aircraft | Type | Engine | Pax | Cargo kg | Game period | TotalBuilt |
|---|---|---|---|---|---|---|---|
| 1 | Boeing 377 Stratocruiser | Pax | Prop | 84 | 15200 | 1947-1963 | 56 |
| 2 | Boeing 314 Clipper | Pax | Prop | 74 | 0 | 1939-1951 | 12 |
| 3 | Boeing 307 Stratoliner | Pax | Prop | 33 | 2000 | 1938-1970 | 10 |
| 4 | Boeing 247 | Pax | Prop | 10 | 800 | 1933-1952 | 75 |
| 5 | Douglas DC-3 | Pax | Prop | 32 | 0 | 1935-1960 | 16000 |
| 6 | Douglas DC-3C | Pax | Prop | 32 | 0 | 1946-1965 | 2500 |
| 7 | Douglas DC-3T | Cargo | Prop | 0 | 4536 | 1945-1975 | 1500 |
| 8 | Douglas DC-4 (C-54) | Pax | Prop | 50 | 0 | 1945-1958 | 1245 |
| 9 | Douglas DC-4-1009 | Pax | Prop | 50 | 0 | 1946-1958 | 79 |
| 10 | Douglas DC-6A | Cargo | Prop | 0 | 13000 | 1951-1970 | 240 |
| 11 | Douglas DC-6B | Pax | Prop | 102 | 0 | 1951-1970 | 288 |
| 12 | Douglas DC-6C | Pax | Prop | 102 | 15000 | 1951-1980 | 90 |
| 13 | Douglas DC-2 | Pax | Prop | 14 | 0 | 1934-1955 | 198 |
| 14 | Douglas DC-1 | Pax | Prop | 12 | 0 | 1933-1941 | 1 |
| 15 | Douglas DC-5 | Pax | Prop | 22 | 0 | 1939-1949 | 12 |
| 16 | Douglas DC-6 | Pax | Prop | 68 | 0 | 1946-1972 | 175 |
| 17 | Douglas Super DC-3 | Pax | Prop | 30 | 0 | 1949-1970 | 105 |
| 18 | Douglas DC-7 | Pax | Prop | 95 | 0 | 1953-1975 | 338 |
| 19 | Lockheed L-10 Electra | Pax | Prop | 10 | 0 | 1934-1947 | 149 |
| 20 | Lockheed L-12 Electra Junior | Pax | Prop | 5 | 0 | 1936-1950 | 130 |
| 21 | Lockheed L-049 Constellation | Pax | Prop | 69 | 0 | 1946-1961 | 88 |
| 22 | Lockheed L-1049 Super Constellation | Pax | Prop | 95 | 0 | 1952-1972 | 579 |
| 23 | Lockheed Model 18 Lodestar | Pax | Prop | 17 | 0 | 1939-1962 | 625 |
| 24 | Curtiss C-46 Commando | Cargo | Prop | 0 | 6800 | 1945-1985 | 3181 |
| 25 | Convair CV-340 | Pax | Prop | 44 | 0 | 1952-1975 | 209 |
| 26 | Convair CV-440 Metropolitan | Pax | Prop | 52 | 0 | 1955-1980 | 199 |
| 27 | Avro York C.1 | Pax | Prop | 24 | 9000 | 1942-1964 | 258 |
| 28 | Vickers VC.1 Viking 1B | Pax | Prop | 24 | 0 | 1945-1965 | 163 |
| 29 | Vickers Viscount 700 | Pax | TurboProp | 53 | 0 | 1953-1980 | 445 |
| 30 | Bristol Type 170 Freighter Mk 1 | Cargo | Prop | 0 | 4500 | 1945-1980 | 214 |
| 31 | Bristol Britannia | Pax | TurboProp | 110 | 0 | 1957-1975 | 85 |
| 32 | Fokker F.XII | Pax | Prop | 16 | 544 | 1931-1940 | 21 |
| 33 | Fokker F27 Friendship | Pax | TurboProp | 48 | 0 | 1955-1990 | 791 |
| 34 | Junkers Ju 52/3m | Pax | Prop | 17 | 1500 | 1932-1970 | 4845 |
| 35 | Savoia-Marchetti SM.95 | Pax | Prop | 24 | 0 | 1946-1952 | 12 |
| 36 | SNCASE SE.161 Languedoc | Pax | Prop | 33 | 0 | 1946-1960 | 100 |
| 37 | Sud Aviation Caravelle | Pax | Jet | 80 | 0 | 1955-1985 | 282 |
| 38 | Breguet 763 Deux-Ponts | Pax | Prop | 107 | 0 | 1953-1972 | 20 |
| 39 | Handley Page Hermes IV | Pax | Prop | 63 | 0 | 1950-1964 | 29 |
| 40 | Short S.25 Sandringham | Pax | Prop | 30 | 0 | 1945-1975 | 27 |
| 41 | Ilyushin Il-14 | Pax | Prop | 32 | 0 | 1954-1975 | 1450 |
| 42 | Tupolev Tu-104 | Pax | Jet | 70 | 0 | 1955-1980 | 201 |

## 2. Missing data required

Four new values per aircraft: **MTOW (kg)**, **flight crew**, **minimum cabin crew**, **production end year**. Adding them to JSON and the model is a schema change and needs approval ([rules/proposals.md](../rules/proposals.md)).

Optional, and useful if the formulas in section 7 are adopted: maximum landing weight (landing fees; 0.9 x MTOW is a workable stand-in, G), operating empty weight and engine count (maintenance).

## 3. MTOW

kg. "Gross weight" on a page is taken as MTOW. Source column refers to section 9.

| # | Aircraft | MTOW kg | Variant the figure describes | Confidence | Source |
|---|---|---|---|---|---|
| 1 | B377 | 67132 | 377 | High | W1 |
| 2 | B314 | 38102 | 314A | Medium | W2 |
| 3 | B307 | 20412 | SA-307B; raised to about 24000 post-war | Medium | W3 |
| 4 | B247 | 6192 | 247D | Medium | W4 |
| 5 | DC-3 | 11431 | DC-3A-S1C3G, gross weight (no separate MTOW line) | High | W5 |
| 6 | DC-3C | 11431 | assumed equal to DC-3 | Low | W5 |
| 7 | DC-3T | 14061 | taken from the military C-47B | Low | W6 |
| 8 | DC-4 (C-54) | 33112 | C-54G | Medium | W8 |
| 9 | DC-4-1009 | 33112 | DC-4-1009 | High | W7 |
| 10 | DC-6A | 48625 | 107,200 lb | Medium | W11 |
| 11 | DC-6B | 48534 | DC-6B-1225A, 107,000 lb | High | W11 |
| 12 | DC-6C | 48625 | not stated; assumed as DC-6A | Low | W11 |
| 13 | DC-2 | 8419 | variant not named | Medium | W9 |
| 14 | DC-1 | 7938 | prototype | High | W10 |
| 15 | DC-5 | 9072 | variant not named | High | W12 |
| 16 | DC-6 | 44090 | DC-6-1159, 97,200 lb | High | W11 |
| 17 | Super DC-3 | 14061 | R4D-8 (naval conversion) | Medium | W13 |
| 18 | DC-7 | 55430 | first DC-7 | High | D1 |
| 19 | L-10 | 4581 | 10A | Medium | W15 |
| 20 | L-12 | 3924 | 12A | Medium | W16 |
| 21 | L-049 | 39122 | L-049 | High | W17 |
| 22 | L-1049 | 54431 | L-1049C | High | W18 |
| 23 | Lodestar | 9525 | military C-60A | Medium | W19 |
| 24 | C-46 | 20412 | C-46A; overload 22500 | Medium | W20 |
| 25 | CV-340 | 21320 | article's general table (CV-340 to 640) | High | D3 |
| 26 | CV-440 | 22544 | 49,700 lb | High | W21 |
| 27 | York | 29484 | variant not named | Medium | W22 |
| 28 | Viking 1B | 15422 | 1B | Medium | W23 |
| 29 | Viscount 700 | 27216 | V.724; V.701 is 24000, V.745 29256 | Medium | D2 |
| 30 | Bristol 170 | 19958 | "all marks" | Medium | W25 |
| 31 | Britannia | 83915 | Series 310 | High | W26 |
| 32 | F.XII | 7251 | only weight given | High | W27 |
| 33 | F27 | 19773 | variant not named | High | W28 |
| 34 | Ju 52 | 10500 | military g3e; civil airliners were probably lighter | Medium | W29 |
| 35 | SM.95 | 21655 | variant not named | High | W30 |
| 36 | Languedoc | 20577 | SE.161/1 | High | W31 |
| 37 | Caravelle | 43500 | Caravelle I (80 seats, as in game); family up to 58000 | Medium | W32 |
| 38 | Br.763 | 50000 | Br.763 | High | W33 |
| 39 | Hermes IV | 37195 | IV | High | W34 |
| 40 | Sandringham | 27216 | Sandringham 5 | High | W35 |
| 41 | Il-14 | 18000 | Il-14M | High | W36 |
| 42 | Tu-104 | 78100 | Tu-104B (100 seats); the game's 70-seat model is the 104A, probably a little lighter | Medium | W37 |

## 4. Flight crew

Cockpit crew only (pilots, flight engineer, navigator, radio officer). "Proposed" is what to enter.

**Rule used as a check (F, [R2]):** a US type certificated before 2 January 1964 with MTOW over 80,000 lb (36,287 kg) needs a flight engineer. [R3] sets a minimum of two pilots. These are the 1964-65 codification; the 1940s-50s Civil Air Regulations were not read. Navigators and radio officers depended on the route, not only the type, so long overwater values overstate the crew on short European sectors.

| # | Aircraft | Proposed | What the source says | Confidence |
|---|---|---|---|---|
| 1 | B377 | 4 | captain, first officer, engineer, navigator | High |
| 2 | B314 | 8 | normal crew of 10, two of them stewards | High |
| 3 | B307 | 3 | 2 pilots + engineer; navigator optional | High |
| 4 | B247 | 2 | pilot and copilot (plus a steward) | High |
| 5 | DC-3 | 2 | "two" | High |
| 6 | DC-3C | 2 | as DC-3 | Low |
| 7 | DC-3T | 2 | military C-47 flew with 4; civil freight assumed 2 | Low |
| 8 | DC-4 (C-54) | 4 | "four" (military) | Medium |
| 9 | DC-4-1009 | 4 | "Crew: 4" | High |
| 10 | DC-6A | 3 | "three to four" for the family; engineer by rule | Medium |
| 11 | DC-6B | 3 | same | Medium |
| 12 | DC-6C | 3 | same | Medium |
| 13 | DC-2 | 2 | "two-three" (probably includes a steward) | Medium |
| 14 | DC-1 | 2 | "2 pilots" | High |
| 15 | DC-5 | 2 | 3 in total, one assumed steward | Medium |
| 16 | DC-6 | 3 | "three to four"; engineer by rule | Medium |
| 17 | Super DC-3 | 2 | page gives 4 for the naval version; civil assumed 2 | Low |
| 18 | DC-7 | 3 | DC-7C has 5; domestic DC-7 assumed 3 | Low |
| 19 | L-10 | 2 | "2" | Medium |
| 20 | L-12 | 2 | "2" | Medium |
| 21 | L-049 | 4 | "4 Pilots and 2 to 4 Flight Attendants" | High |
| 22 | L-1049 | 5 | pilot, copilot, navigator, engineer, radio | High |
| 23 | Lodestar | 2 | 3 in total, one assumed steward | Medium |
| 24 | C-46 | 2 | "4 or 5" military; civil assumed 2 | Low |
| 25 | CV-340 | 2 | "2 pilots, 2 flight attendants" | High |
| 26 | CV-440 | 2 | same | Medium |
| 27 | York | 4 | 2 pilots, navigator, wireless operator (+ steward) | Medium |
| 28 | Viking | 3 | "Besatzung 3" | Medium |
| 29 | Viscount | 2 | "2 pilots" (given for Type 810) | Medium |
| 30 | Bristol 170 | 2 | "two-man crew", room for a third | High |
| 31 | Britannia | 4 | "4-7" total; cockpit split assumed | Low |
| 32 | F.XII | 2 | "2" | High |
| 33 | F27 | 2 | "2 or 3" | Medium |
| 34 | Ju 52 | 2 | "two" | Medium |
| 35 | SM.95 | 4 | 5 aboard in service, one assumed cabin | Medium |
| 36 | Languedoc | 4 | 5 in total, one assumed cabin | Medium |
| 37 | Caravelle | 3 | "2 or 3" | Medium |
| 38 | Br.763 | 3 | three-crew flight deck (earlier four) | High |
| 39 | Hermes IV | 5 | "Five flight crew, plus cabin crew" | High |
| 40 | Sandringham | 4 | "5", assumed to include a steward | Low |
| 41 | Il-14 | 4 | "4", flight attendant listed separately | Medium |
| 42 | Tu-104 | 5 | pilot, copilot, navigator, radio operator, engineer | High |

## 5. Cabin crew (period practice)

Values are in the value sheet. Very few airline-service figures exist in the sources read, so most are derived or estimated.

- **From a source:** B314 two stewards [W2]; B307 two [W3]; B247 one [W4]; DC-1 one (Douglas's design, W10); B377 "2-3" [W1]; L-049 "2 to 4" [W17]; DC-7 four (given for the 7C) [W14]; CV-340 two [D3]; Il-14 one [W36]; cargo types none.
- **Derived (total crew minus cockpit):** DC-2, DC-5, Lodestar [W9, W12, W19]; York [D4]; Ju 52 [W29, D5]; SM.95 [D6]; Languedoc [D7]; Caravelle (accident crew lists, 5-9 aboard) [D8]; Britannia (BOAC 1960, 9 aboard) [D9]; Hermes (BOAC 1952, 8 aboard) [D10]; Sandringham (1947 and 1950, 7-8 aboard) [D11]; Tu-104 (8-10 aboard, 5 cockpit) [D12].
- **Estimated:** the rest, with one rule that agrees with the sourced values: up to 10 seats none (the 247 is the exception), 11-35 seats 1, 36-60 seats 2, 61-89 seats 3, 90 or more 4.

The legal minimum (1965 US rule [R1]) is lower for most types and is not used.

**Decided by the user 2026-12-10:** the field is `CabinCrew`; the game treats 0 as no service and must always allow -1 / +1 for worse / better service (see flight_costs_plan.md).

## 6. Production end year

| # | Aircraft | End year | Note | Confidence | Source |
|---|---|---|---|---|---|
| 1 | B377 | 1950 | last delivery May 1950 | High | W1 |
| 2 | B314 | 1941 | infobox; delivery text points to an earlier year | Medium | W2 |
| 3 | B307 | 1940 | inferred from last delivery, June 1940 | Medium | W3 |
| 4 | B247 | **NV** | | NV | W4 |
| 5 | DC-3 | 1943 | civil production; infobox also says 1942 and 1950 | Medium | W5 |
| 6 | DC-3C | **NV** | mostly conversions of war surplus | NV | W5 |
| 7 | DC-3T | **NV** | game designation; no matching variant found | NV | W5 |
| 8 | DC-4 (C-54) | 1947 | | High | W8 |
| 9 | DC-4-1009 | 1947 | August 1947 | High | W7 |
| 10-12, 16 | DC-6, 6A, 6B, 6C | 1958 | series end; per variant not stated | Medium | W11 |
| 13 | DC-2 | 1939 | | High | W9 |
| 14 | DC-1 | 1933 | single airframe, first flown July 1933 | High | W10 |
| 15 | DC-5 | **NV** | | NV | W12 |
| 17 | Super DC-3 | **NV** | conversions | NV | W13 |
| 18 | DC-7 | 1958 | series end | High | W14 |
| 19 | L-10 | **NV** | | NV | W15 |
| 20 | L-12 | 1941 | | High | W16 |
| 21 | L-049 | 1946 | | High | W17 |
| 22 | L-1049 | 1958 | | High | W18 |
| 23 | Lodestar | **NV** | | NV | W19 |
| 24 | C-46 | 1945 | | High | W20 |
| 25 | CV-340 | **NV** | | NV | W21 |
| 26 | CV-440 | **NV** | the page's "1947-1954" cannot cover it: the game dates the type from 1955 | NV | W21 |
| 27 | York | 1948 | last aircraft April 1948 | High | W22 |
| 28 | Viking | 1948 | civil Viking; infobox says 1954 | Medium | W23 |
| 29 | Viscount | 1963 | summary text says 1964 | Medium | W24 |
| 30 | Bristol 170 | 1958 | | High | W25 |
| 31 | Britannia | 1960 | | High | W26 |
| 32 | F.XII | **NV** | | NV | W27 |
| 33 | F27 | 1987 | Fokker; US licence production ended 1973 | High | W28 |
| 34 | Ju 52 | 1952 | Spain; France 1947, Germany 1944 | High | W29 |
| 35 | SM.95 | 1949 | | High | W30 |
| 36 | Languedoc | 1948 | | High | W31 |
| 37 | Caravelle | 1972 | | High | W32 |
| 38 | Br.763 | **NV** | in service 1953-1972 | NV | W33 |
| 39 | Hermes | 1951 | type-wide | Medium | W34 |
| 40 | Sandringham | **NV** | conversions of Sunderlands | NV | W35 |
| 41 | Il-14 | 1960 | including East German and Czech licence builds | High | W36 |
| 42 | Tu-104 | 1960 | | High | W37 |

**This differs from the plan.** Its `productionFactor` starts when `date > model.EndDate`, which is the game's `Period.To`. That is often much later than the real end of production (DC-3: 1960 against 1943; Constellation L-049: 1961 against 1946; DC-6: 1972 against 1958). Using real years needs a `ProductionEndYear` field; keeping `Period.To` needs no data but delays the surcharge.

**Entered 2026-12-10** as `ProductionEndYear` (user's choice over `Period.To`). The **NV** types use `Period.From` + 5, and the data file does not mark them: B247 1938, DC-3C 1951, DC-3T 1950, DC-5 1944, Super DC-3 1954, L-10 1939, Lodestar 1944, CV-340 1957, CV-440 1960, F.XII 1936, Br.763 1958, Sandringham 1950.

**G:** if production end only drives "spare parts get expensive after production stops", an unverified year can be stood in for by `Period.From + 5`. Keep such values marked in the data.

### 6b. Other facts useful for cost modelling

All F (as stated by the page); none is a rate.

| Aircraft | Fact | Possible use |
|---|---|---|
| B377 | poor reliability, high R-4360 maintenance and fuel cost; United's 1950 direct operating cost $2.46 per mile [W1] | high maintenance factor; calibration point |
| DC-7, L-1049, L-049 | Wright R-3350 reliability problems, frequent in-flight engine failures [W14, W17] | high maintenance factor |
| DC-6 / 6B | simple, economical engines; 6B praised for reliability and economy [W11] | low factor |
| DC-3 | rugged, reliable, economical [W5] | low factor |
| C-46 | "maintenance nightmare" in military service [W20] | high factor |
| Languedoc | very short time between overhauls, unreliable [W31] | high factor |
| Tu-104 | unreliable, heavy [W37] | high factor |
| Viscount | operating costs lower than many rivals [W24] | low factor |
| CV-340 | reputation for reliability and profitability [W21] | low factor |
| Caravelle | low accident rate, lower insurance premiums [W32] | insurance |
| Il-14 | rugged and reliable [W36] | low factor |
| F27 | more reliable than the DC-3 it replaced [W28] | low factor |
| Pressurisation | civil DC-4 and SM.95 were unpressurised [W7, W30] | comfort, not cost |

**G:** one `MaintenanceFactor` per aircraft (0.8 good, 1.0 normal, 1.35 troublesome) would carry all of this with a single number.

## 7. Historical cost trends

### 7.1 Facts: cost structure

**US domestic trunk airlines, 1970, % of total operating cost** [C2, Table 2]. Reconstructed from a scan; the group subtotals add up, single lines are less certain (Medium).

| Item | % |
|---|---|
| Flight crew | 13.5 |
| Fuel and oil | 13.0 |
| Flight maintenance (airframe 4.6, engines 4.4, overhead 6.5) | 15.5 |
| Aircraft ownership | 13.6 |
| Reservations and sales | 8.3 |
| Traffic servicing | 8.2 |
| Aircraft servicing (of which landing fees about 2.0) | 7.3 |
| Passenger flight service (cabin crew, food) | about 10.2 |
| Advertising, administration, ground property | about 10.1 |

**World scheduled airlines, % of operating expenses** [C4, Table 5-5; 1993 from C5, Table 18] (High):

| Item | 1988 | 1993 | 1998 |
|---|---|---|---|
| Flight crew | 6.7 | 7.4 | 8.0 |
| Fuel and oil | 13.3 | 12.0 | 10.4 |
| Maintenance and overhaul | 11.6 | 10.1 | 11.1 |
| Depreciation | 7.9 | 7.0 | 6.5 |
| Landing and airport charges | 3.8 | 4.1 | 4.4 |
| En-route charges | 1.6 | 2.4 | 3.0 |
| Station expenses (handling) | 12.7 | 10.8 | 10.4 |
| Passenger services (cabin crew, food) | 10.2 | 10.5 | 10.7 |
| Ticketing, sales, promotion | 17.4 | 16.4 | 14.3 |
| General and other | 9.5 | 12.2 | 12.6 |

The two tables use different definitions and populations. Compare within a table, not across.

### 7.2 Facts: changes over time

| Category | Fact | Source |
|---|---|---|
| Unit cost, all | US operating cost fell from 30c per available ton-mile (1959) to 19.5c (1968) with jets | C3 |
| Labour | share of US operating expense 46.2% (1958), 42.6% (1963), 45.6% (1970), 34.9% (1984) | C3, C6 |
| Labour | cost per employee +69% from 1967 to 1973 | C3 |
| Labour | per employee, inflation-adjusted: +2.7% a year 1973-78, -0.96% a year 1978-84 | C6 |
| Labour | early 1960s wage rises 4-5% a year | C3 |
| Flight crew | B727-100, 1969: $144.91 of $564.46 per block hour (fuel 138.72, maintenance 158.45) | C2, Table 4 |
| Cabin crew | no productivity gain in the decade to the mid-1970s; ratios fixed by safety rules | C3 |
| Cabin crew | flight attendant pay fell 11-18% in the 1980s (search summary, page not opened) | C9 |
| Maintenance | DC-8 / 707 airframe overhaul interval 2,500 h (1959) to about 18,000 h (mid-1970s) | C3 |
| Maintenance | the first model of a type has high defect rates; engine maintenance may halve as it matures | C3 |
| Airport fees | landing cost per landing more than tripled 1962-71, seats per aircraft +50% | C3 |
| Airport fees | UK raised landing fees by one third in 1961 to move cost from taxpayers to users (search summary) | C10 |
| Airport fees | US per-passenger fees of $0.50-1 appeared late 1960s, upheld 1972 (search summary) | C11 |
| Navigation | EUROCONTROL joint route charges start 1971; formula uses weight and distance | C7 |
| Navigation | share of cost recovered: 15% (1971), 30% (1973), 60% (1975), 100% (1981) (search summary) | C8 |
| Handling | US, late 1970: traffic servicing $4.80 per originating passenger; aircraft departure cost $178.30 including landing fee | C2 |
| Catering | US food spend per passenger $5.92 (1992), about $4.79 (before 2001), $3.39 (2006) (search summaries) | C12 |

**Gap:** no category breakdown was found for the 1940s or 1950s. Everything proposed for those decades is extrapolation.

### 7.3 Facts: ready-made estimating formulas (US, 1999 dollars) [C1]

These give the **base values** the modifiers act on. Weights in pounds, BH = block hours.

| Cost | Formula | Notes |
|---|---|---|
| Flight crew | `AF x K x MTOW^0.40 x BH` | K 2.75 regional, 5.25 domestic two-crew, 6.50 three-crew or long haul. AF airline factor, average 0.80. Industry mean about $640 per BH |
| Flight attendants | $55,500 per attendant per year; about 1,200 block hours worked a year | about $46 per attendant per BH (D) |
| Passenger service total | `1.6 x flight attendant cost` | so food and other = 0.6 x cabin crew cost |
| Landing fees | `0.00147 x ST x RF x MLW` per departure | ST passenger 1.0, cargo 0.89. RF domestic 1.0, Latin America 1.64, Atlantic 2.36, Pacific 4.28 |
| Maintenance | airframe and engine power laws in empty weight, thrust, flight hours, departures, fleet size | factors: turboprop 1.2644 vs turbofan 1.0; cargo 1.3252; aircraft generation 1.0 (earliest) down to 0.35; airframe exponent on weight 0.72 |
| Insurance | `0.0056 x purchase price` per year | hull only |
| Lease | `0.0835 x purchase price` per year | |

The ATA direct operating cost method (1944, last updated 1967) is the period-correct alternative [C1]. Its formulas were not retrieved.

**G, simplified maintenance:** `cost per BH = k x (MTOW in tonnes)^0.7 x MaintenanceFactor x era modifier`, with `k` set by play-testing. The full formula needs data the game does not have.

## 8. Proposed historical modifier tables

Meaning: **real (inflation-free) unit price compared with the 1990s = 1.00.** The engine would compute `base value (1999 $) x modifier(year) x price level`. The modifiers must never include inflation, or it is counted twice.

| Category | 1940s | 1950s | 1960s | 1970s | 1980s | 1990s | 2000s | Kind |
|---|---|---|---|---|---|---|---|---|
| Flight crew pay | 0.40 | 0.50 | 0.70 | 1.00 | 1.00 | 1.00 | 0.95 | D 1960s-80s, G other |
| Cabin crew pay | 0.40 | 0.50 | 0.70 | 1.05 | 1.05 | 1.00 | 0.90 | D 1960s-80s, G other |
| Maintenance | 2.00 | 1.80 | 1.50 | 1.25 | 1.10 | 1.00 | 0.90 | G |
| Airport fees | 0.25 | 0.30 | 0.45 | 0.65 | 0.85 | 1.00 | 1.10 | D 1960s-80s, G other |
| Navigation fees | 0.00 | 0.00 | 0.00 | see below | 0.65 | 1.00 | 1.05 | F start, D 1980s, G 2000s |
| Passenger handling | 1.30 | 1.30 | 1.20 | 1.20 | 1.15 | 1.00 | 0.85 | D 1980s, G other |
| Catering | 1.20 | 1.50 | 1.60 | 1.50 | 1.35 | 1.00 | 0.60 | D 1990s-2000s, G other |

Reasoning per row:

- **Flight and cabin crew** (C3, C6). Chain of inflation-adjusted pay per airline employee, setting 1967 = 1.00 (D): 1973 = 1.27 (+69% nominal, prices +33% by `InflationData.json`), 1978 = 1.45 (+2.7% a year), 1984 = 1.37 (-0.96% a year). Early 1960s about +3% real a year, so 1965 = 0.94. Assuming the 1984 level holds into the 1990s gives 1965 = 0.69, 1975 = 1.00, 1984 = 1.00. **This is an all-employee average used as a stand-in for crew pay.** 1940s-50s continue the +3% slope backwards (G). Cabin crew gets slightly more in the 1970s and less after deregulation (G, C9). 2000s is a guess at post-2001 concessions (G).
- **Maintenance** (C2, C3). Support is qualitative: overhaul intervals grew about sevenfold in the jet era, and the 1970 US share (15.5%) is 1.4 times the 1998 world share (11.1%). The numbers are balancing choices. Do not also apply the "aircraft generation" factor from [C1], which measures the same improvement.
- **Airport fees** (C3, C4). Per landing 1962-71: more than 3 times nominal, prices +35%, so about 2.2 times real, or 1.5 times per seat (D). World share 3.8% (1988) against 4.4% (1998) gives 0.85 for the 1980s (D). Earlier decades assume state-subsidised airports (G, C10).
- **Navigation fees** (C4, C7, C8). 0 before 1971. For 1971-80 use the recovery phase-in times a full rate of about 0.5: 1971 = 0.08, 1973 = 0.15, 1975 = 0.30, 1981 onward by decade (D/G). World share 1.6% (1988) against 3.0% (1998) puts the late 1980s at about 0.55. This is Europe's history; other regions differed and were not researched.
- **Passenger handling** (C4). Station expense share 12.7% (1988) against 10.4% (1998) is a ratio of 1.22 (D, shares are not unit prices). Earlier decades flat (G), 2000s self-service (G).
- **Catering** (C12). In 1999 dollars: 1992 $7.04, late 1990s $4.79, 2006 $2.78 (D). The high 1950s-70s values assume regulated fares made airlines compete on service (G, not sourced). **Cabin class should move this cost far more than the decade does** (G: Economy 1, Premium 1.5, Business 3, First 5).

### Base values to pair with the modifiers (1990s level, 1999 dollars)

| Cost | Base | Kind |
|---|---|---|
| Flight crew | [C1] formula, K 5.25 for 2 crew, 6.50 for 3+, AF 0.80. Examples per BH: DC-3 $242, F27 $301, DC-6B $432 (the examples use K 5.25) | D |
| Cabin crew | $46 per attendant per BH | D |
| Landing fee | $1.47 per 1,000 lb of landing weight per departure | F |
| Passenger handling | about $20 per passenger ($4.80 in 1970 x 4.28 price level) | D, 1970 service level |
| Catering | $4.79 per passenger | F (search summary) |
| Navigation | `distance km / 100 x sqrt(MTOW t / 50) x unit rate`. **The square-root form is from memory, not read in a source, and no unit rate was found.** Tune the rate so en-route cost is about 3% of operating cost in the 1990s | NV / G |
| Maintenance | no usable single figure; see the simplified formula in 7.3 | G |

### Balancing warnings

1. **Historical rates will not reproduce today's difficulty.** Rough check (D), Amsterdam-Paris DC-3 in 1946 dollars: crew about $18, cabin about $3, landing about $1, handling and catering for 20 passengers about $60-70, fuel about $19, before maintenance. That is far below the current flat $1,000, against ticket income above $1,000. Use the historical research for the **curves** (how costs change over time) and set the 1946 **levels** by balance, as the plan does.
2. **The flight cost categories are not the whole cost.** With fuel they cover about 60% of the 1970 table and about 66% of the 1998 table. The plan leaves insurance, sales and overhead out, so levels have to carry part of that.
3. **Fuel history in `GlobalData.json` is not smooth** (known_bugs.md #62): it jumps from 0.40 (1979) to 1.01 (1980) and falls from 1.90 (1989) to 1.09 (1990). Fuel is the one cost with no curve, so its share will swing with this.

## 8b. The same findings in the plan's terms

### Curve points for `CostData.json` (1946 = 1.0, after inflation)

Section 8 re-based. All **D/G**, with the same confidence as the rows they come from. 2026 holds the 2000 value because nothing after 2006 was researched.

| Category | 1946 | 1960 | 1980 | 2000 | Plan's 1960 / 1980 / 2000 | Reading |
|---|---|---|---|---|---|---|
| FlightCrew | 1.0 | 1.5 | 2.5 | 2.4 | 1.3 / 1.8 / 1.7 | same shape, steeper |
| CabinCrew | 1.0 | 1.5 | 2.6 | 2.3 | 1.2 / 1.6 / 1.4 | same shape, steeper |
| Maintenance | 1.0 | 0.8 | 0.55 | 0.45 | 0.9 / 0.65 / 0.5 | close |
| AirportFees | 1.0 | 1.6 | 3.4 | 4.4 | 1.0 / 1.2 / 1.5 | history rises much more |
| PassengerHandling | 1.0 | 0.95 | 0.9 | 0.65 | 1.0 / 1.1 / 1.0 | history falls |
| Catering | 1.0 | 1.3 | 1.15 | 0.5 | 1.2 / 1.2 / 0.8 | close until 2000 |

**NavigationFees cannot be 1.0 in 1946:** there were no joint route charges before 1971. Define `NavigationUnitRate` as the full 1981 level and use points 1946 = 0, 1970 = 0, 1971 = 0.15, 1973 = 0.3, 1975 = 0.6, 1981 = 1.0, 1995 = 1.5, 2005 = 1.6 (F to 1981, D/G after). The plan's curve starts at 1.0. Charging navigation fees from 1946 is a fair **game** choice, but it is not history.

### Rates: plan against history

Historical equivalents in 1946 dollars = 1999 base x 1940s modifier / 8.12 (the 1946 to 1999 price level). All **D**, and rough: they stack an estimated modifier on a base from another era.

| Rate | Plan | Historical equivalent | Plan is |
|---|---|---|---|
| `FlightCrewHourly` (per person) | 35 | about 6 (DC-3) | about 6x |
| `CabinCrewHourly` | 15 | about 2.3 | about 6x |
| `AirportPerTonne` | 15 | about 0.10 | far above |
| `HandlingPerPassenger` | 5 | about 3 | about 1.5x |
| `CateringPerPassenger` | 2.5 | about 0.7 | about 3x |
| `NavigationUnitRate` | 20 | no source | - |
| `MaintenancePerTonneHour` | 10 | no source | - |

The plan states its rates are balance values, and it needs them to keep a break-even point in the game. The point of this table is that they must not be presented as historical.

## 9. Sources and citations

### Aircraft [W]

All `https://en.wikipedia.org/wiki/...`, read 2026-12-10.

| ID | Page | ID | Page |
|---|---|---|---|
| W1 | Boeing_377_Stratocruiser | W20 | Curtiss_C-46_Commando |
| W2 | Boeing_314_Clipper | W21 | Convair_CV-240_family |
| W3 | Boeing_307_Stratoliner | W22 | Avro_York |
| W4 | Boeing_247 | W23 | Vickers_VC.1_Viking |
| W5 | Douglas_DC-3 | W24 | Vickers_Viscount |
| W6 | Douglas_C-47_Skytrain | W25 | Bristol_Freighter |
| W7 | Douglas_DC-4 | W26 | Bristol_Britannia |
| W8 | Douglas_C-54_Skymaster | W27 | Fokker_F.XII |
| W9 | Douglas_DC-2 | W28 | Fokker_F27_Friendship |
| W10 | Douglas_DC-1 | W29 | Junkers_Ju_52 |
| W11 | Douglas_DC-6 | W30 | Savoia-Marchetti_SM.95 |
| W12 | Douglas_DC-5 | W31 | SNCASE_Languedoc |
| W13 | Douglas_R4D-8 | W32 | Sud_Aviation_Caravelle |
| W14 | Douglas_DC-7 | W33 | Breguet_763_Deux-Ponts |
| W15 | Lockheed_Model_10_Electra | W34 | Handley_Page_Hermes |
| W16 | Lockheed_Model_12_Electra_Junior | W35 | Short_Sandringham |
| W17 | Lockheed_L-049_Constellation | W36 | Ilyushin_Il-14 |
| W18 | Lockheed_L-1049_Super_Constellation | W37 | Tupolev_Tu-104 |
| W19 | Lockheed_Model_18_Lodestar | | |

### Added for crew practice and weights [D]

Read 2026-12-10, one page each: D1 de.wikipedia.org/wiki/Douglas_DC-7, D2 de.wikipedia.org/wiki/Vickers_Viscount, D3 de.wikipedia.org/wiki/Convair_CV-340, D4 de.wikipedia.org/wiki/Avro_York, D5 de.wikipedia.org/wiki/Junkers_Ju_52/3m, D6 de.wikipedia.org/wiki/Savoia-Marchetti_SM.95, D7 de.wikipedia.org/wiki/Sud-Est_SE.161, D8 de.wikipedia.org/wiki/Sud_Aviation_Caravelle, D9 de.wikipedia.org/wiki/Bristol_Britannia, D10 de.wikipedia.org/wiki/Handley_Page_Hermes, D11 de.wikipedia.org/wiki/Short_Sunderland, D12 de.wikipedia.org/wiki/Tupolew_Tu-104 and ru.wikipedia.org/wiki/Ту-104.

### Rules [R]

- R1: 14 CFR 121.391, flight attendants: https://www.law.cornell.edu/cfr/text/14/121.391
- R2: 14 CFR 121.387, flight engineer: https://www.law.cornell.edu/cfr/text/14/121.387
- R3: 14 CFR 121.385, flight crew composition: https://www.law.cornell.edu/cfr/text/14/121.385

### Economics [C]

- C1: F. D. Harris, *An Economic Model of U.S. Airline Operating Expenses*, NASA/CR-2005-213476. https://rotorcraft.arc.nasa.gov/Publications/files/HarrisCR-2005-213476.pdf (sections 4.1, 4.2, 5.1, 5.2, appendix)
- C2: R. W. Simpson, *An Analysis of Airline Costs*, MIT lecture notes, 1972. https://ntrs.nasa.gov/api/citations/19730024118/downloads/19730024118.pdf (tables 2, 4, 7; ground costs)
- C3: NASA TM X-73109, 1976. https://ntrs.nasa.gov/api/citations/19760013013/downloads/19760013013.pdf (unit operating cost, employee productivity)
- C4: ICAO ANSConf-WP/58, 2000. https://www.icao.int/sites/default/files/Meetings/AMC/MA/2000/ansconf2000/wp58e.pdf
- C5: WTO S/C/W/163, *Air Transport and the GATS*. https://www.wto.org/english/res_e/booksp_e/airtransport_2000_e.pdf
- C6: US GAO RCED-86-26, 1986. https://www.gao.gov/assets/rced-86-26.pdf
- C7: EUROCONTROL Think Paper #14, 2021. https://www.eurocontrol.int/sites/default/files/2021-10/eurocontrol-think-paper-14-future-system-route-charges.pdf
- C8: recovery phase-in, search summary; which result page states it was not confirmed. Candidate: https://pmc.ncbi.nlm.nih.gov/articles/PMC8755462/
- C9: Card, deregulation and airline labour earnings. https://davidcard.berkeley.edu/papers/airline%20labor%20earnings.pdf
- C10: UK Hansard, 23 March 1961. https://hansard.parliament.uk/commons/1961-03-23/debates/d4e7b18c-d1de-4025-a8f5-704e9c494e52/AirportCharges
- C11: Reason Foundation, passenger facility charge. https://reason.org/wp-content/uploads/modernizing-passenger-facility-charge.pdf
- C12: food spend, secondary reporting of DOT data: https://gadling.com/?p=24918 , https://eturbonews.com/evolution-airline-food/ , https://theweek.com/speedreads/446333/airlines-now-are-barely-spending-money-food-passengers

## 10. Confidence assessment

| Data | Overall | Main weakness |
|---|---|---|
| MTOW | Medium to good | one source each; many read via summary; DC-3C, DC-3T, DC-6C estimated |
| Flight crew | Medium to low | route-dependent; pages mix cockpit and cabin |
| Cabin crew | Low | few airline-service figures found; mostly derived or estimated |
| Production end year | Good where given | 12 aircraft not verified (#4, 6, 7, 15, 17, 19, 23, 25, 26, 32, 38, 40) |
| 1970 and 1988-98 cost shares | Good | 1970 table is from a scan |
| 1999 formulas | Good for 1999 US | not built for piston aircraft or Europe |
| 1960s-80s modifiers | Medium to low | proxies (all-employee pay, cost shares) |
| 1940s-50s and 2000s modifiers | Low | balancing choices |

**Best next research, if more accuracy is wanted:** FAA type certificate data sheets (MTOW, minimum crew); the ATA 1944 / 1949 cost method (period crew and maintenance formulas); CAB annual statistics for 1946-1960.

## Decisions for the user

Decided 2026-12-10: crew counts are period practice.

The value sheet is approved and the field is named `CabinCrew`.

1. ~~Production surcharge: real `ProductionEndYear` or the existing `Period.To` (section 6)?~~ Decided 2026-12-10: `ProductionEndYear`.

Decided 2026-12-10: the re-based curves of 8b, no navigation fees before 1971 (approved values: flight_costs_plan.md, part 5).
