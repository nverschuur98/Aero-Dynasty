---
title: Game Lifecycle Redesign — Plan
scope: AeroDynasty (App + Core) — proposal, not yet implemented
verified: n/a — forward-looking design; see game_lifecycle.md for the verified current state this is measured against
---

# Game Lifecycle Redesign — Plan

**Status: proposal, awaiting sign-off — nothing in this file has been built.** Per
[rules/proposals.md](../rules/proposals.md) this touches several gated categories at once (a new
infrastructure subsystem alongside `SaveGameManager`, new services, new top-level screens) — treat
this whole document as that proposal, not as a description of shipped behavior. Once approved and
built, fold the "as-built" parts back into [game_lifecycle.md](game_lifecycle.md) and delete this
file, the same way `technology_plan.md` was folded into `technology.md` once the tech tree shipped
(see [rules/token_optimization.md](../rules/token_optimization.md), "Keeping these docs cheap" §).

## 0. Goals

1. A dedicated **main menu** screen — New Game, Load Game, Save Game (in-game), Settings.
2. **No new game can be created while a game is running.** Loading a game while one is running is
   fine.
3. Creating a new game **closes the running game first** — modelled on Europa Universalis: new game
   always goes through the main menu, which forces a reload of everything.
4. **Nothing loads in the background before the player has chosen anything** — no more airports/etc.
   loading at app start.
5. **The UI must always stay responsive.** A simulated day not progressing while the backend works is
   fine; the window freezing is not.

## 1. Why

Full analysis in [game_lifecycle.md](game_lifecycle.md). Short version: `GameData`/`GameState` are
self-initializing singletons that load a full scenario's worth of JSON the instant anything touches
`.Instance` (§1-2 there); `SaveGameManager.NewGame`/`LoadGame` run that same load synchronously on the
UI thread a second time (§3-4); the simulation clock deliberately runs on the UI thread so it can
mutate bound collections legally (§6); nothing resets cross-game static state today (§7, and
`known_bugs.md` #29/#32).

## 2. Proposed app states

```mermaid
stateDiagram-v2
    [*] --> Boot
    Boot --> MainMenu : window created,\nGameData.Instance NOT touched
    MainMenu --> Loading : New Game (wizard confirmed)
    MainMenu --> Loading : Load Game (file picked)
    Loading --> InGame : setup succeeded
    Loading --> MainMenu : cancelled / failed
    InGame --> MainMenu : Quit to Main Menu\n(GameLifecycle.Unload())
    InGame --> Loading : Load Game (in-game)\n(Unload() first)
    InGame --> InGame : Save Game\n(off-thread, stays in this state)
```

Two stable states (`MainMenu`, `InGame`); one transient state (`Loading`) that every path into a game
must pass through. **Structural enforcement of "no new game while running":** the New Game transition
only exists out of `MainMenu` — there is no `InGame -> Loading (New Game)` edge at all. Reaching New
Game from inside a running game requires going through `Quit to Main Menu` (which calls `Unload()`)
first, exactly mirroring Europa Universalis' flow.

`MainWindowViewModel` gains an `AppState` enum (`MainMenu` / `Loading` / `InGame`) driving which
top-level content `MainWindow.xaml` shows: the menu, the loading screen, or today's existing shell
(header nav + footer + section `ContentControl`) unchanged.

## 3. Sequence: New Game, today vs proposed

(Diagram form of both sequences is in the HTML companion published alongside this plan.)

**Today** — `MainMenu`/`Loading` don't exist; everything runs on the UI thread, synchronously, until
the labelled `await` points, whose continuations still resume on the UI thread:

```
User clicks Start New Game (UI thread)
  -> SaveGameManager.NewGame(airline, year)          [async void]
       -> LoadingIndicator.Show() + RenderPendingUi()
       -> GameState.SetupGameState()                     [sync]
       -> GameData.SetupGameData()                        [sync - full reference-data reload]
       -> UserData.Airline = ...                          [sync]
       -> await InitializeNewGameModifiers()               [awaits, but resumes on UI thread each time]
       -> LoadingIndicator.Hide()
  <- CloseRequest (wizard closes)
```

**Proposed** — the UI is on a `Loading` screen bound to nothing in `GameData`; the whole body runs on
a worker thread:

```
User clicks Start New Game (UI thread)
  -> MainMenuViewModel: AppState = Loading
  -> GameLifecycle.StartNewGame(opts, progress, ct)     [Task.Run - worker thread from here down]
       -> GameState.SetupGameState()
       -> GameData.ClearAll() + load reference data      [progress.Report("Loading airports...") per step]
       -> UserData.Airline = ...
       -> InitializeNewGameModifiers()                    [still off-thread throughout]
  <- progress/completion marshalled back to LoadingViewModel via IProgress<T>'s captured UI context
  -> MainWindowViewModel: AppState = InGame (only on success)
```

`ct.ThrowIfCancellationRequested()` checked between steps; a Cancel click on the Loading screen aborts
back to `MainMenu` (with `Unload()` run defensively in case anything partial got created).

## 4. Sequence: Load Game, today vs proposed

Same shape as New Game (see [game_lifecycle.md](game_lifecycle.md) §4 for today's exact call
sequence). Proposed: `GameLifecycle.LoadGame(path, progress, ct)`, same off-thread treatment,
reachable from both `MainMenu` (file picker) and `InGame` (via the in-game menu — implicitly calls
`Unload()` on the current session first, then behaves exactly like the `MainMenu` path).

## 5. Sequence: Quit to Main Menu (new — doesn't exist today)

```
User clicks "Quit to Main Menu" (in-game menu)
  -> confirmation (ModalService, "Unsaved progress will be lost" if applicable)
  -> GameLifecycle.Unload()
       -> GameState.Stop()                    [new - cancels + joins the clock loop, distinct from Pause()]
       -> RouteDemandScheduler.Reset()          [new - clears the static shadow-build fields, known_bugs #32]
       -> GameData.ClearAll()                   [tier 1 + tier 2 collections cleared]
       -> GameData.UserData.Airline = null
       -> GameState _dailyTasks/_monthlyTasks cleared (RegisterGameTasks reruns on next load, not appends)
       -> raise "GameUnloaded" (any VM holding a GameState/GameData subscription detaches - see game_lifecycle.md §7)
  -> MainWindowViewModel: AppState = MainMenu
```

## 6. Data lifecycle — three tiers

| Tier | Contents | Loaded | Unloaded |
|---|---|---|---|
| **1 · Reference data** ("the scenario") | Areas, Countries, AreaChanges, `GlobalModifiers`' `FuelPriceMap`/`GlobalPassengersMap`, Inflations, seed Airlines, Airports (~4,700), Manufacturers, AircraftModels, Technology definitions | Fresh from `Assets/*.json` on **every** New Game and Load Game — never at app start | On Quit to Main Menu |
| **2 · Game state** ("your playthrough") | `UserData` (player name + Airline), `GameState.CurrentDate`/speed/pause, `Routes`, `Airliners`, `RouteDemands`, mutable `Airline` fields (cash/reputation/research/finances), `RouteStatistics`, `GlobalModifiers.Current*` + `InflationIndex`, and date-derived mutations on tier-1 objects (`Airport.IsActive`, applied `AirportExpansion`s, area ownership) | New Game: built from tier 1 + wizard choices + `InitializeNewGameModifiers`. Load Game: tier 1 loaded fresh, then the save's tier-2 state applied on top, then `RouteDemands` rebuilt (never itself saved) | On Quit to Main Menu |
| **3 · Save files** | `Save/*.json` | n/a | n/a — read on Load, written on Save |

`GameData.Instance`/`GameState.Instance` **stay singletons** — hundreds of call sites reference
`GameData.Instance.X` directly, and [rules/coding_style.md](../rules/coding_style.md) is explicit that
the existing singleton pattern is established and not to be rewritten as part of unrelated changes.
What changes is the *contract*: the constructors stop self-loading; a small coordinator owns the
explicit lifecycle.

## 7. New Core type: `GameLifecycle`

```csharp
namespace AeroDynasty.Core.Utilities
{
    public static class GameLifecycle   // static vs instantiable - see open decision §11.5
    {
        public static Task StartNewGame(Airline airline, int startYear, IProgress<string> progress, CancellationToken ct);
        public static Task LoadGame(string filePath, IProgress<string> progress, CancellationToken ct);
        public static void Unload();
    }
}
```

This is a **new infrastructure subsystem alongside `SaveGameManager`** — explicitly gated by
[rules/proposals.md](../rules/proposals.md)'s "New infrastructure subsystems" clause.
`SaveGameManager.NewGame`/`LoadGame`'s bodies move here (de-`async void`'d to real `Task`s);
`SaveGameManager` keeps `SaveGame` (also moved off-thread, see Phase 1) and every `JsonConverter<T>`
(unchanged).

## 8. Threading model — phased

### Phase 1 — setup off the UI thread
- `GameLifecycle.StartNewGame`/`LoadGame` run their entire body via `Task.Run`.
- `GameData` setup split into named, cancellable, progress-reporting steps (`LoadCoreData`,
  `LoadNonChangeData`, `LoadChangedata` already exist as separate methods — wrap each with a
  `progress.Report(...)` + `ct.ThrowIfCancellationRequested()`).
- Because the UI is on the `Loading` screen (bound to nothing in `GameData`) for the whole duration,
  populating `ObservableCollection`s off-thread is safe — nothing is listening yet.
- Only after full success does `MainWindowViewModel.AppState` flip to `InGame`, at which point the
  shell's bindings attach to a fully-populated, UI-thread-untouched `GameData`.
- **This alone removes the multi-second freeze on New/Load/Save Game** — the clock isn't even running
  yet during setup, so there's nothing to untangle there.

### Phase 2 — the simulation clock off the UI thread
- `GameState.StartGameTimer`'s loop and every daily/monthly task invocation stop running on the UI
  `SynchronizationContext` — `.ConfigureAwait(false)` throughout the tick, daily tasks invoked via
  `Task.Run` rather than called directly so even their synchronous prefix is off-thread.
- Bound `ObservableCollection`s (`GameData.Airports`, `.Airlines`, `.Routes`, `.Airliners`, ...) get
  `BindingOperations.EnableCollectionSynchronization(collection, lockObj)` once, right after each is
  (re)created in the loader — WPF and the sim both take `lockObj` around their respective read/mutate,
  so cross-thread collection changes become legal instead of throwing.
- `_BaseModel`/`_BaseViewModel.OnPropertyChanged` marshals to the UI dispatcher when called off-thread.
  To keep `AeroDynasty.Core` free of a hard WPF reference (per the existing Core/WPF/App boundary in
  `architecture.md`), this is a `static Action<Action> UiPost` hook, set once by the App project at
  startup (`App.xaml.cs`, alongside the existing `ThreadPool.SetMinThreads` warm-up) to
  `action => Application.Current.Dispatcher.BeginInvoke(action)`; `_BaseModel.OnPropertyChanged` calls
  it only if set and not already on that dispatcher.
- `GameState` gains `Stop()` (cancel the token **and** null it out / await the loop's exit) as a
  distinct operation from `PauseGame()` (which is resumable at the same point) — `Unload()` calls
  `Stop()`, not `Pause()`.
- Net effect: a slow tick (e.g. the January sweep) leaves `CurrentDate` static on screen for longer,
  but every other part of the window — panning the map, opening a different section, scrolling a list
  — keeps working, because none of it is waiting on the UI thread any more.

### Phase 3 — north star, deferred
- Per-tick immutable snapshot the UI renders from; the simulation never shares mutable state with the
  UI at all (no locks, no marshalled notifications). Phase 2's choices (`EnableCollectionSynchronization`
  + a marshalling hook, both fully contained/removable) don't block moving to this later.

## 9. Screens (content spec — visual mockups in the HTML companion)

### Main Menu (`AeroDynasty/Views/MainMenuView.xaml` + `ViewModels/MainMenuViewModel.cs`, new)
- Shown as the *entire* `MainWindow` content when `AppState == MainMenu` — no header nav, no footer.
- Entries: **New Game** (opens the existing wizard, `Settings.NewGameViewModel`, relocated so it's
  launched from here instead of from the Settings section), **Load Game** (file picker over
  `Save/*.json`), **Continue** (stub — resumes the most recent save; disabled until wired),
  **Settings**, **Exit to Desktop**.

### In-game menu overlay (existing `ModalService`, new content VM)
- A **☰** button in the header (or `Esc`) opens a `ModalService.Instance.Show(...)` dialog: **Resume**,
  **Save Game**, **Load Game**, **Settings**, **Quit to Main Menu**, **Exit to Desktop**. Deliberately
  **no New Game entry** — see §2.
- Reuses the existing modal mechanism (`AeroDynasty.WPF.Views.Page.ModalHost` /
  `AeroDynasty.Core.Utilities.ModalService`) rather than inventing a second popup pattern — required
  by [rules/component_reuse.md](../rules/component_reuse.md).

### Loading screen (`AeroDynasty/Views/LoadingView.xaml` + `ViewModels/LoadingViewModel.cs`, new)
- Shown as the entire `MainWindow` content when `AppState == Loading`. Phase text (from
  `IProgress<string>`), an animated indicator, a Cancel button.
- **Not** the existing `AeroDynasty.WPF.Views.Page.LoadingOverlay` — that component is a thin
  *overlay* stacked on top of already-rendered content (see `ui_components.md`), driven by a bool
  `IsActive`, with no phase text/cancel. This is a full replacement screen with richer state, so it's
  a new, different component — not a reuse violation, since `component_reuse.md`'s ladder
  ("derive/extend before create") doesn't fit here: extending `LoadingOverlay` to add phase text +
  Cancel + full-screen layout would change its contract for its one existing caller (`MainWindow`'s
  global overlay, still wanted for whichever operations stay quick/in-place). Flagged explicitly so
  this isn't silently building a second version of the same thing.

## 10. Implementation plan, file by file

### Phase 0 — decouple startup, add the states (no threading changes yet)
- `AeroDynasty.Core/Utilities/GameData.cs` — constructor drops the `SetupGameData()` call; keeps
  `UserData = new UserData()` + the startup log line. `RegisterGameTasks()` call removed from the
  constructor (moves to Phase 1's `GameLifecycle`).
- `AeroDynasty/ViewModels/MainWindowViewModel.cs` — add `AppState` enum + property; stop reading
  `GameData.Instance.UserData`/subscribing `GameState.PropertyChanged` unconditionally in the
  constructor (move to "entering InGame").
- `AeroDynasty/MainWindow.xaml` — restructure so header nav + footer render only when
  `AppState == InGame`; add the top-level state switch (`MainMenu` / `Loading` / `InGame` content).
- **New:** `AeroDynasty/Views/MainMenuView.xaml(.cs)`, `AeroDynasty/ViewModels/MainMenuViewModel.cs`,
  `AeroDynasty/Views/LoadingView.xaml(.cs)`, `AeroDynasty/ViewModels/LoadingViewModel.cs` — register in
  `AeroDynasty.csproj` (`<Compile>`/`<Page>`, per [rules/coding_style.md](../rules/coding_style.md)'s
  "one class per file" — and per the repo root `CLAUDE.md`'s standing warning that these `.csproj`
  files are old-style with no auto-glob, so every new file must be registered *immediately* or the
  next build cascades into confusing, seemingly-unrelated errors) and
  `AeroDynasty/Views/ViewModelBindings.xaml`.
- Relocate the New Game wizard's launch point from `SettingsViewModel.NewCommand` to
  `MainMenuViewModel`; `SettingsViewModel`/`SettingsView` narrows to just Settings (options) content,
  reachable from both Main Menu and the in-game menu.
- **This phase alone is gated new-screen work** under [rules/proposals.md](../rules/proposals.md)
  ("New complex Views/ViewModels ... a new top-level screen") — explicit sign-off needed before
  writing code, same as the rest of this document.

### Phase 1 — off-thread setup + `GameLifecycle`
- **New:** `AeroDynasty.Core/Utilities/GameLifecycle.cs` (see §7).
- `AeroDynasty.Core/Utilities/SaveGameManager.cs` — `NewGame`/`LoadGame` bodies move into
  `GameLifecycle`; `SaveGameManager` keeps `SaveGame` (moved to also run via `Task.Run`) and every
  `JsonConverter<T>` (unchanged).
- `AeroDynasty.Core/Utilities/GameData.cs` — add `ClearAll()`; split `SetupGameData()`'s three phases
  so each can report progress + observe cancellation.
- `AeroDynasty.Core/Utilities/GameState.cs` — add `Stop()`; make `SetupGameState()` safe to call from
  a non-UI thread (it currently just sets plain properties + raises `PropertyChanged` — fine once §8
  Phase 2's marshalling hook exists; until then, called from `GameLifecycle` before the "success"
  marshal back in Phase 1 alone, so it's still effectively pre-UI-binding).
- `AeroDynasty.Core/Utilities/RouteDemandScheduler.cs` — add `internal static void Reset()` clearing
  `_shadowTargetDate`/`_shadowBuildTask`/`_shadowLookup`/`_shadowList`; call from
  `GameLifecycle.Unload()` and at the start of every `StartNewGame`/`LoadGame` (closes
  `known_bugs.md` #32).
- `LoadingViewModel` drives `GameLifecycle`; on completion/failure/cancel, tells
  `MainWindowViewModel` which `AppState` to switch to.
- In-game menu content VM + wiring through `ModalService`.
- Retire `LoadingIndicator`/`RenderPendingUi()` for the New/Load path (the new `Loading` screen
  replaces their job); keep `LoadingOverlay`/`LoadingIndicator` for Save Game if it stays a quick
  in-place operation, or drop it there too if Save also gets routed through `GameLifecycle`-style
  off-thread handling (open decision, §11.2).

### Phase 2 — off-thread simulation loop
- `AeroDynasty.Core/Utilities/GameData.cs` — `RegisterGameTasks()` called from `GameLifecycle` (after
  `Unload()`'s clear, so it's never additive); `EnableCollectionSynchronization` added right after
  each bound `ObservableCollection` is constructed.
- `AeroDynasty.Core/Utilities/_BaseModel.cs` / `AeroDynasty.Core/Utilities/_BaseViewModel.cs` —
  `OnPropertyChanged` gains the dispatcher-marshal (via the `UiPost` hook — see §8 Phase 2). Note
  `known_bugs.md` #10: these two classes are already duplicate implementations of the same
  `INotifyPropertyChanged` plumbing; touching both is the moment to also fix that, or at minimum keep
  the fix identical in both rather than drifting further apart.
- `AeroDynasty/App.xaml.cs` — set the `UiPost` hook alongside the existing `ThreadPool.SetMinThreads`
  call.
- `AeroDynasty.Core/Utilities/GameState.cs` — `StartGameTimer` + task invocation moved off the UI
  context.
- Sweep every VM that subscribes to `GameState.Instance`/`GameData.Instance` events
  (`workflow.md`'s "Cleanup for VMs..." section names `Airports.AirportsMapViewModel` as the first
  case) for the detach-on-"game unloaded" hook from `GameLifecycle.Unload()`.

### Phase 3 — deferred, not planned in detail yet.

## 11. Open decisions (need a call before Phase 0 starts)

1. **`EnableCollectionSynchronization` vs full dispatcher-marshalling of collection changes.**
   Recommend the former — one line per collection, WPF-native, much smaller surface than rewriting
   every `.Add`/`.Remove` call site to hop threads.
2. **Save Game** — route through `GameLifecycle` and off-thread too (recommended — consistent, and
   it's the one operation left that would still block), or leave it as today's quick synchronous
   `LoadingIndicator`-covered operation?
3. **"Continue" (resume last save)** on the Main Menu — stub the button now (disabled) and wire it
   once `GameLifecycle.LoadGame` exists, or leave it off the menu entirely for this pass?
4. **Settings screen scope** — build real options this pass, or keep it a placeholder reachable from
   both menus (today's New/Save/Load buttons already live there and are being relocated out)?
5. **`GameLifecycle` static vs instantiable** — static matches the existing `SaveGameManager`/
   `GameTasks` "internal static task methods" pattern, which
   [rules/coding_style.md](../rules/coding_style.md) calls "the established pattern; don't rewrite it
   as part of unrelated changes" — but that same file's template also asks for `Service`/`Engine`-
   suffixed **instantiable** classes for new service-style work going forward. Recommend static, for
   consistency with everything it's replacing, but flagging the tension explicitly since both are
   named as valid depending on framing.

## 12. Risks

- **Cross-thread `ObservableCollection` mutation before `EnableCollectionSynchronization` is wired**
  (Phase 1, before Phase 2 lands): Phase 1 alone is safe because the collections aren't bound to
  anything while `AppState == Loading` — the risk only appears once Phase 2 starts moving the *clock*
  off-thread while the UI is actively bound (`InGame`). Land Phase 2's synchronization/marshalling
  changes together, not incrementally, to avoid a window where the sim is off-thread but the
  notification path isn't yet safe.
- **`RouteDemandScheduler`'s existing fire-and-forget shadow build** (`known_bugs.md` #29) interacting
  with `Unload()` mid-precompute — `Reset()` (§10, Phase 1) must not just null the fields while
  `_shadowBuildTask` is still running; it should either let that task run to completion and discard
  its result, or (if cheap enough) actually await/cancel it, rather than abandoning a `Task.Run` that
  still holds references into the just-cleared `GameData`.
- **`GameLoadedTasks` is shared** between `InitializeNewGameModifiers` (new game) and the load-game
  path (`game_lifecycle.md` §4) — any Phase 1/2 change to its threading needs to keep working for both
  callers, including load's requirement that `CurrentFuelPrice`/`CurrentGlobalPassengers` are *not*
  reset (only New Game seeds them).
