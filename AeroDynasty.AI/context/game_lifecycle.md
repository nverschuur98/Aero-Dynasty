---
title: Game Lifecycle — Startup, New/Load/Save Game, the Clock
scope: AeroDynasty (App + Core) — current, as-built behavior
verified: 2026-08-29 (full read of App.xaml/.cs, MainWindow.xaml/.cs, MainWindowViewModel, GameData, GameState, SaveGameManager, RouteDemandScheduler)
---

# Game Lifecycle — current behavior

This file documents how the app currently starts up, creates/loads/saves a game, and runs the
simulation clock — and exactly where the UI and Core are coupled. It is the "as-is" baseline for
[game_lifecycle_plan.md](game_lifecycle_plan.md), which proposes a redesign (dedicated main menu, no
background loading before a game is chosen, new game blocked while one is running, UI decoupled from
the simulation). Read the plan file for the target state; this one only describes what exists today.

## 1. Two self-initializing singletons

`AeroDynasty.Core.Utilities.GameData` and `AeroDynasty.Core.Utilities.GameState` are both classic lazy
singletons:

```csharp
private static GameData _instance;
public static GameData Instance => _instance ?? (_instance = new GameData());
```

The consequence that matters here: **the moment anything anywhere reads `GameData.Instance` for the
first time, its private constructor runs** (`GameData.cs:69-81`):

```csharp
private GameData()
{
    GameLogger.Log("AeroDynasty starting up. ...");
    SetupGameData();          // full synchronous load - see §2
    UserData = new UserData();
    RegisterGameTasks();      // appends to GameState's daily/monthly task lists
}
```

`GameState`'s constructor (`GameState.cs:79-90`) similarly self-calls `SetupGameState()` (sets
`CurrentDate = 1946-01-01`, `IsPaused = true`, `GameSpeed = 1`).

Neither constructor takes a parameter or flag saying "only do this once a player has actually chosen
to start or load a game." **Merely touching the singleton is what triggers the load.**

## 2. App startup — who touches `GameData.Instance` first

`App.xaml` (`StartupUri="MainWindow.xaml"`) → WPF creates `MainWindow` → its constructor
(`MainWindow.xaml.cs:24-29`):

```csharp
public MainWindow()
{
    InitializeComponent();
    MainWindowViewModel mainWindowViewModel = new MainWindowViewModel();
    this.DataContext = mainWindowViewModel;
}
```

`MainWindowViewModel`'s constructor (`MainWindowViewModel.cs`) does, as its first real line:

```csharp
public MainWindowViewModel()
{
    UserData = GameData.Instance.UserData;   // first touch of GameData.Instance
    GameState.Instance.PropertyChanged += GameState_PropertyChanged;   // first touch of GameState.Instance
    ...
}
```

So: **before the window is even shown**, `GameData.Instance` self-constructs and runs
`SetupGameData()` — every JSON asset in `AeroDynasty.Core/Assets/` is parsed, fully synchronously, on
the UI thread:

```
SetupGameData()
├── LoadCoreData()
│   ├── LoadAreas()            AreaData.json
│   ├── LoadCountries()        CountryData.json
│   ├── LoadAreaChanges()      AreaChangeData.json
│   ├── SetAreaCountryMap()
│   ├── LoadGlobalModifiers()  GlobalData.json  (FuelPriceMap / GlobalPassengersMap, 1946-2026)
│   └── LoadInflations()       InflationData.json
├── LoadNonChangeData()
│   ├── LoadAirlines()
│   ├── LoadAirports()         AirportData.json   (~4,700 entries — the "Loading Airports completed in N ms" line)
│   ├── LoadManufacturers()    ManufacturerData.json
│   ├── LoadAircrafts()        (reads ManufacturerData.json's nested Aircrafts arrays)
│   └── LoadTechnologies()     TechnologyData.json
└── LoadChangedata()
    ├── LoadAirliners()        -> empty ObservableCollection (populated by save-load or gameplay)
    └── LoadRoutes()           -> empty ObservableCollection (same)
```

At the end of `SetupGameData()`, `UserData.Airline` is still `null` (set by `UserData = new UserData()`
right after, in the `GameData` ctor) — so `MainWindowViewModel.GameIsLoaded`
(`UserData.Airline == null ? false : true`) is `false`, and every top-nav section except Settings
renders disabled (`MainWindow.xaml`, `IsEnabled="{Binding GameIsLoaded}"`). **The app has already paid
the full cost of loading a scenario's worth of reference data before the player has stated any intent
to play** — this is the "loads things in the background even though nothing is chosen" behavior the
redesign is meant to stop.

There is no main-menu state today. The window boots straight into the same shell a running game uses,
just with most of it disabled.

## 3. New Game — `SaveGameManager.NewGame`

Entry point today: the New Game wizard (`AeroDynasty/ViewModels/Settings/NewGameViewModel.cs`, hosted
under the "Settings" section) calls, on `Start New Game`:

```csharp
SaveGameManager.NewGame(SelectedAirline, SelectedStartingYear, SelectedHub);
CloseRequest?.Invoke();
```

`SaveGameManager.NewGame` is `public static async void`:

```csharp
public static async void NewGame(Airline userAirline, int startYear, Airport hub)
{
    LoadingIndicator.Instance.Show("Creating new game...");
    RenderPendingUi();                                   // forces one render pass so the overlay paints
    try
    {
        GameState.Instance.SetupGameState();                              // sync
        GameState.Instance.CurrentDate = new DateTime(startYear, 1, 1);   // sync
        GameData.Instance.SetupGameData();                                // sync - reloads EVERYTHING again
        // seeds InflationIndex for startYear and scales every airline's cash by it
        GameData.Instance.UserData.Airline =
            GameData.Instance.Airlines.First(a => a.Name == userAirline.Name);   // sync
        GameState.Instance.PauseCommand.Execute(null);      // sync
        await GameData.Instance.InitializeNewGameModifiers();   // has real awaits - see below
        EstablishChosenHub(GameData.Instance.UserData.Airline, hub);   // after: airports now know if they are open
    }
    catch (Exception ex) { GameLogger.Log($"NewGame failed: {ex}"); }   // added 2026-08-29, was previously unhandled
    finally { LoadingIndicator.Instance.Hide(); }
}
```

`InitializeNewGameModifiers()` (reordered 2026-08-29 so activation isn't gated behind the seeding —
see `known_bugs.md` #39):

```csharp
public async Task InitializeNewGameModifiers()
{
    await GameLoadedTasks();     // CheckAreaChanges + CheckIsActive(skip:true) - activates airports/aircraft for the chosen year
    int y = GameState.Instance.CurrentDate.Year;
    GlobalModifiers.CurrentFuelPrice = new Price(GlobalModifiers.FuelPriceMap[y]);
    GlobalModifiers.CurrentGlobalPassengers = GlobalModifiers.GlobalPassengersMap[y];
    await GameTasks.CalculateFuelPrice();
    await GameTasks.CalculateGlobalPassengers();
    await GameTasks.CalculateRouteDemand(true);   // the full O(active-airports²) route-demand sweep
}
```

**Threading reality:** `NewGame` is invoked from a button click, on the UI thread, so it captures the
UI `SynchronizationContext`. Everything before the first `await` (`SetupGameState`, `SetupGameData`,
airline assignment, pause) runs fully synchronously **on the UI thread** — this is the multi-second
freeze. The `await`s inside `InitializeNewGameModifiers` do real background work in places (`GameTasks`
methods use `Task.Run`/`Task.WhenAll` fan-out internally — see `known_bugs.md` #21-#23), but every
`await` continuation resumes back on the captured UI context, so the UI thread is repeatedly handed
orchestration work throughout the load, not just once at the start. `LoadingIndicator`/`LoadingOverlay`
(see `ui_components.md`) papers over this with a spinner that "shows then visually freezes in place" —
it does not make the work non-blocking.

There is no cancellation. A failure past the first `await` (this method is `async void`) previously
vanished silently; it's now caught and written to `GameLogger`'s file
(`%LocalAppData%\AeroDynasty\game.log`) — but the game is left in whatever partial state it reached,
with no unwind.

## 4. Load Game — `SaveGameManager.LoadGame`

Structurally identical threading shape to New Game: `public static async void LoadGame(string filePath)`,
`LoadingIndicator.Show()`, then synchronously `SetupGameData()` + `SetupGameState()` (a full reset,
same as new game) before deserializing the save on top:

```
LoadGame(filePath)
├── SetupGameData() + SetupGameState()      [sync - same reference-data reload as New Game]
├── read + JsonDocument.Parse the save file  [sync]
├── deserialize GameState, Airlines, UserData, GlobalModifiers via custom JsonConverter<T>s
├── await GameData.Instance.GameLoadedTasks()      [CheckAreaChanges + CheckIsActive - re-derives
│                                                    Airport.IsActive etc. for the *loaded* date;
│                                                    does NOT touch CurrentFuelPrice/CurrentGlobalPassengers,
│                                                    which were just restored from the save]
├── await GameTasks.CalculateRouteDemand(true)      [RouteDemands is never saved - always rebuilt]
├── deserialize Airliners, then Routes (grouped by owning airline name)
└── RestoreHubs                                      [after activation and routes, see below]
```

**Hubs (2026-12-10).** `SetupGameData` reloads every airport, so `NewGame` looks the wizard's hub up again
by ICAO and period (ICAO codes are not unique). On load, `RestoreHubs` reads each airline's `Hubs` apart
from `AirlineConverter`, resolving ICAO as routes do (`ResolveAirportByICAO`). A save without `Hubs`
predates them: the player gets the airport most of their routes touch, or none without routes.

Same freeze profile as New Game. `RouteDemands` and the daily/monthly task registrations are *not*
explicitly reset before this runs — `GameState._dailyTasks`/`_monthlyTasks` were populated once, in
`GameData`'s constructor, and are never touched again by either New Game or Load Game (append-only
lists, no clear step) — see §7.

## 5. Save Game — `SaveGameManager.SaveGame`

Also fully synchronous (`public static void SaveGame(string filePath)`, no `async` at all): pauses the
game if running, serializes `GameDataHolder`/`GameStateHolder` (airlines, airliners, routes grouped by
owner, user data, global modifiers) to JSON via the same custom converters, writes the file, resumes at
the previous speed. Blocks the UI thread for the duration — typically shorter than New/Load since
nothing needs re-parsing from `Assets/`, but still on the UI thread.

## 6. The simulation clock — `GameState.StartGameTimer`

Started from `SetSpeed(int)`, itself called from a `PlayButton` command click — **on the UI thread**:

```csharp
private void SetSpeed(int speed)
{
    GameSpeed = ...;
    if (IsPaused)
    {
        IsPaused = false;
        _pauseTokenSource = new CancellationTokenSource();
        StartGameTimer(_pauseTokenSource.Token);   // async void - captures the UI SynchronizationContext here
    }
}
```

`StartGameTimer` is `private async void`, an infinite loop until the token is cancelled:

```csharp
while (true)
{
    var tasksToWait = new List<Task> { Task.Delay(tickDelayMs, cancelToken) };
    tasksToWait.AddRange(_dailyTasks.Select(task => task()));   // invoked HERE, on the UI thread
    await Task.WhenAll(tasksToWait);
    CurrentDate = CurrentDate.AddDays(1);
    if (new month) await Task.Run(ExecuteMonthlyTasks);          // this hop IS off-thread
    ...
}
```

Registered daily tasks (`GameData.RegisterGameTasks`): `CalculateRouteExecutions`, `CalculateFuelPrice`,
`CheckIsActive`, `CheckAreaChanges`. Each is a `Func<Task>` — calling `task()` **starts executing the
method's synchronous prefix immediately, on whatever thread called it** — here, the UI thread, because
`StartGameTimer`'s loop never left the UI `SynchronizationContext`. Where a task does real off-thread
work internally (e.g. `CalculateRouteExecutions`'s `RunBatched`/`Task.Run` fan-out, per `known_bugs.md`
#21-#23), its `await` continuations still resume on the UI thread by default, because that's the
context `StartGameTimer` captured.

This is deliberate, not accidental: `GameTasks.CalculateRouteExecutions` mutates `Airline.CashBalance`,
`RouteStatistics`, etc., and WPF requires an `ObservableCollection`/bound `INotifyPropertyChanged`
object to be mutated on the thread the UI is bound from — so today's design keeps the simulation on the
UI thread specifically so those mutations are legal. **That is the coupling
[game_lifecycle_plan.md](game_lifecycle_plan.md) sets out to break**, using
`BindingOperations.EnableCollectionSynchronization` and dispatcher-marshalled property notifications
instead of "just run it on the UI thread."

Monthly tasks (`CalculateGlobalPassengers`, `CalculateInflation`, `CalculateRouteDemand`,
`ResearchManager.ProcessMonthly`) run inside `Task.Run(ExecuteMonthlyTasks)`, so they're genuinely
off-thread — but the tick loop `await`s that `Task.Run` before continuing, and a large enough one (the
January full route-demand sweep) is a real stall either way (`known_bugs.md` #29, #30): the *clock*
correctly waits off-thread, but a slow enough monthly pass (large GC pause on ~1.4M short-lived
objects) has been observed to visibly stall the whole app, not just the date — #30 is still an open,
unconfirmed root cause, currently mitigated only by switching to Server GC.

`PauseGame()` just cancels `_pauseTokenSource`, which makes the in-flight `Task.Delay` throw
`TaskCanceledException`, breaking the loop. There's no distinction today between "pause" (temporary,
resumable at the same point) and "stop/unload" (tear down for good) — both look the same, a cancelled
token and `IsPaused = true`.

## 7. State that survives across games today (unload risks)

None of this is cleared by either `SetupGameData()` or `SetupGameState()`:

- **`GameState._dailyTasks` / `_monthlyTasks`** — populated once by `GameData.RegisterGameTasks()`,
  called only from `GameData`'s constructor. Because `GameData.Instance` only ever constructs once per
  process, this hasn't yet caused visible double-registration — but nothing stops it if
  `SetupGameData()` were ever called on an already-constructed instance in a code path that also
  re-ran `RegisterGameTasks()`.
- **`RouteDemandScheduler`'s static shadow-build state** (`_shadowTargetDate`, `_shadowBuildTask`,
  `_shadowLookup`, `_shadowList`) — a `Task.Run` fire-and-forget precompute for the next
  January-boundary route-demand sweep, started up to `PrecomputeLeadDays` (7) days ahead.
  **`known_bugs.md` #29's still-open trailer note**: this state is never reset by New Game or Load
  Game, so a precompute started in a previous session/game can in principle outlive a Load→New Game
  transition and race the fresh setup. Flagged there, not yet fixed.
- **VM-held subscriptions to the singletons** — e.g. `Airports.AirportsMapViewModel` subscribes to
  `GameState.Instance.PropertyChanged` and requires the owning shell
  (`AirportsViewModel.CurrentDetailContent`'s setter) to call `Detach()` when navigated away from (see
  `workflow.md`, "Cleanup for VMs that subscribe to a permanent singleton's events"). This pattern
  exists per-VM today; there's no single "the game just ended, everyone detach" signal.

## 8. Summary

```mermaid
stateDiagram-v2
    [*] --> Shell : App boots
    Shell --> Shell : GameData.Instance first touched here\n(SetupGameData runs, UI thread, before window paints)
    Shell --> Shell : New Game / Load Game\n(SetupGameData + SetupGameState run again,\nfully sync, UI thread blocked)
    note right of Shell
      One shell, one MainWindowViewModel.CurrentContent.
      No separate "main menu" or "loading" state.
      GameIsLoaded just enables/disables nav buttons.
      No "quit to menu" concept - New Game can be
      triggered while another game is already running.
    end note
```

See [game_lifecycle_plan.md](game_lifecycle_plan.md) for the proposed replacement.
