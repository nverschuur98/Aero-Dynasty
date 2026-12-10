using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AeroDynasty.Core.Utilities
{
    internal class GameTasks
    {
        // Both stateless, so the parallel route groups can share them.
        private static readonly IDemandAllocationEngine _demandEngine = new DemandAllocationEngine();
        private static readonly IFlightCostService _flightCosts = new FlightCostService();

        // The last year whose cost environment was written to the game log.
        private static int _loggedCostYear;

        internal static async Task TestTask()
        {
            Console.WriteLine("Entering Test Task");
            await Task.Delay(900);
            Console.WriteLine("Finished Test Task");
        }

        /// <summary>
        /// Runs processItem over every item in parallel Task.Run batches (split across
        /// Environment.ProcessorCount cores) - but only once there's enough items to be worth
        /// Task.Run's own scheduling overhead. Below minItemsToParallelize, everything just runs
        /// sequentially on the calling task instead.
        ///
        /// This matters a lot more here than it would in most apps: the game loop bursts a handful of
        /// Task.Run calls every single simulated day (route execution batching, route demand
        /// recalculation, etc.) and then goes idle until the next tick - a bursty, not sustained, load
        /// pattern. When a burst needs more worker threads than are currently warm, the CLR ThreadPool
        /// injects new ones at a deliberately throttled rate (its "hill-climbing" algorithm adds
        /// roughly one thread every several hundred ms, to avoid a thread-explosion under a genuine
        /// sustained spike) - which was measured costing 400-500ms on a day with only 4 route-groups
        /// to process, i.e. almost entirely scheduling overhead, not actual work. App.xaml.cs now
        /// pre-warms the pool at startup so that shouldn't bite any more regardless, but avoiding the
        /// fan-out for genuinely small workloads is the other, complementary half of the fix - it's
        /// also just faster on its own merits (no thread hop at all) for the common case of a handful
        /// of items, which is most days for most of this game's realistic early-to-mid-game route
        /// counts.
        /// </summary>
        private static async Task RunBatched<T>(IReadOnlyList<T> items, Action<T> processItem, int minItemsToParallelize = 8)
        {
            if (items.Count == 0)
                return;

            if (items.Count < minItemsToParallelize)
            {
                foreach (T item in items)
                    processItem(item);
                return;
            }

            int logicalCores = Environment.ProcessorCount;
            int batchSize = Math.Max(1, items.Count / logicalCores);
            var tasks = new List<Task>();

            for (int i = 0; i < items.Count; i += batchSize)
            {
                List<T> batch = items.Skip(i).Take(batchSize).ToList();
                tasks.Add(Task.Run(() =>
                {
                    foreach (T item in batch)
                        processItem(item);
                }));
            }

            await Task.WhenAll(tasks);
        }

        /// <summary>
        /// Task to calculate all executed/scheduled routes in the game
        /// </summary>
        /// <returns></returns>
        internal static async Task CalculateRouteExecutions()
        {
#if DEBUG
            var stopwatch = Stopwatch.StartNew();
#endif

            // Get the current day and what flying costs on it
            DateTime currentDate = GameState.Instance.CurrentDate;
            DayOfWeek currentDay = currentDate.DayOfWeek;
            CostEnvironment costEnvironment = FlightInputs.GetCostEnvironment(currentDate);

            // Once per game year, so the figures costs are worked out with can be checked
            if (currentDate.Year != _loggedCostYear)
            {
                _loggedCostYear = currentDate.Year;
                GameLogger.Log($"Cost environment {costEnvironment}");
            }

            List<RouteDemand> routeDemands = GameData.Instance.RouteDemands;

            // Check if routeDemands is not empty or null
            if (routeDemands == null || routeDemands.Count == 0)
                return;

            // Collect all RouteLegs that have flights today, with their parent Route and RouteSchedule
            // (the specific flight this leg belongs to - needed to update its own Statistics, see below)
            var allRouteLegs = GameData.Instance.Routes
                .SelectMany(route => route.ScheduledFlights, (route, schedule) => new { Route = route, Schedule = schedule })
                .SelectMany(rs => new List<(Route Route, RouteSchedule Schedule, RouteLeg Leg)>
                {
            (rs.Route, rs.Schedule, rs.Schedule.Outbound),
            (rs.Route, rs.Schedule, rs.Schedule.Inbound)
                })
                .Where(rl => rl.Leg.ArrivalDay == currentDay)
                .ToList();

            // Group all RouteLegs by (Origin, Destination)
            var groupedLegs = allRouteLegs
                .GroupBy(rl => (rl.Leg.Origin, rl.Leg.Destination))
                .ToList();

            // Snapshot into a lookup ONCE per day, under one brief lock, scoped to only the pairs
            // today's groups actually need - not a lock+O(n) linear FirstOrDefault scan PER
            // route-group (which used to serialize every one of the day's parallel batches against
            // every other batch for that one step - see RunBatched's own doc comment for the specific
            // regression this caused), and not an unscoped dictionary over the *entire* RouteDemands
            // list either (RouteDemands represents world-wide demand across every active airport
            // pair, which can be far larger than the handful of pairs this specific airline actually
            // flies - building a full dictionary from it every single day would mean this method's
            // cost keeps growing with the size of the game world even though the actual work here
            // doesn't). neededKeys is cheap to build (groupedLegs is already small) and turns the one
            // remaining full-list pass into "check membership in a small set" per item rather than
            // "hash and insert every item into a dictionary nobody but a few entries of will ever be
            // read from". A persistent, incrementally-maintained index would remove even this one
            // full-list pass, which is worth reconsidering if RouteDemands ever grows large enough
            // for even this scoped scan to matter - not needed for the regression actually reported.
            HashSet<(Airport, Airport)> neededKeys = new HashSet<(Airport, Airport)>(groupedLegs.Select(g => g.Key));
            Dictionary<(Airport, Airport), RouteDemand> routeDemandLookup;

            lock (routeDemands)
            {
                routeDemandLookup = routeDemands
                    .Where(rd => rd != null && rd.Origin != null && rd.Destination != null && neededKeys.Contains((rd.Origin, rd.Destination)))
                    .GroupBy(rd => (rd.Origin, rd.Destination))
                    .ToDictionary(g => g.Key, g => g.First());
            }

            // See RunBatched's own doc comment - this only actually spins up Task.Run batches once
            // there's enough groups to be worth it (8+ by default), which most days, for most of this
            // game's realistic route counts, there aren't. That's the fix for the specific case
            // reported ("4 groups completed in 501 ms"): 4 groups now just runs sequentially, with no
            // thread-hop overhead at all.

            // Groups can run on several threads at once and Airline.addCash is not thread-safe, so no
            // batch touches an airline's cash: each leg only queues its balance here.
            ConcurrentQueue<(Airline Owner, Price Balance)> legBalances = new ConcurrentQueue<(Airline Owner, Price Balance)>();

            // The same goes for an airliner's km: one airliner can fly legs in two groups on one day.
            ConcurrentQueue<(Airliner Airliner, double Km)> legDistances = new ConcurrentQueue<(Airliner Airliner, double Km)>();

            // Taken here, on the calling thread, for every airline flying today (known bug #37)
            Dictionary<Airline, FlightInputs.AirlineStanding> standings = allRouteLegs
                .Select(l => l.Route.Owner)
                .Distinct()
                .ToDictionary(owner => owner, FlightInputs.AirlineStanding.Of);

            await RunBatched(groupedLegs, group => ProcessRouteGroup(group, currentDay, currentDate, costEnvironment, standings, routeDemandLookup, legBalances, legDistances));

            // Every batch has finished - book one total per airline, on this thread only.
            foreach (var ownerBalances in legBalances.GroupBy(l => l.Owner))
                ownerBalances.Key.addCash(ownerBalances.Select(l => l.Balance).Aggregate((total, balance) => total + balance));

            foreach (var (airliner, km) in legDistances)
                airliner.AddKmFlown(km);

#if DEBUG
            stopwatch.Stop();

            // Debug.WriteLine (shows in Visual Studio's Output window) rather than Console.WriteLine
            // (invisible in a normal run - no console attached) - only above a threshold, same
            // reasoning as GameState's own tick-timing log, so this doesn't add a line for every
            // single one of a year's 365 days when it's running fine.
            if (stopwatch.ElapsedMilliseconds > 20)
                Debug.WriteLine($"[GameTasks] CalculateRouteExecutions: {groupedLegs.Count} groups completed in {stopwatch.ElapsedMilliseconds} ms.");
#endif
        }

        /// <summary>
        /// One (Origin, Destination) city-pair's worth of a day's simulation - dividing the demand
        /// over its flights (see DemandAllocationEngine), then writing each leg's boarding results into
        /// its own Statistics and queueing its balance for the owning airline (the caller books the
        /// cash, see there). Extracted out of CalculateRouteExecutions
        /// so it can be handed to RunBatched as a plain per-item action instead of being written
        /// inline inside a Task.Run closure.
        /// </summary>
        private static void ProcessRouteGroup(
            IGrouping<(Airport Origin, Airport Destination), (Route Route, RouteSchedule Schedule, RouteLeg Leg)> group,
            DayOfWeek currentDay, DateTime currentDate, CostEnvironment costEnvironment,
            IReadOnlyDictionary<Airline, FlightInputs.AirlineStanding> standings,
            Dictionary<(Airport, Airport), RouteDemand> routeDemandLookup,
            ConcurrentQueue<(Airline Owner, Price Balance)> legBalances,
            ConcurrentQueue<(Airliner Airliner, double Km)> legDistances)
        {
            int totalDemand = 0;

            // O(1), unlocked - routeDemandLookup is a private snapshot built once by the caller,
            // never mutated afterward, so no other thread (or task) can be modifying it while this
            // reads it.
            routeDemandLookup.TryGetValue((group.Key.Origin, group.Key.Destination), out RouteDemand routeDemand);

            // If routeDemand is found, get the demand for the current day; otherwise, totalDemand remains 0
            if (routeDemand != null)
                totalDemand = routeDemand[currentDay];

#if DEBUG
            Console.WriteLine($"{currentDay} - {group.Key.Origin.ICAO}-{group.Key.Destination.ICAO} - Total Demand: {totalDemand}");
#endif

            List<(Route Route, RouteSchedule Schedule, RouteLeg Leg)> legs = group.ToList();

            // The market rate comes from the day's own copy of the fuel price, not the live one the
            // fuel price task may be changing right now (known bug #64).
            // Each leg's service level is read once, so its passengers and its costs cannot disagree
            List<ServiceLevel> serviceLevels = legs.Select(l => l.Route.ServiceLevel).ToList();
            List<DemandOffer> offers = legs.Select((l, i) => FlightInputs.BuildDemandOffer(l.Route.Owner, l.Route.Origin, l.Route.Destination,
                l.Leg.Destination, FlightInputs.GetFares(l.Route), l.Leg.AssignedAirliner.GetSeats, costEnvironment.FuelPrice,
                serviceLevels[i], standings[l.Route.Owner])).ToList();
            IReadOnlyList<IReadOnlyDictionary<CabinClass, int>> passengers =
                _demandEngine.Allocate(totalDemand, offers);

            Dictionary<RouteLeg, ServiceLevel> serviceLevelByLeg = Enumerable.Range(0, legs.Count)
                .ToDictionary(i => legs[i].Leg, i => serviceLevels[i]);

            // Every leg's own per-class results, written to Statistics/cash below.
            Dictionary<RouteLeg, Dictionary<CabinClass, ClassBoardingResult>> classResultsByLeg =
                new Dictionary<RouteLeg, Dictionary<CabinClass, ClassBoardingResult>>();

            for (int i = 0; i < legs.Count; i++)
            {
                Route route = legs[i].Route;
                RouteLeg leg = legs[i].Leg;
                DemandOffer offer = offers[i];

                classResultsByLeg[leg] = passengers[i].ToDictionary(p => p.Key, p => new ClassBoardingResult
                {
                    Passengers = p.Value,
                    AvailableSeats = leg.AssignedAirliner.GetSeats(p.Key),
                    TicketIncome = p.Value * route.GetTicketPrice(p.Key),
                    DemandMultiplier = offer.Cabins[p.Key].DemandMultiplier
                });
            }

            foreach (var (route, schedule, leg) in legs)
            {
                Dictionary<CabinClass, ClassBoardingResult> classResults = classResultsByLeg[leg];

                Airliner airliner = leg.AssignedAirliner;
                FlightCostBreakdown costs = _flightCosts.Calculate(
                    FlightInputs.BuildCostInput(route.Distance, leg.FlightDuration, airliner.Model, airliner.ProductionDate,
                        serviceLevelByLeg[leg], classResults.ToDictionary(r => r.Key, r => r.Value.Passengers), costEnvironment.Rates),
                    costEnvironment);

                // Update this specific flight's own statistics - Route.RouteStatistics is now a
                // computed rollup of every ScheduledFlights entry's Statistics (see
                // RouteSchedule.Statistics), not something updated directly; it would otherwise be a
                // fresh throwaway object discarded immediately after this call.
                schedule.Statistics.UpdateCurrentMonth(currentDate, classResults, costs);

                Price ticketIncome = new Price(classResults.Values.Sum(r => r.TicketIncome.Amount));
                Price balance = ticketIncome + costs.Total;

                // Booked on the airline's balance once all groups are done
                legBalances.Enqueue((route.Owner, balance));
                legDistances.Enqueue((airliner, route.Distance));

#if DEBUG
                int filledPassengers = classResults.Values.Sum(r => r.Passengers);
                Console.WriteLine($"{currentDay} - {leg.Origin.ICAO}-{leg.Destination.ICAO} - Departure: {leg.DepartureTime}, Pax: {filledPassengers}, Profit: {balance}");
#endif
            }
        }


        /// <summary>
        /// Task to calculate the daily fuel price
        /// </summary>
        /// <returns></returns>
        internal static async Task CalculateFuelPrice()
        {
            // Call to update the fuel price based on the current year
            GameData.Instance.GlobalModifiers.UpdateFuelPrice(GameState.Instance.CurrentDate.Year);
        }

        internal static async Task CalculateGlobalPassengers()
        {
            GameData.Instance.GlobalModifiers.UpdateGlobalPassengers(GameState.Instance.CurrentDate.Year);
        }

        /// <summary>
        /// Once a year (January), compounds GlobalModifiers.InflationIndex by that year's inflation
        /// rate. Sibling of CalculateFuelPrice/CalculateGlobalPassengers - world economic drift.
        /// </summary>
        internal static async Task CalculateInflation()
        {
            DateTime now = GameState.Instance.CurrentDate;
            if (now.Month != 1)
                return;

            if (GameData.Instance.Inflations.TryGetValue(now.Year, out double rate))
                GameData.Instance.GlobalModifiers.ApplyInflation(rate);
        }

        internal static async Task DeliverAircraft()
        {
            // On the UI thread: it adds to GameData.Airliners, which open screens listen to
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => new FleetService().DeliverDue());
        }

        /// <summary>
        /// The used airliner market's month: listings are sold or expire and new ones appear. Monthly tasks
        /// run off the UI thread, and the market's list is bound to screens, so the work is handed back to it.
        /// </summary>
        internal static async Task RefreshUsedMarket()
        {
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => new UsedMarketService().Refresh());
        }

        /// <summary>
        /// Task to check on newly available aircraftmodels and airports
        /// Based on the _PeriodModel class
        /// </summary>
        /// <param name="skipRouteDemandReactions">
        /// True only from GameData.GameLoadedTasks (New Game/Load Game startup, before either of those
        /// callers immediately runs an explicit, properly-parallelized GameTasks.CalculateRouteDemand(true)
        /// full sweep anyway). On a fresh start, every one of potentially thousands of airports
        /// transitions inactive->active in this single call, since it's the first time activity has
        /// ever been checked - even batched into one RecalculateRouteDemandForAirports call (see its own
        /// doc comment), that many airports processed sequentially (deliberately not parallel, for
        /// correctness - also explained there) would still be real, avoidable work when the forced full
        /// sweep that follows is going to compute the exact same result anyway, properly parallelized.
        /// During ordinary daily play this stays false and the reaction still fires normally for
        /// whichever (usually few) airports open/close on their own that day.
        /// </param>
        /// <returns></returns>
        internal static async Task CheckIsActive(bool skipRouteDemandReactions = false)
        {
            //Get the current Date
            DateTime currentDate = GameState.Instance.CurrentDate;

            await CheckAirportActivations(currentDate, skipRouteDemandReactions);
            await GameData.Instance.AircraftModels.CheckIsActiveForAllAsync(currentDate);

            // Execute airport expansions that match the current date
            await GameData.Instance.Airports.CheckExpansionsForAllAsync(currentDate);

            // Re-evaluate every route's per-class availability (see Route.CheckClassAvailability) -
            // a no-op today since nothing but the player's own manual toggle changes it, but this is
            // what makes the planned technology-unlock-by-year system pick up automatically once it
            // starts setting a class' StartDate to a real year.
            foreach (Route route in GameData.Instance.Routes)
                route.CheckClassAvailability(currentDate);
        }

        /// <summary>
        /// Like Airport's own (generic) CheckIsActiveForAllAsync, but also reacts to the false->true/
        /// true->false transition for each one: every airport that newly activated or deactivated
        /// today is collected and handed, together, to RecalculateRouteDemandForAirports in one call -
        /// see that method's own doc comment for why batching same-day changes together (rather than
        /// firing one independent operation per airport) matters. Airport-specific (unlike the generic
        /// extension, which AircraftModel also uses and has no route-demand concept to react to), so
        /// this lives here in GameTasks rather than on _PeriodModel/PeriodModelExtensions.
        /// </summary>
        private static async Task CheckAirportActivations(DateTime currentDate, bool skipRouteDemandReactions)
        {
            List<Airport> airports = GameData.Instance.Airports.ToList();
            List<Airport> newlyActive = new List<Airport>();
            List<Airport> newlyInactive = new List<Airport>();

            foreach (Airport airport in airports)
            {
                bool wasActive = airport.IsActive;
                airport.CheckIsActive(currentDate);

                if (airport.IsActive == wasActive || skipRouteDemandReactions)
                    continue;

                if (airport.IsActive)
                    newlyActive.Add(airport);
                else
                    newlyInactive.Add(airport);
            }

            if (newlyActive.Count + newlyInactive.Count > 1)
            {
                // Confirms/denies exactly this kind of day at a glance in the log - several airports'
                // StartDate/EndDate landing on the same calendar date isn't rare in seed data (batches
                // of airports are often given the same round "opened" date), and see
                // RecalculateRouteDemandForAirports for why that used to cost noticeably more than a
                // single opening.
                GameLogger.Log($"CheckAirportActivations: {currentDate:yyyy-MM-dd} - {newlyActive.Count} airport(s) opened, {newlyInactive.Count} closed, same day: {string.Join(", ", newlyActive.Concat(newlyInactive).Select(a => a.ICAO))}.");
            }

            // Close any route (any airline's, not just the player's) that flies to/from an airport
            // the moment it goes inactive - the actual fix for a route ever being saved while
            // pointing at a closed airport in the first place (previously it just kept "running"
            // indefinitely; see CloseRoutesForClosedAirports' own doc comment for the full story,
            // including why the loader now also tolerates a legacy save that already has one).
            // newlyInactive is always empty during New Game/Load Game startup (skipRouteDemandReactions
            // suppresses populating it above), and no routes exist to close yet at that point anyway.
            CloseRoutesForClosedAirports(newlyInactive);
            MoveHubsFromClosedAirports(newlyInactive, currentDate);

            await RecalculateRouteDemandForAirports(newlyActive, newlyInactive);

            if (skipRouteDemandReactions)
                return;

            // Check whether the January full recalculation needs to start precomputing (or be swapped
            // in) today - see RouteDemandScheduler's own doc comment for why this lives here (daily,
            // not tied to the monthly CalculateRouteDemand task). Also skipped during startup - the
            // explicit forced full sweep that follows covers it, and starting a redundant background
            // precompute here would just be wasted work racing that same forced sweep.
            await RouteDemandScheduler.CheckSchedule(currentDate);
        }

        /// <summary>
        /// Closes every route (any airline's) that uses one of the given now-inactive airports as its
        /// Origin or Destination, through RouteService.Close - the same cleanup as a player-initiated delete.
        ///
        /// This is the actual fix for a route being able to reference a closed airport at all: an
        /// airport's active/inactive state is purely a function of its _PeriodModel dates, so without
        /// this, a route could keep being simulated indefinitely against an airport whose real-world
        /// history says it closed years ago - and worse, a save made in that state couldn't be loaded
        /// back (RouteConverter.Read has to resolve both endpoints; see its own comment on why it
        /// still tolerates a missing endpoint gracefully rather than throwing, purely as a safety net
        /// for saves made before this method existed - going forward, that situation should never
        /// arise in the first place, because it's fixed here, the moment it happens during play).
        /// </summary>
        private static void CloseRoutesForClosedAirports(List<Airport> closedAirports)
        {
            if (closedAirports.Count == 0)
                return;

            HashSet<Airport> closedSet = new HashSet<Airport>(closedAirports);

            List<Route> affectedRoutes = GameData.Instance.Routes
                .Where(r => closedSet.Contains(r.Origin) || closedSet.Contains(r.Destination))
                .ToList();

            if (affectedRoutes.Count == 0)
                return;

            IRouteService routeService = new RouteService();

            foreach (Route route in affectedRoutes)
                routeService.Close(route);

            GameLogger.Log($"CheckAirportActivations: closed {affectedRoutes.Count} route(s) using now-inactive airport(s) {string.Join(", ", closedAirports.Select(a => a.ICAO))}: {string.Join(", ", affectedRoutes.Select(r => r.Name))}.");
        }

        /// <summary>
        /// A hub (any airline's) on a now-inactive airport follows a relocation - another entry with the
        /// same ICAO that is open today - and is otherwise removed. Moving is not opening a new hub, so
        /// it keeps its date and bypasses HubService.Establish. Routes do not follow: see
        /// <see cref="CloseRoutesForClosedAirports"/>.
        /// </summary>
        private static void MoveHubsFromClosedAirports(List<Airport> closedAirports, DateTime currentDate)
        {
            if (closedAirports.Count == 0)
                return;

            HashSet<Airport> closedSet = new HashSet<Airport>(closedAirports);

            foreach (Airline airline in GameData.Instance.Airlines)
            {
                // Backwards, so removing a hub does not shift the ones still to check.
                for (int i = airline.Hubs.Count - 1; i >= 0; i--)
                {
                    AirlineHub hub = airline.Hubs[i];

                    if (!closedSet.Contains(hub.Airport))
                        continue;

                    Airport successor = GameData.Instance.Airports.FirstOrDefault(a => a.ICAO == hub.Airport.ICAO && a.IsActive);

                    // Already a hub there (only possible with several hubs): drop this one instead of doubling it.
                    if (successor != null && !airline.Hubs.Any(h => h.Airport == successor))
                    {
                        airline.Hubs[i] = new AirlineHub(successor, hub.Since);
                        GameLogger.Log($"CheckAirportActivations: {currentDate:yyyy-MM-dd} - {airline.Name}'s hub moved from {hub.Airport.Name} to {successor.Name} ({successor.ICAO}).");
                    }
                    else
                    {
                        airline.Hubs.RemoveAt(i);
                        GameLogger.Log($"CheckAirportActivations: {currentDate:yyyy-MM-dd} - {airline.Name} lost its hub at {hub.Airport.Name} ({hub.Airport.ICAO}), which closed.");
                    }
                }
            }
        }

        /// <summary>
        /// Task to check if there is an area that needs changing to an other country
        /// </summary>
        /// <returns></returns>
        internal static async Task CheckAreaChanges()
        {
            DateTime currentDate = GameState.Instance.CurrentDate;
            List<AreaChange> changesToExecute = GameData.Instance.AreaChanges.Where(c => c.ChangeDate <= currentDate).ToList();

            // If nothing to change, exit
            if (changesToExecute.Count() <= 0)
            {
                return;
            }

            // Execute changes
            await Task.Run(() =>
            {
                List<AreaChange> changesToRemove = new List<AreaChange>();

                // Execute the change in area
                foreach (AreaChange change in changesToExecute)
                {
                    AreaChangeManager.AssignAreaToCountry(change.Area, change.Country);
                    changesToRemove.Add(change);
                }

                // Remove the change from the change list
                foreach (AreaChange change in changesToRemove)
                {
                    GameData.Instance.AreaChanges.Remove(change);
                }
            });
        }

        /// <summary>
        /// Task to calculate the route demand per month
        /// </summary>
        /// <returns></returns>
        internal static Task CalculateRouteDemand()
        {
            return CalculateRouteDemand(false);
        }

        /// <summary>
        /// Task to calculate the route demand per month. April/November recompute just the routes
        /// already flagged season-influenced (see RecalculateSeasonalRouteDemand) - cheap, awaited
        /// inline. January's full O(active-airports^2) rediscovery sweep - by far the most expensive
        /// task in the game - is handled entirely by RouteDemandScheduler instead of from here: it's
        /// precomputed into an independent "shadow" set well ahead of January 1st and atomically
        /// swapped in the moment that date arrives (see RouteDemandScheduler's own doc comment for the
        /// full reasoning, and GameTasks.CheckIsActive for where it's checked daily), so there's
        /// nothing left for this monthly task to do in January.
        /// </summary>
        /// <param name="forceCalculation">Force the calculation</param>
        /// <returns></returns>
        internal static Task CalculateRouteDemand(bool forceCalculation)
        {
            // New Game/Load Game already run behind a loading screen and need route demand ready
            // before the game is shown - kept awaited/blocking, same as before.
            if (forceCalculation)
            {
                GameLogger.Log($"CalculateRouteDemand: forced full recalculation (New Game/Load Game).");
                return RecalculateFullRouteDemand();
            }

            DateTime currentDate = GameState.Instance.CurrentDate;

            if (currentDate.Month == 4 || currentDate.Month == 11)
            {
                GameLogger.Log($"CalculateRouteDemand: {currentDate:yyyy-MM-dd} is a seasonal recalculation month, starting.");
                return RecalculateSeasonalRouteDemand();
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// April/November's actual work: re-run CalculateBaseDemand/CalculateDailyDemand on just the
        /// routes already flagged season-influenced, dropping any that fall below the demand floor -
        /// no airport-pair sweep at all, since a genuinely new route only needs discovering once a year
        /// (January). Turns this from an O(active-airports^2) operation into O(season-influenced route
        /// count), which is normally a small fraction of all routes - cheap enough to just await inline
        /// on the game's tick loop rather than needing the backgrounding January gets.
        /// </summary>
        private static async Task RecalculateSeasonalRouteDemand()
        {
            var stopwatch = Stopwatch.StartNew();

            double globalPassengers = GameData.Instance.GlobalModifiers.CurrentGlobalPassengers;
            List<RouteDemand> seasonalDemands;

            lock (GameData.Instance.RouteDemands)
            {
                seasonalDemands = GameData.Instance.RouteDemands.Where(d => d.IsSeasonInfluenced).ToList();
            }

            if (seasonalDemands.Count == 0)
            {
                GameLogger.Log("CalculateRouteDemand (seasonal): no season-influenced routes exist yet, nothing to recalculate.");
                return;
            }

            var toRemove = new List<RouteDemand>();

            // RunBatched rather than one Task.Run per item (the previous
            // `seasonalDemands.Select(rd => Task.Run(...))` shape) - with a typical handful of
            // season-influenced routes, that was spinning up that many separate ThreadPool dispatches
            // for what's individually trivial arithmetic, the same class of overkill fan-out that made
            // CalculateRouteExecutions slow (see RunBatched's own doc comment).
            await RunBatched(seasonalDemands, routeDemand =>
            {
                routeDemand.CalculateBaseDemand(globalPassengers);

                if (routeDemand.IsBelowDemandFloor)
                {
                    lock (toRemove)
                        toRemove.Add(routeDemand);
                    return;
                }

                routeDemand.CalculateDailyDemand();
            });

            if (toRemove.Count > 0)
            {
                lock (GameData.Instance.RouteDemands)
                {
                    foreach (RouteDemand routeDemand in toRemove)
                        GameData.Instance.RouteDemands.Remove(routeDemand);
                }
            }

            stopwatch.Stop();
            GameLogger.Log($"CalculateRouteDemand (seasonal, {seasonalDemands.Count} routes, {toRemove.Count} dropped) completed in {stopwatch.ElapsedMilliseconds} ms.");
        }

        /// <summary>
        /// Recomputes (or creates, or removes) the RouteDemand for one ordered (origin,destination)
        /// pair - the single unit of work shared by the full periodic sweep (RunFullRouteDemandSweep,
        /// every active-airport pair), the incremental recalculation triggered when one specific
        /// airport opens/closes (RecalculateRouteDemandForAirportAgainst, just that airport's pairs
        /// against every other active airport), and RouteDemandScheduler.FinishAndSwap's own
        /// gap-patching pass (see its comment for what that catches). Every caller passes its own
        /// routeDemands/routeLookup, so this has no dependency on which one is running - could be
        /// GameData.Instance.RouteDemands directly, or RouteDemandScheduler's in-progress shadow set.
        /// internal rather than private specifically so FinishAndSwap (a different class) can call it.
        /// </summary>
        internal static void RecalculateRouteDemandPair(
            Airport origin, Airport destination, double globalPassengers,
            ConcurrentDictionary<(Airport, Airport), RouteDemand> routeLookup, List<RouteDemand> routeDemands)
        {
            if (destination == origin)
                return;

            // Check if RouteDemand exists, otherwise create it
            bool alreadyExisted = routeLookup.TryGetValue((origin, destination), out RouteDemand routeDemand);

            if (!alreadyExisted)
            {
                // Built and evaluated OUTSIDE any lock, deliberately - this is the expensive part
                // (RouteDemand's constructor computes a great-circle distance plus several dictionary
                // weight lookups), and it's pure, thread-local work against a brand-new object nothing
                // else can see yet, so there's nothing here that needs protecting. RunFullRouteDemandSweep
                // fans this out across several parallel RunBatched threads specifically so this cost is
                // paid concurrently - locking around the computation itself (a mistake an earlier version
                // of this fix made) serializes practically the entire full sweep down to one thread at a
                // time, since a from-empty sweep hits this "doesn't exist yet" branch for nearly every
                // pair - turning a multi-second sweep into a multi-*ten*-second one.
                RouteDemand candidate = new RouteDemand(origin, destination);
                candidate.CalculateBaseDemand(globalPassengers);

                if (candidate.IsBelowDemandFloor)
                    return; // Skip adding unnecessary routes

                if (candidate.Origin == null || candidate.Destination == null)
                    return;

                // Only the "is it still missing, and if so add it" step is inside the lock - the
                // minimum needed to close the actual race. The TryGetValue above is a cheap, unlocked
                // read that can race with another thread doing the exact same check for the exact same
                // pair - specifically, the January background precompute sweep (running unlocked on its
                // own Task.Run) and a same-day incremental airport-open update (RecalculateRouteDemandForAirports,
                // via ApplyToShadow) can both be recalculating against the same shadow lookup at once.
                // Without this, both could see "doesn't exist yet" before either had added it, creating
                // two separate RouteDemand objects for one (Origin, Destination) - silently relying on
                // DeduplicateRouteDemands to clean it up after the fact at swap time instead of never
                // letting it happen. Re-checking once more atomically with the add closes the race at
                // the source without paying for it on the (overwhelmingly common) uncontested case.
                lock (routeDemands)
                {
                    if (routeLookup.TryGetValue((origin, destination), out routeDemand))
                    {
                        alreadyExisted = true; // Another thread won the race - use its entry below instead of ours
                    }
                    else
                    {
                        routeDemands.Add(candidate);
                        routeLookup[(origin, destination)] = candidate;
                        routeDemand = candidate;
                    }
                }
            }

            if (alreadyExisted)
            {
                // Only update demand calculations if RouteDemand already existed - whether from
                // before this call, or because another thread won the race above and added it first.
                routeDemand.CalculateBaseDemand(globalPassengers);

                if (routeDemand.IsBelowDemandFloor)
                {
                    lock (routeDemands)
                    {
                        routeDemands.Remove(routeDemand);
                    }
                    return;
                }
            }

            // Now safe to calculate daily demand
            routeDemand.CalculateDailyDemand();

            // Deliberately no assert/throw on BaseDemand == 0 here. RouteDemand.IsBelowDemandFloor
            // (checked in both branches above) is the single, deliberately time-invariant authority
            // on whether a pair is worth keeping - it tests the fixed BaseFactor, never the
            // passenger-scaled BaseDemand. A pair can clear that floor yet still have
            // (UInt16)(globalPassengers * BaseFactor) truncate to 0 while globalPassengers is low:
            // GlobalData.json's earliest figure is 1946 -> ~95.96, so on a 1946-start game any pair
            // whose BaseFactor lands between the 0.01 floor and 1/95.96 rounds down to zero daily
            // demand for the first year or two, then climbs on its own as passenger numbers grow.
            // That's a valid marginal route, not corruption. This line used to throw an Exception on
            // that case, which aborted the entire New Game / Load Game full sweep - a hard failure
            // manufactured from an expected transient (known_bugs.md #32). Origin/Destination are
            // non-null by construction by this point anyway: the not-yet-added branch checks them
            // before adding, the already-exists branch only ever gets entries from BuildRouteLookup
            // (which filters nulls out), and RunFullRouteDemandSweep does a final null sweep of its
            // own regardless.
        }

        /// <summary>
        /// Builds a locked, materialized snapshot of GameData.Instance.RouteDemands as a lookup keyed
        /// by (Origin, Destination) - shared setup used by both RecalculateFullRouteDemand and
        /// RecalculateRouteDemandForAirport before they start calling RecalculateRouteDemandPair.
        /// </summary>
        private static ConcurrentDictionary<(Airport, Airport), RouteDemand> BuildRouteLookup(List<RouteDemand> routeDemands)
        {
            Dictionary<(Airport, Airport), RouteDemand> snapshot;

            lock (routeDemands)
            {
                snapshot = routeDemands
                    .Where(rd => rd != null && rd.Origin != null && rd.Destination != null) // Ensure RouteDemand and its properties are not null
                    .ToDictionary(rd => (rd.Origin, rd.Destination));
            }

            return new ConcurrentDictionary<(Airport, Airport), RouteDemand>(snapshot);
        }

        /// <summary>
        /// The full O(active-airports^2) rediscovery sweep body - every ordered pair of active
        /// airports is checked, adding newly-qualifying routes and dropping ones that no longer meet
        /// the demand floor. Shared by RecalculateFullRouteDemand (writes directly into the live list,
        /// for the forceCalculation=true path used by New Game/Load Game, already blocking behind a
        /// loading screen) and RouteDemandScheduler's background precompute (writes into an
        /// independent shadow list/lookup, swapped in atomically later) - same "one function, run it
        /// against whichever target" pattern as RecalculateRouteDemandPair itself.
        /// </summary>
        internal static async Task RunFullRouteDemandSweep(ConcurrentDictionary<(Airport, Airport), RouteDemand> routeLookup, List<RouteDemand> routeDemands)
        {
            List<Airport> airports = Airport.GetAirports().Cast<Airport>().ToList();
            double globalPassengers = GameData.Instance.GlobalModifiers.CurrentGlobalPassengers;

            // minItemsToParallelize: 1 - always worth batching here (unlike RunBatched's other call
            // sites), since this is specifically the full O(active-airports^2) sweep: even a modest
            // active-airport count means each of these "items" is itself an O(active-airports) inner
            // loop, never the trivial per-item work RunBatched's default threshold exists to skip.
            await RunBatched(airports, origin =>
            {
                foreach (Airport destination in airports)
                    RecalculateRouteDemandPair(origin, destination, globalPassengers, routeLookup, routeDemands);
            }, minItemsToParallelize: 1);

            lock (routeDemands)
            {
                routeDemands.RemoveAll(r => r == null || r.Origin == null || r.Destination == null);
            }
        }

        /// <summary>
        /// Keeps one entry per (Origin, Destination) pair, dropping the rest - a final safety net
        /// against duplicate RouteDemand entries, applied wherever a full sweep's result is about to
        /// become the live list (see RouteDemandScheduler.FinishAndSwap). The residual risk it guards
        /// against is narrow (a same-instant race between the shadow build's own parallel batches and
        /// an incremental airport-open update targeting the exact same pair, since neither holds
        /// RouteDemandScheduler.MutationGate while the sweep itself is running) but cheap to close off
        /// outright rather than rely on that narrowness alone.
        /// </summary>
        internal static List<RouteDemand> DeduplicateRouteDemands(List<RouteDemand> routeDemands)
        {
            return routeDemands
                .GroupBy(rd => (rd.Origin, rd.Destination))
                .Select(g => g.First())
                .ToList();
        }

        /// <summary>
        /// The forceCalculation=true path (New Game/Load Game) - runs the full sweep directly against
        /// the live list, still awaited/blocking (already shown behind a loading screen, so there's no
        /// benefit to precomputing ahead the way January does). Held behind
        /// RouteDemandScheduler.MutationGate for consistency with every other RouteDemand-mutating
        /// operation, even though nothing else should realistically be running concurrently with a
        /// fresh load.
        /// </summary>
        private static async Task RecalculateFullRouteDemand()
        {
            var stopwatch = Stopwatch.StartNew();

            List<RouteDemand> routeDemands = GameData.Instance.RouteDemands;
            var routeLookup = BuildRouteLookup(routeDemands);

            await RouteDemandScheduler.MutationGate.WaitAsync();
            try
            {
                await RunFullRouteDemandSweep(routeLookup, routeDemands);
            }
            finally
            {
                RouteDemandScheduler.MutationGate.Release();
            }

            stopwatch.Stop();
            GameLogger.Log($"CalculateRouteDemand (full, {routeDemands.Count} routes) completed in {stopwatch.ElapsedMilliseconds} ms.");
        }

        /// <summary>
        /// Applies one airport's incremental recalculation (both directions, against every other given
        /// active airport) to a given routeDemands/routeLookup - shared so the same logic can target
        /// either the live list or an in-progress shadow build (see RecalculateRouteDemandForAirport,
        /// which calls this twice: once for the live list, once via RouteDemandScheduler.ApplyToShadow).
        /// </summary>
        private static void RecalculateRouteDemandForAirportAgainst(
            Airport airport, List<Airport> activeAirports, double globalPassengers,
            ConcurrentDictionary<(Airport, Airport), RouteDemand> routeLookup, List<RouteDemand> routeDemands)
        {
            foreach (Airport other in activeAirports)
            {
                if (other == airport)
                    continue;

                // Both directions - this airport as origin AND as destination - since the full sweep's
                // batching-by-origin doesn't apply here (there's only one airport to fix).
                RecalculateRouteDemandPair(airport, other, globalPassengers, routeLookup, routeDemands);
                RecalculateRouteDemandPair(other, airport, globalPassengers, routeLookup, routeDemands);
            }
        }

        /// <summary>
        /// Recalculates RouteDemand for every pair touching any of <paramref name="opened"/> (both as
        /// origin and as destination, against every other active airport) and removes every entry
        /// touching any of <paramref name="closed"/> - O(opened.Count x active airports), not O(active
        /// airports^2), since only one side of any pair is ever the fixed one. Called once per day from
        /// CheckAirportActivations with *every* airport that flipped _PeriodModel state that day,
        /// rather than being called once per airport.
        ///
        /// That "once per day, not once per airport" shape is deliberate and is the actual fix for a
        /// specific regression: seed data isn't evenly spread - it's common for several airports to
        /// share the exact same StartDate (a round "opened" date given to a batch of them), and the
        /// previous per-airport version fired one fully independent operation per airport - its own
        /// MutationGate acquisition, its own BuildRouteLookup scan over the *entire* RouteDemands list,
        /// its own Task.Run - for every single one. Since they're all serialized through MutationGate
        /// (needed to stop two same-day openings from racing each other's before-mutation snapshot and
        /// both adding a duplicate entry - see the gate's own doc comment), N same-day openings meant N
        /// sequential full setups back to back, which is exactly what showed up as "a random day holds
        /// for a long time" days after the original New-Game-startup version of this same bug was
        /// fixed. One shared snapshot and one gate acquisition, covering every airport that changed
        /// that day, removes the duplication - and CheckAirportActivations logs whenever more than one
        /// airport changes on the same day, so this is directly confirmable in game.log.
        ///
        /// Processed sequentially (not RunBatched) deliberately: opened airports can be each other's
        /// "other" airport (e.g. two airports opening the same day that also form a pair with each
        /// other), so running them in parallel batches against the same shared routeLookup would
        /// reopen exactly the race MutationGate exists to prevent, just one level down. In practice
        /// same-day batches are small (a handful, not thousands - RunBatched's own threshold wouldn't
        /// have kicked in anyway), so sequential costs nothing.
        /// </summary>
        internal static async Task RecalculateRouteDemandForAirports(List<Airport> opened, List<Airport> closed)
        {
            if (opened.Count == 0 && closed.Count == 0)
                return;

            await RouteDemandScheduler.MutationGate.WaitAsync();
            try
            {
                var stopwatch = Stopwatch.StartNew();

                List<RouteDemand> routeDemands = GameData.Instance.RouteDemands;

                if (closed.Count > 0)
                {
                    HashSet<Airport> closedSet = new HashSet<Airport>(closed);

                    lock (routeDemands)
                    {
                        routeDemands.RemoveAll(rd => closedSet.Contains(rd.Origin) || closedSet.Contains(rd.Destination));
                    }

                    RouteDemandScheduler.ApplyToShadow((shadowLookup, shadowList) =>
                    {
                        lock (shadowList)
                        {
                            shadowList.RemoveAll(rd => closedSet.Contains(rd.Origin) || closedSet.Contains(rd.Destination));
                        }

                        foreach ((Airport, Airport) key in shadowLookup.Keys.Where(k => closedSet.Contains(k.Item1) || closedSet.Contains(k.Item2)).ToList())
                            shadowLookup.TryRemove(key, out _);
                    });
                }

                if (opened.Count > 0)
                {
                    double globalPassengers = GameData.Instance.GlobalModifiers.CurrentGlobalPassengers;
                    List<Airport> activeAirports = Airport.GetAirports().Cast<Airport>().ToList();
                    var routeLookup = BuildRouteLookup(routeDemands);

                    foreach (Airport airport in opened)
                        RecalculateRouteDemandForAirportAgainst(airport, activeAirports, globalPassengers, routeLookup, routeDemands);

                    lock (routeDemands)
                    {
                        routeDemands.RemoveAll(r => r == null || r.Origin == null || r.Destination == null);
                    }

                    RouteDemandScheduler.ApplyToShadow((shadowLookup, shadowList) =>
                    {
                        foreach (Airport airport in opened)
                            RecalculateRouteDemandForAirportAgainst(airport, activeAirports, globalPassengers, shadowLookup, shadowList);
                    });
                }

                stopwatch.Stop();
                GameLogger.Log($"CalculateRouteDemand (airport activity: {opened.Count} opened, {closed.Count} closed) completed in {stopwatch.ElapsedMilliseconds} ms.");
            }
            finally
            {
                RouteDemandScheduler.MutationGate.Release();
            }
        }

        // Shared static Random instance
        private static class SharedRandom
        {
            public static readonly Random Instance = new Random();
        }
    }
}
