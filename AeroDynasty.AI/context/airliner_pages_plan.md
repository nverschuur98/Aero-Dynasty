---
title: Airliner buying pages - implementation plan
scope: AeroDynasty (all projects)
---

# Airliner buying pages - implementation plan

**Status (2026-12-10): approved with the proposed answers. Phases 0 and 1 are built and committed, not yet
compiled or run.** Notes from building Phase 0: `UsedAircraftListing` already
exists (the order line needs it); `NumberInput` already had its -/+ buttons, so only the unlabelled form
was added. Notes from Phase 1: the configurator's + stops at what fits instead of letting you add too many
rows; "Custom, not saved" is always in the configurations list; the "On order" list (not in the sketch) is a
second card under the Fleet card.

Sketch (final): https://claude.ai/artifact/R6sQWjxHe3Q27YfQFDiUQK - boards 1b (manufacturer), 3 (details),
4 (cabin layout), 5 (review), 6 (basket), 7 (fleet). The used market (board 2b) is its own plan:
[used_market_plan.md](used_market_plan.md).

## 1. Data check

| The sketch shows | Status |
|---|---|
| Manufacturer name, text, founding date, country | There |
| Aircraft table figures, price | There |
| Cabin classes you may use | There (`Airline.UnlockedCabinClasses`) |
| Seats per class on an airliner | There and saved; today every new one is all Economy |
| Cabin length and seats abreast per model | **Missing** |
| Seat types, tray/TV/light options, their prices and from when | **Missing** |
| Cabin fit per airliner, saved configurations | **Missing** |
| Km flown | **Missing** |
| Delivery date | **Missing** (buying is immediate today) |
| Basket that survives leaving the page | **Missing** (it lives in `ManufacturerViewModel` and is lost) |

## 2. Reuse

| Part | Reuse | Change |
|---|---|---|
| Cards | `Wrapper`, `WrapperTitle` | none |
| Tables | `RecordTable`, `RecordColumn`, `Pill` | none |
| Search + filters | `FilterBar` | put the buttons on a row below, with a "Filter" label. **Changes every page that has filters** (asked for) |
| Cart / gear / bin buttons | `MenuButton` | add an `Icon` (Geometry) property; three icons in `Icons.xaml` |
| Quantity and rows -/+ | `NumberInput` | add a stepper (`Step`), as `PriceInput` has |
| Popups | `ModalService` (`isLarge`), `PopupFooter` | none |
| Configurator steps | `Wizard`, `WizardStep` (built with this use in mind) | check it sits well inside `ModalHost` (it draws its own card) |
| Dropdowns | `ComboInput` (`IsSearchable="False"`) | none |
| Cabin length bar | `SegmentedBar` | none |
| Warnings (too long, no cash) | `NoticeBar` | none |
| Seat map | **new `CabinMap` control** (`WPF/Views/Shared`) | one control, `IsCompact` for the mini map; also used on details, layout and review |

App-level views used more than once (not WPF controls): `BasketCardView` (sidebar), `AircraftDetailsView`
(one popup for manufacturer, fleet and used market).

## 3. Phase 0 - shared foundation (do first, commit, then split)

Everything both plans touch, so that they can run side by side afterwards.

1. **Cabin data**: `CabinLength` and `SeatsAbreast` per model in `ManufacturerData.json`; new
   `CabinData.json` (seat types per class: length per row, abreast change, price; options: price;
   each with the year or technology that unlocks it). Loaders and models.
2. **Core types**: `CabinFit` (seat type and options per class) on `Airliner`; `Airliner.KmFlown`.
   Save and load, with defaults so old savegames still load.
3. **Km flown**: add the leg distance in `GameTasks.CalculateRouteExecutions` (collected and applied
   after the parallel groups, like the cash).
4. **Order lines and basket**: `AircraftOrderLine` (new: model, cabin, amount; used: a listing,
   amount 1) replaces `AircraftCartItem`; the basket moves to `UserData` (not saved).
5. **Controls**: `MenuButton.Icon`, `NumberInput` stepper, `FilterBar` layout, `CabinMap`.
6. **Shell**: the Airliners sidebar gets a slot under the menu (manufacturer card, basket card).
7. **Details popup** `AircraftDetailsView(Model)`: fed by a plain data object, fields blank when they
   do not apply, the main button given by the caller.

## 4. Phase 1 - the pages (parallel with the used market)

1. **Manufacturer page**: manufacturer card and basket in the sidebar; table gets Type, a cart button,
   search and filters; row click opens details. Remove the add-to-cart popup.
2. **Cabin service**: `ICabinService` - options available today, length used, seats, fit-out cost,
   `CheckLayout` (fits the length, never above `maxPax`, only unlocked classes).
3. **Configurator, step 1**: saved configurations dropdown + "Save current" (stored per airline and
   model, in the savegame), one panel per unlocked class, `CabinMap`, totals.
4. **Configurator, step 2**: review with configuration name and class counts (F/J/W/Y), quantity,
   price, "Add to basket". The gear button in the basket opens the configurator on that line.
5. **Basket popup**: -/+ quantity, gear, bin, delivery date, totals, cash after the order.
   `FleetService.CheckPurchase`/`Purchase` take order lines, including fit-out cost.
6. **Delivery** (if approved): orders are paid at once and wait on the airline; a daily task delivers
   them. Lead time by take-off weight: under 15 t 3 months, under 40 t 6, above 9. Saved. A list
   "On order" on the Fleet page, so bought aircraft are not invisible.
7. **Fleet page**: search and filters, "Km flown" column, row click opens details.
8. Docs: ui_components.md, data_models.md, simulation.md, workflow.md.

One commit per step. Register every new file in its `.csproj` at once.

## 5. Running in parallel

- Phase 0 is committed on `master` first. Then one session per plan, each in its own worktree.
- The used market owns its own files; both add lines to `GameTasks`, `SaveGameManager`,
  `ViewModelBindings.xaml` and the `.csproj` files, so expect small merge conflicts there.
- The shared basket popup belongs to **this** plan; the used market only adds used lines to the basket.

## 6. Test list (for the user; nothing is compiled by Claude)

- Phase 0: the game builds, an old savegame loads, filters sit below the search box on every page.
- Manufacturer page: basket stays when you switch manufacturer or section; new game empties it.
- Configurator: a class not researched is not offered; too many rows blocks "Next"; a saved
  configuration comes back after save and load.
- Basket: quantity, gear and bin work; too little cash blocks the order.
- Fleet: new aircraft have the chosen cabin; km rise as they fly.
- Delivery: ordered aircraft appear on the date, with registrations.

## Needs approval (all approved 2026-12-10, with the proposed answers)

1. The two new `ManufacturerData.json` fields and `CabinData.json`. Claude fills them with researched
   period values or marked estimates.
2. New controls and services: `CabinMap`, `ICabinService`, the control extensions above, the popups.
3. Km flown (a change to flight execution) and the new savegame fields.
4. Delivery times (a new daily task) - or keep buying immediate and show no date.
5. Do seat types and options affect reputation or demand? Proposed: **not yet**, only space and cost.

Out of scope: selling aircraft, refitting a cabin after delivery, competitors buying aircraft.
