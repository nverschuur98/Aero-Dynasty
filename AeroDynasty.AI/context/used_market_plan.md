---
title: Used airliner market - design and build plan
scope: AeroDynasty (all projects)
---

# Used airliner market - design and build plan

**Status (2026-12-10): steps 1-8 built, not compiled or run; the test list in section 6 is open.**
Chosen where the plan was silent: the fade covers the last 5 years of a type's period; with First
unlocked half the cabins get it, on 10-20% of their length; the DC-3 weight is not halved.

Sketch: boards "2b. Used Aircrafts" and "3. Aircraft details" in https://claude.ai/artifact/R6sQWjxHe3Q27YfQFDiUQK.
Companion plan: [airliner_pages_plan.md](airliner_pages_plan.md). **Its Phase 0 must be committed before this plan starts**; after that the two run in parallel.

## 1. Design

### What a listing is
`UsedAircraftListing`: model, production date, km flown, cabin (seats per class + fit), seller name,
seller registration (text only), listed on, asking price (fixed when listed).

A listing is not an `Airliner` and is never in `GameData.Airliners`. On purchase an `Airliner` is
created with a new registration in the buyer's country, keeping production date, km and cabin.

### How many, and of what
- Market size: about 25-40 listings, topped up on the 1st of each month.
- A model's chance = `TotalBuilt` x age ramp (nothing in its first year on sale, full from year 5) x
  fade (falls to nothing over the last years before `Period.To`).
- 1946-1948 war surplus: DC-3, C-46 and Ju 52 are already plentiful through `TotalBuilt`; no special rule.
- `TotalBuilt` of the DC-3C/DC-3T overlaps the DC-3 total: halve the DC-3's weight if it floods the list.

### The airframe
- Production date: random between the model's introduction and min(today - 1 year, `ProductionEndYear`).
- Km flown: age in years x 90,000-190,000.
- Seller: an airline name from `AirlineData.json` other than the player's; registration from that
  airline's country template.
- Cabin: all Economy, or Economy + First when the player has unlocked First. Never a class the player
  has not unlocked.

### Price
`today's list price (AircraftModel.Price) x age factor x km factor x random 0.90-1.10`
- age factor: 1 - 0.07 per year, floor 0.25
- km factor: 1.0 at the average for its age, +/- 10% at the extremes
- never above 85% of the new price

The page shows only this price (no new price, no discount - user's choice). The maintenance surcharge
column comes from the existing `GetAgeFactor` x `GetProductionFactor`.

### Turnover
Each month a listing has a 20% chance of being sold to someone else, and goes after 6 months at the latest.
Buying is immediate (no delivery time).

## 2. Data check

| Needed | Status |
|---|---|
| Models, range, seats, cargo, type, price | There |
| `ProductionEndYear`, `Period` | There and loaded |
| `TotalBuilt` | In `ManufacturerData.json` for all 46 models, **not loaded** |
| Maintenance surcharge | There (`FlightCostService.GetAgeFactor`, `GetProductionFactor`) |
| Registration templates per country | There |
| Seller airlines | There (`AirlineData.json`, 10 airlines) |
| Km flown | **Missing** (added in Phase 0 of the pages plan) |
| Seat types and options | **Missing** (`CabinData.json`, Phase 0 of the pages plan) |
| Listings in the savegame | **Missing** (new `UsedMarket` array) |

## 3. Build steps

Each step ends in its own commit.

1. **Core model**: load `TotalBuilt` into `AircraftModel`. (`UsedAircraftListing` already exists since Phase 0.)
2. **Core service**: `IUsedMarketService` / `UsedMarketService` - `GetListings()`, `Refresh()`,
   `CheckPurchase`, `Purchase` (same Check/act contract as `IFleetService`). Pure rules (weights, price)
   in their own methods so they are easy to tune.
3. **Monthly task** in `GameTasks`: sell off, expire, top up. Fill the market on New Game, and on Load
   when the save has no `UsedMarket`.
4. **Savegame**: write and read `UsedMarket`.
5. **Basket**: used lines (quantity fixed at 1, no Config button); a listing that is sold while in the
   basket is dropped with a notice.
6. **Page**: `UsedMarketView` + `UsedMarketViewModel` + `UsedListingRowViewModel`; enable the
   "Used Aircrafts" sidebar button.
7. **Details**: row click opens the shared aircraft details popup with the "Add to basket" button.
8. Docs: data_models.md, simulation.md, workflow.md.

## 4. Reuse on the page

**Changed after the user's first test (this replaces the column list of sketch board 2b):** the table has
the manufacturer page's columns and column groups plus Manufacturer, Built, Age and Km flown; the type is
the row's name (registration below it); listings are grouped by family (a heading from two listings up);
seats are one total; the maintenance surcharge and per-class columns are gone.

`Wrapper`/`WrapperTitle`, `FilterBar` (All / Passenger / Cargo / Affordable), `RecordTable`
(`HiddenColumns` for locked cabin classes, sort via `SortCommand` + `SortOrder`), `Pill` for the type,
the cart-icon `MenuButton`, the basket sidebar card and the details popup from Phase 0.
**No new control is needed for this page.**

## 5. Files this plan owns

`Core/Models/AirlinerModels/UsedAircraftListing.cs`, `Core/Services/*UsedMarket*`,
`App/Views/Airliners/UsedMarketView.*`, `App/ViewModels/Airliners/UsedMarket*`/`UsedListingRow*`.
Shared files it also edits (small, separate blocks): `GameTasks`, `GameState` (task registration),
`SaveGameManager`, `AircraftModel`, `GameData` (loader), `ViewModelBindings.xaml`, `AirlinersViewModel`
and the three `.csproj` files. Register every new file in its `.csproj` at once.

## 6. Test list (for the user; nothing is compiled by Claude)

- New 1946 game: Used Aircrafts is enabled and lists mostly DC-3 / C-46 / Ju 52 types, none from 1946.
- Prices are below the new price; older and higher-km airframes are cheaper.
- Filters, search and sorting work; "Affordable" follows your cash.
- Buy one: cash drops, it appears in Fleet with its build year, km and a registration of your country.
- Run a few months: listings change. Save, load: the same listings are there.
- Load an old savegame: the market fills itself.

## Needs approval

New service, new monthly task, new savegame data, loading `TotalBuilt`, and the numbers in section 1.
