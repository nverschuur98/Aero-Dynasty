---
title: Component Reuse Rules
scope: AeroDynasty (all projects)
---

# Component Reuse

## Reuse Priority
1. Existing component (search AeroDynasty.WPF/Views and existing ViewModels first).
2. Derived/extended component (add a property or mode to an existing reusable control instead of forking it).
3. New component — requires explicit user permission before creation.

## Before proposing or writing new UI, always check
- [ui_components.md](../context/ui_components.md) for the current inventory of reusable AeroDynasty.WPF controls (form inputs, popups, list items, map, menu buttons, page wrapper/title, route schedule grid).
- Existing ViewModels in [workflow.md](../context/workflow.md) / the App's `ViewModels/` tree for a similar screen shape (list view + detail view + popup is a repeating pattern — see Airliners/Airports/Routes).
- `AeroDynasty.WPF/Colors.xaml`, `Icons.xaml`, `Style.xaml` for existing brushes/icons/styles before adding new ones.

## Must
- Search existing components first, and say what was checked before proposing something new.
- Reuse ViewModels and base classes (`_BaseViewModel`, `_PeriodModel`) where the shape fits.
- Reuse services/utilities (`GameData`, `GameState`, `RelayCommand`, `SaveGameManager`) rather than reimplementing equivalents.
- Reuse UI components (form inputs, `ModalHost`/`ModalService` for any modal workflow, `Wrapper`/`WrapperTitle`) rather than hand-rolling new XAML for the same visual pattern.
- Avoid unnecessary abstraction — don't wrap an existing simple control in a new one just to rename it.

## Must Not
- Create a new reusable AeroDynasty.WPF component without asking permission first (see [proposals.md](proposals.md)).
- Duplicate functionality that already exists in a different ViewModel/service under a new name.
- Introduce a second pattern for something already solved one way in the codebase (e.g. a second navigation mechanism, a second JSON-loading approach, a second popup convention) without discussing it first.
