---
title: Table Redesign - Implementation Plan
scope: Every table in the app
status: APPROVED 2026-12-10, being built. See "Answers" below.
---

## Answers (user, 2026-12-10)
- **E1:** leave it - AI airlines get routes/fleets soon. Keep the three columns; airlines with none show the faint dash.
- **E2:** keep bug #51 for now; the yearly view ships with the limitation.
- **E3:** use the app's existing term **"Market share"**, with the same meaning as on the route page (share of passengers carried, `Route.GetMarketShare(s => s.RecentMonths)` like the headline card) - **not** seats vs demand. No route on the pair (either direction) = faint dash. Replaces "You serve" (board 7). Note: until AI airlines fly, every served pair reads 100%.
- **E4, E5, E6:** yes, as recommended.

# Table redesign - implementation plan

Sketches: canvas "Table Redesign" (https://claude.ai/artifact/EHjhWLNrtw7iMb25W8xXgU), boards 1-9, including the comment rounds. Statement tables (boards 1-3) are already built on `StatementTable` (see [ui_components.md](ui_components.md)), except the yearly view. Nothing here has been compiled or run by Claude.

## 1. Data check

Verified by reading source, 2026-12-10.

| Table / column | Source | Status |
|---|---|---|
| Airports: name, IATA, ICAO, country | `Airport.GetAirports()` | Available |
| Airports: Domestic chip + count | `AreaChangeManager.IsSameNation` (already used) | Available |
| Airlines: name, country, reputation, cash, "You" | `Airline`, `GameData.UserData.Airline` | Available |
| Airlines: routes, passengers 12 months, fleet | `GameData.Routes` / `Airliners` by owner, `RouteStatistics.Last12Months` | **Gap: only the player has them** (AI airlines never create routes or buy airliners) -> E1 |
| Manufacturers: name, country, founded | `Manufacturer` | Available |
| Manufacturers: orderable now, cheapest from, in your fleet | `AircraftModel.IsActive`, `.Manufacturer`, `.Price`, `Airliners` | Derivable |
| Airport page: destinations | airports joined by any route (not "reachable from here") | Available |
| Airport page: daily demand | `RouteDemand.BaseDemand` (per day, outbound) | Available |
| Airport page: "Market share" | `Route.GetMarketShare` on the player's route to that airport | Available (see E3 answer) |
| Runways: name, length, surface | `Runway` | Available |
| Runways: "too long for" pill | `AircraftModel.minRunwayLength` of owned airliners | Derivable (length only; surface limits aren't modelled) |
| Aircraft models: all 12 columns | `AircraftModel` | Available. Engine values are `Prop/TurboProp/Jet` (the sketch said "Piston") |
| Fleet: seats per unlocked class + total | `Airliner.*Seats`, `Airline.UnlockedCabinClasses` | Available |
| Fleet: built, age, cargo, type, engine | `ProductionDate`, `GameState.CurrentDate`, `Model` | Available |
| Cart: unit, amount, total, cash after | `AircraftCartItem` (`Amount` settable and notifying), `Airline.CashBalance` | Available. `ShoppingCartPopupViewModel` totals don't notify yet - needed for the stepper |
| Routes overview / create route | existing row view models | Available |
| Yearly statement: route lines | `RouteStatistics.Years` (saved) | Available, but see bug #51 |
| Yearly statement: research | `HistorySeries.Years` (saved) | Needs a small `ValueForYear(year)` accessor |
| Finance: untracked company lines | - | Not tracked; stays one folded row |

Related: **known bug #51** (removing flights erases their history).

## 2. Components

Reused as they are: `Wrapper`/`WrapperTitle`, `StatementTable`, `Pill`, `Sparkline`, `StarRating`, `SegmentedBar`, `MenuButton`, `TextInput`, `ComboInput`, `PopupFooter`, `ScrollBubbleBehavior`.

### 2.1 Shared look (resources, not a control)
- `Colors.xaml`: `TableHeaderBrush` = `PrimaryColor` (#444054), `TableRowLineBrush`, `TableHoverBrush`.
- `Style.xaml`: text styles `TableHeaderText`, `TableCellPrimary`, `TableCellSecondary`, `TableCellNumber`, `TableCellMuted`.
- `StatementTable` reads the same brushes instead of its own header colour.

### 2.2 `RecordTable` (new, `AeroDynasty.WPF/Views/Shared`)
One control for every "rows of things" table. It **wraps a virtualized `ListView` + `GridView`**, so the ~4,700-row airport list stays fast (a code-built table like `StatementTable` would not).
- `RecordTable`: `ItemsSource`, `Columns` (declared in XAML), `SelectedItem` (two-way), `RowCommand` (click anywhere on a row), `RowEdgeBrushPath` (status / "You" edge), `IsCompact`, `EmptyText`, `FooterContent` (total row).
- `RecordColumn`: `Header`, `Group` (small caption above the header: "Capacity"), `Width` (pixels or `*`), `Alignment`, and either `Binding` (+ string format) for plain text or `CellTemplate` for pills, stars, two-line names, bars, sparklines.
- Owns the header style, row style, hover, edge and star-width sizing (replaces `GridViewHelper`).
- No domain knowledge. No horizontal scroller of its own: a page wraps it in one, as `FinanceView` does.
- Layout rule: a long list must sit in a bounded-height row (`*`), never directly in a vertically scrolling page, or virtualization is lost.

### 2.3 `FilterBar` (new, `AeroDynasty.WPF/Views/Form`)
Search field and filter buttons as one unit.
- `Label`, `SearchText` (two-way), `Filters` (`FilterOption`: key, label, count), `SelectedKey` (two-way). No filters = just the search field.
- Buttons are the existing compact `MenuButton` with `Height="35"` (34 px box beside the 34 px field; the template has a 1 px top margin). **No change to `MenuButton` and no new variant** -> E4.

## 3. Build order

Register every new file in its csproj immediately. No compiling by Claude; the user builds at the checkpoints.

**Progress 2026-12-10:** all steps (1-18) are written. Steps 1-11 built OK; **steps 12-18 (routes overview, create route, yearly view, removals) are not compiled yet.** Copies of the deleted/trimmed files are in the sibling folder `Aero-Dynasty-removed-backup` (outside the repo).

**Phase 0 - header colour (small, visible at once)**
1. Add `TableHeaderBrush`.
2. Use it in `StatementTable`, `RoutesView` (heading bar) and `CreateRouteView` (destination heading bar).

**Phase 1 - components**
3. Text styles, `RecordColumn`, `RecordTable`.
4. `FilterOption`, `FilterBar`.

**Phase 2 - screens** (each with its view model changes)
5. Manufacturers (`ManufacturerRowViewModel`: orderable, cheapest, in fleet). *Checkpoint: build and look - this proves `RecordTable` and `FilterBar`.*
6. Airlines (`AirlineRowViewModel`; refresh on month change, not every tick).
7. Airports: one list with All / Domestic; `AirportsViewModel` drops the second view and search string. *Checkpoint: scroll speed.*
8. Airport page: destinations, demand (`DemandRowViewModel`, "Market share"), runways (`RunwayRowViewModel`, pill).
9. Manufacturer page aircraft models (grouped headers, units in headers).
10. Fleet (`FleetRowViewModel`; class columns follow `UnlockedCabinClasses`).
11. Shopping cart: amount stepper (reuse `NumberInput` if it fits), total row, `PopupFooter`, notifying totals, sums with `Price` operators.
12. Routes overview onto `RecordTable` + `FilterBar` (+ `ComboInput` sort); edge, load bar, sparkline, pills as cell templates.
13. Create-route destinations onto `RecordTable` (needs `SelectedItem`).

**Phase 3 - yearly view**
14. `HistorySeries.ValueForYear`, `StatementBuilder.Yearly`, Monthly / Yearly buttons on Finance (airliner types and company costs per year).

**Phase 4 - remove what's no longer used**
15. `Style.xaml`: `GridViewColumnHeaderStyle`, `ListViewItemStyle`, `StatisticsDataGridColumnHeaderStyle`, `StatisticsDataGridStyle`, `ClassPricingDataGridStyle`, the implicit `DataGrid` style; local header/row styles in `RoutesView` and `CreateRouteView`.
16. Files (and csproj entries): `Behaviors/GridViewHelper.cs`, `RouteViews/RouteSchedule.xaml(.cs)`, `RouteViews/RouteScheduleWeek.xaml(.cs)` and helpers only they use (closes bug #14), `Views/Airport/AirportListViewItem.xaml(.cs)`.
17. `HomeView` debug grid and the `HomeViewModel` properties that only fed it.
18. Search for each removed name before deleting; update `ui_components.md`, `workflow.md`, `known_bugs.md`.

## 4. Decisions (recommendation first)

- **E1 - AI airlines have no routes or fleet.** Show the three columns with a faint dash for airlines with none (recommended) / leave them out until AI airlines operate. Simulating AI airlines is a separate project.
- **E2 - bug #51 (history erased).** Fix it as its own change before Phase 3 (recommended; it needs approval as a Core + save-format change) / ship the yearly view with the limitation.
- **E3 - "You serve".** Your seats per day on that pair divided by daily demand, capped at 100% (recommended) / use passengers actually carried last month (reflects competition, but lags).
- **E4 - filter buttons.** Existing buttons at the field's height, sitting flush beside it (recommended) / a segmented look with shared borders, which needs a new `MenuButton` property.
- **E5 - Routes overview and create-route.** Move them onto `RecordTable` (recommended, removes two hand-rolled tables) / only recolour them.
- **E6 - Home page** is left with just its placeholder line once the debug grid goes. Fine until the full-screen map (recommended) / keep the grid for now.

Assumed accepted from the sketches: board 5's R2-R9 and the comment-round changes. R1 changes shape: instead of only restyling `ListView`, the restyle is packaged in `RecordTable`.
