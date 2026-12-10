using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using static AeroDynasty.Core.Utilities.SaveGameManager;

namespace AeroDynasty.Core.Utilities
{
    public class SaveGameManager
    {

        public class GameDataHolder
        {
            //Game Data
            public UserData UserData { get; set; }
            public GlobalModifiers GlobalModifiers { get; set; }
            public List<Airline> Airlines { get; set; }
            public List<Airliner> Airliners { get; set; }

            // Grouped by owning airline's name rather than a flat list - every Route already belongs
            // to exactly one Airline, so a flat list needed to repeat that airline's name on every
            // single route just to say so again; the grouping key says it once per airline instead.
            public Dictionary<string, List<Route>> Routes { get; set; }

            public List<UsedAircraftListing> UsedMarket { get; set; }

            public void LoadFromGame()
            {
                UserData = GameData.Instance.UserData;
                GlobalModifiers = GameData.Instance.GlobalModifiers;
                Airlines = GameData.Instance.Airlines.ToList();
                Airliners = GameData.Instance.Airliners.ToList();
                Routes = GameData.Instance.Routes.GroupBy(r => r.Owner.Name).ToDictionary(g => g.Key, g => g.ToList());
                UsedMarket = GameData.Instance.UsedListings.ToList();
            }

        }

        public class GameStateHolder
        {
            //Game Data 
            public GameState State { get; set; }

            public void LoadFromGame()
            {
                State = GameState.Instance;
            }

        }

        public static async void NewGame(Airline userAirline, int startYear, Airport hub)
        {
#if DEBUG
            Debug.WriteLine($"[SaveGameManager] NewGame: starting - airline '{userAirline.Name}', year {startYear}.");
            var stopwatch = Stopwatch.StartNew();
#endif
            LoadingIndicator.Instance.Show("Creating new game...");
            RenderPendingUi();

            try
            {
                GameState.Instance.SetupGameState();
                GameState.Instance.CurrentDate = new DateTime(startYear, 1, 1);

                GameData.Instance.SetupGameData();

                // The data files hold 1946 money: bring the price level and every airline's cash to the
                // start year.
                GameData.Instance.GlobalModifiers.InflationIndex = GlobalModifiers.GetPriceLevel(GameData.Instance.Inflations, startYear);
                foreach (Airline airline in GameData.Instance.Airlines)
                    airline.CashBalance = airline.GetStartingCapital(startYear);

                GameData.Instance.UserData.Airline = GameData.Instance.Airlines.First(a => a.Name == userAirline.Name);

                GameState.Instance.PauseCommand.Execute(null);

                Console.WriteLine($"[NewGame] after SetupGameData: CurrentDate={GameState.Instance.CurrentDate:yyyy-MM-dd}, " +
                    $"{GameData.Instance.Airports.Count} airports loaded, {GameData.Instance.Airports.Count(a => a.IsActive)} active " +
                    $"(period sample: {string.Join(", ", GameData.Instance.Airports.Take(3).Select(a => $"{a.ICAO} {a.StartDate:yyyy-MM-dd}..{a.EndDate:yyyy-MM-dd} active={a.IsActive}"))}).");

                // Seeds fuel price/global passengers from the starting year and generates the initial
                // route demand pool - only appropriate for a brand new game (see
                // GameData.InitializeNewGameModifiers). This was previously called without await - a
                // pre-existing fire-and-forget bug that meant this method, and anything after it
                // (including hiding the loading overlay), returned before the route demand
                // recalculation it kicks off had actually finished.
                await GameData.Instance.InitializeNewGameModifiers();

                // Only now do airports know whether they are open, which establishing a hub requires.
                EstablishChosenHub(GameData.Instance.UserData.Airline, hub);

                // Needs the player's airline and the active aircraft types, both known by now
                new UsedMarketService().Refresh();

                Console.WriteLine($"[NewGame] after InitializeNewGameModifiers: CurrentDate={GameState.Instance.CurrentDate:yyyy-MM-dd}, " +
                    $"{GameData.Instance.Airports.Count} airports, {GameData.Instance.Airports.Count(a => a.IsActive)} active, " +
                    $"{GameData.Instance.RouteDemands.Count} route demand entries.");
            }
            catch (Exception ex)
            {
                // This is an async void method - without a catch, any failure past the first await
                // just vanishes into the SynchronizationContext (or is swallowed by a global handler),
                // leaving a half-initialised game with no obvious cause. Log it loudly instead.
#if DEBUG
                Debug.WriteLine($"[SaveGameManager] NewGame: FAILED after {stopwatch.ElapsedMilliseconds} ms - {ex}");
#endif
                GameLogger.Log($"NewGame failed: {ex}");
            }
            finally
            {
                LoadingIndicator.Instance.Hide();
            }
        }

        /// <summary>
        /// Gives the player the hub picked in the wizard. <paramref name="chosen"/> is an object from
        /// before SetupGameData reloaded every airport, so its counterpart is looked up by ICAO and
        /// period - ICAO alone is not unique (see ResolveAirportByICAO). The name only breaks a tie
        /// between entries sharing both; it is not required, as an expansion may have renamed the old object.
        /// </summary>
        private static void EstablishChosenHub(Airline airline, Airport chosen)
        {
            if (chosen == null)
                return;

            Airport airport = GameData.Instance.Airports
                .Where(a => a.ICAO == chosen.ICAO && a.StartDate == chosen.StartDate && a.EndDate == chosen.EndDate)
                .OrderByDescending(a => a.Name == chosen.Name)
                .FirstOrDefault();

            OperationResult result = new HubService().Establish(airline, airport, GameState.Instance.CurrentDate);

            if (!result.Success)
                GameLogger.Log($"NewGame: no hub set for {airline.Name} at {chosen.ICAO} - {result.Reason}");
        }

        /// <summary>
        /// Reads every airline's hubs from the save. Separate from AirlineConverter because airlines are
        /// read before airport activity is known, which resolving an ICAO depends on. A save from before
        /// hubs existed has no "Hubs" at all: the player then gets the airport most of their routes touch
        /// (none without routes), so routes have to be loaded first.
        /// </summary>
        private static void RestoreHubs(JsonElement airlinesElement)
        {
            Airline player = GameData.Instance.UserData.Airline;

            foreach (JsonElement airlineElement in airlinesElement.EnumerateArray())
            {
                string name = airlineElement.GetProperty("Name").GetString();
                Airline airline = GameData.Instance.Airlines.FirstOrDefault(a => a.Name == name);
                if (airline == null)
                    continue;

                if (!airlineElement.TryGetProperty("Hubs", out JsonElement hubs))
                {
                    if (airline == player)
                        EstablishBusiestAirportAsHub(airline);

                    continue;
                }

                // Added directly, not through HubService: a save is restored as it was, not re-judged.
                foreach (JsonElement hub in hubs.EnumerateArray())
                {
                    string icao = hub.GetProperty("ICAO").GetString();
                    Airport airport = ResolveAirportByICAO(icao);

                    if (airport == null)
                    {
                        GameLogger.Log($"LoadGame: skipping unresolvable hub {icao} of {airline.Name}.");
                        continue;
                    }

                    DateTime since = DateTime.ParseExact(hub.GetProperty("Since").GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    airline.Hubs.Add(new AirlineHub(airport, since));
                }
            }
        }

        private static void EstablishBusiestAirportAsHub(Airline airline)
        {
            Airport busiest = GameData.Instance.Routes
                .Where(r => r.Owner == airline)
                .SelectMany(r => new[] { r.Origin, r.Destination })
                .Where(a => a.IsActive)
                .GroupBy(a => a)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();

            if (busiest != null)
                new HubService().Establish(airline, busiest, GameState.Instance.CurrentDate);
        }

        /// <summary>
        /// Forces the UI thread to process a pending render pass before returning, so a just-shown
        /// LoadingIndicator overlay actually paints before the (still-synchronous) work that follows
        /// blocks the thread. This does not make that work run off the UI thread - it only guarantees
        /// the overlay is visible for the duration rather than never appearing at all.
        /// </summary>
        private static void RenderPendingUi()
        {
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
        }

        /// <summary>
        /// Save the current game state to a JSON file
        /// </summary>
        /// <param name="gameData"></param>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public static void SaveGame(string filePath)
        {
#if DEBUG
            Debug.WriteLine($"[SaveGameManager] SaveGame: starting - '{filePath}'.");
            var stopwatch = Stopwatch.StartNew();
#endif
            LoadingIndicator.Instance.Show("Saving game...");
            RenderPendingUi();

            try
            {
                // First check if the game is running
                bool wasPaused = GameState.Instance.IsPaused;

                if (!wasPaused)
                {
                    GameState.Instance.PauseCommand.Execute(null);
                }

                // Save the game data
                GameDataHolder data = new GameDataHolder();
                data.LoadFromGame();
                GameStateHolder state = new GameStateHolder();
                state.LoadFromGame();

                string json;

                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Converters =
                    {

                        new AirlinerConverter(),
                        new UsedAircraftListingConverter(),
                        new CountryConverter(),
                        new AirportConverter(),
                        new RouteConverter(),
                        new RouteScheduleConverter(),
                        new RouteLegConverter(),
                        new AirlineConverter(),
                        new UserDataConverter(),
                        new GlobalModifiersConverter(),
                        new GameStateConverter()
                    }
                };

                try
                {

                    // Combine state and data into a single wrapper object
                    var saveData = new
                    {
                        GameState = state,
                        GameData = data
                    };

                    // Serialize the wrapper object
                    json = JsonSerializer.Serialize(saveData, options);

                    // Ensure the directory for the file exists
                    string directoryPath = Path.GetDirectoryName(filePath);
                    if (!Directory.Exists(directoryPath))
                    {
                        Directory.CreateDirectory(directoryPath);
                    }

                    // Write the JSON content to the file
                    File.WriteAllText(filePath, json);

#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] SaveGame: wrote {json.Length:N0} chars, {data.Airlines.Count} airlines, {data.Airliners.Count} airliners, {data.Routes.Sum(g => g.Value.Count)} routes.");
#endif
                }
                catch (Exception ex)
                {
#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] SaveGame: failed after {stopwatch.ElapsedMilliseconds} ms - {ex}");
#endif
                    throw new Exception($"Error while creating save game: {ex.Message}");
                }

                // Restart the game if it was running - at whatever speed it was already at
                // (PauseGame doesn't reset GameSpeed, only IsPaused), not reset back to 1x.
                if (!wasPaused)
                {
                    GameState.Instance.SetSpeedCommand.Execute(GameState.Instance.GameSpeed);
                }

#if DEBUG
                Debug.WriteLine($"[SaveGameManager] SaveGame: done in {stopwatch.ElapsedMilliseconds} ms.");
#endif
            }
            finally
            {
                LoadingIndicator.Instance.Hide();
            }
        }

        /// <summary>
        /// Load the game state from a JSON file
        /// </summary>
        /// <param name="gameData"></param>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public static async void LoadGame(string filePath)
        {
#if DEBUG
            Debug.WriteLine($"[SaveGameManager] LoadGame: starting - '{filePath}'.");
            var stopwatch = Stopwatch.StartNew();
#endif
            LoadingIndicator.Instance.Show("Loading game...");
            RenderPendingUi();

            try
            {
                // First check if the game is running
                bool wasPaused = GameState.Instance.IsPaused;

                if (!wasPaused)
                {
                    GameState.Instance.PauseCommand.Execute(null);
                }

                // Before loading all the gamedata, reset all the Game to the initial state
                GameData.Instance.SetupGameData();
                GameState.Instance.SetupGameState();

                // Load the game data
                try
                {
                    // Read the JSON from the file
                    string json = File.ReadAllText(filePath);

#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] LoadGame: read {json.Length:N0} chars from disk at {stopwatch.ElapsedMilliseconds} ms.");
#endif

                    // Deserialize the data into the GameDataHolder
                    var options = new JsonSerializerOptions
                    {
                        Converters =
                            {
                                new AirlinerConverter(),
                                //new CountryConverter(),
                                //new AirportConverter(),
                                new RouteConverter(),
                                new RouteLegConverter(),
                                new AirlineConverter(),
                                new UserDataConverter(),
                                new GlobalModifiersConverter(),
                                new GameStateConverter()
                            }
                    };

                    // Parse the JSON document
                    JsonDocument doc = JsonDocument.Parse(json);
                    JsonElement root = doc.RootElement;
                    JsonElement state = root.GetProperty("GameState");
                    JsonElement data = root.GetProperty("GameData");

                    // Deserialize each JSON element separately using the corresponding converter
                    var gameState = JsonSerializer.Deserialize<GameState>(state.GetProperty("State").GetRawText(), options);

                    // Restores CurrentFuelPrice/CurrentGlobalPassengers to their exact saved values -
                    // both are smoothed, path-dependent values that drift slowly over real gameplay
                    // (see GlobalModifiers.UpdateFuelPrice/UpdateGlobalPassengers), so this has to be a
                    // real restore, not a reset to the year's raw baseline. Read before the airlines:
                    // their research budget cap follows the restored InflationIndex.
                    var globalModifiers = JsonSerializer.Deserialize<GlobalModifiers>(data.GetProperty("GlobalModifiers").GetRawText(), options);

                    var airlines = JsonSerializer.Deserialize<List<Airline>>(data.GetProperty("Airlines").GetRawText(), options);
                    var userData = JsonSerializer.Deserialize<UserData>(data.GetProperty("UserData").GetRawText(), options);

#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] LoadGame: core data (state/airlines/userData/globalModifiers) deserialized at {stopwatch.ElapsedMilliseconds} ms - {airlines.Count} airlines, date {gameState.CurrentDate:yyyy-MM-dd}.");
#endif

                    // Date-driven consistency checks only (area ownership, airport/aircraft activation) -
                    // does NOT touch CurrentFuelPrice/CurrentGlobalPassengers, which were just restored
                    // to their exact saved state instead of reset. See GameData.GameLoadedTasks vs.
                    // GameData.InitializeNewGameModifiers.
                    await GameData.Instance.GameLoadedTasks();

#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] LoadGame: GameLoadedTasks (area/activation checks) done at {stopwatch.ElapsedMilliseconds} ms.");
#endif

                    // RouteDemands is never saved - it's fully rebuilt from GameData.Instance.Airports
                    // and CurrentGlobalPassengers (just restored above to its exact saved value), and
                    // regenerating it is what actually determines which (Origin, Destination) pairs are
                    // "live" right now anyway (see GameTasks.CalculateRouteDemand's threshold logic) -
                    // so persisting the list would just be a large, redundant snapshot of something
                    // this recomputes correctly on its own. This was tried the other way (saving just
                    // the pair list) and turned out to be the single biggest contributor to both save
                    // size and load time, since every pair needed its own linear Airports scan to
                    // resolve back to live Airport objects.
                    await GameTasks.CalculateRouteDemand(true);

#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] LoadGame: route demand rebuilt at {stopwatch.ElapsedMilliseconds} ms - {GameData.Instance.RouteDemands.Count} entries.");
#endif

                    // After the data is set and checked with GameLoadedTasks, load the remaining change data
                    var airliners = JsonSerializer.Deserialize<List<Airliner>>(data.GetProperty("Airliners").GetRawText(), options);

                    // Routes is grouped by owning airline name (see GameDataHolder.Routes) rather than a
                    // flat array, so each group is deserialized separately with a RouteConverter that
                    // already knows its owner from the group's key - a fresh, minimal options set per
                    // group, not a copy of `options`, for the same reason RouteConverter.Read gives
                    // RouteScheduleConverter a fresh options set: copying `options` would carry over the
                    // plain, no-context RouteConverter already registered there for writing, and since
                    // JsonSerializerOptions resolves a type's converter to the first match in the list,
                    // that contextless one would shadow this one.
                    foreach (JsonProperty airlineGroup in data.GetProperty("Routes").EnumerateObject())
                    {
                        Airline routeOwner = GameData.Instance.Airlines.FirstOrDefault(a => a.Name == airlineGroup.Name);
                        if (routeOwner == null)
                            continue;

                        var routeOptions = new JsonSerializerOptions();
                        routeOptions.Converters.Add(new RouteConverter(routeOwner));

                        JsonSerializer.Deserialize<List<Route>>(airlineGroup.Value.GetRawText(), routeOptions);
                    }

                    RestoreHubs(data.GetProperty("Airlines"));

                    // A save from before the used market has none: it starts with a freshly filled one.
                    if (data.TryGetProperty("UsedMarket", out JsonElement usedMarket))
                    {
                        var listingOptions = new JsonSerializerOptions();
                        listingOptions.Converters.Add(new UsedAircraftListingConverter());

                        JsonSerializer.Deserialize<List<UsedAircraftListing>>(usedMarket.GetRawText(), listingOptions);
                    }
                    else
                    {
                        new UsedMarketService().Refresh();
                    }

#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] LoadGame: done in {stopwatch.ElapsedMilliseconds} ms - {airliners.Count} airliners, {GameData.Instance.Routes.Count} routes.");
#endif
                }
                catch (Exception ex)
                {
#if DEBUG
                    Debug.WriteLine($"[SaveGameManager] LoadGame: failed after {stopwatch.ElapsedMilliseconds} ms - {ex}");
#endif
                    throw new Exception($"Error while loading the save game: {ex.Message}");
                }
            }
            finally
            {
                LoadingIndicator.Instance.Hide();
            }
        }

        /// <summary>
        /// Resolves a saved ICAO string back to the actual Airport object it refers to - NOT simply
        /// `GameData.Instance.Airports.FirstOrDefault(a => a.ICAO == icao)`, because AirportData.json's
        /// ICAO codes aren't unique: a real-world airport that relocated or was rebuilt (Frankfurt's
        /// airfield moving from Rebstock to Rhine-Main in 1936 is the concrete case that surfaced this -
        /// both entries carry ICAO "EDDF", one Period ending in 1936, the other starting then) is
        /// modeled as two - or more; 191 ICAO codes across the current seed data have 2-4 entries -
        /// separate Airport objects sharing one ICAO, each with its own Period. A plain FirstOrDefault
        /// always returns whichever one happens to come first in the seed file, regardless of which is
        /// actually active for the game's current date - for Frankfurt that's the long-closed 1912-1936
        /// Rebstock field, not the airport still in use in 1959. A route loaded that way silently keeps
        /// pointing at the wrong (inactive, differently-sized) Airport object forever: RouteDemand's
        /// active-airports-only sweep (Airport.GetAirports) never computes demand for that stale
        /// object's pairs, so the route's own executions read zero demand and stop carrying passengers,
        /// while every *other* code path that looks the airport up fresh (e.g. AirportViewModel's
        /// destination list) resolves the correct, active object and looks completely normal - exactly
        /// the "demand silently vanished, but only for this one route" symptom that's otherwise very
        /// hard to distinguish from an actual simulation bug.
        ///
        /// Prefers the currently-active match; only falls back to "whichever one exists" if none of the
        /// ICAO's matches are active right now - preserving the exact same tolerance the comment in
        /// RouteConverter.Read describes (a route to an airport that's since gone fully inactive, with
        /// no currently-active candidate at all, still resolves rather than failing the whole route).
        /// </summary>
        internal static Airport ResolveAirportByICAO(string icao)
        {
            return GameData.Instance.Airports.FirstOrDefault(a => a.ICAO == icao && a.IsActive)
                ?? GameData.Instance.Airports.FirstOrDefault(a => a.ICAO == icao);
        }
    }

    #region Custom Serializers
    public class GameStateConverter : JsonConverter<GameState>
    {
        public override GameState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;

                var currentDate = Convert.ToDateTime(root.GetProperty("CurrentDate").GetString());

                // Assign value to GameState singleton
                GameState.Instance.CurrentDate = currentDate;

                // Return dummy value
                return GameState.Instance;
            }
        }

        public override void Write(Utf8JsonWriter writer, GameState value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("CurrentDate", value.CurrentDate);
            writer.WriteEndObject();
        }
    }

    public class AirlineConverter : JsonConverter<Airline>
    {
        public override Airline Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;

                var name = root.GetProperty("Name").GetString();
                var cashBalance = root.GetProperty("CashBalance").GetDouble();

                // [Overall, Economy, PremiumEconomy, Business, First] - CabinClass enum order for the
                // last 4, matching how Write lays it out below.
                JsonElement reputationArray = root.GetProperty("Reputation");
                double overallReputation = reputationArray[0].GetDouble();

                // Get the airline reference from the GameData singleton
                Airline airline = GameData.Instance.Airlines.FirstOrDefault(a => a.Name == name);
                if (airline == null)
                {
                    // Optionally, handle the case where the airline does not exist in the GameData
                    // For example, you could create a new airline or throw an exception
                    throw new InvalidOperationException($"Airline with name '{name}' not found in GameData.");
                }

                // Update the airline properties
                airline.OverallReputation = new Rating(overallReputation);

                CabinClass[] cabinClasses = (CabinClass[])Enum.GetValues(typeof(CabinClass));
                for (int i = 0; i < cabinClasses.Length; i++)
                    airline.SetReputation(cabinClasses[i], new Rating(reputationArray[i + 1].GetDouble()));

                airline.CashBalance = new Price(cashBalance);

                // Research state - every block is optional so a pre-feature save still loads. The
                // baseline researched IDs were already seeded onto this airline by GameData.SeedResearchState
                // during SetupGameData; the HashSet dedupes.
                if (root.TryGetProperty("ResearchedTechnologyIDs", out JsonElement researchedIds))
                    foreach (JsonElement idElement in researchedIds.EnumerateArray())
                        airline.ResearchedTechnologyIDs.Add(idElement.GetString());

                if (root.TryGetProperty("UnlockedCabinClasses", out JsonElement unlockedClasses))
                    foreach (JsonElement classElement in unlockedClasses.EnumerateArray())
                        if (Enum.TryParse(classElement.GetString(), out CabinClass parsedClass))
                            airline.UnlockedCabinClasses.Add(parsedClass);

                if (root.TryGetProperty("Research", out JsonElement research))
                {
                    airline.Research.MonthlyBudget = new Price(research.GetProperty("MonthlyBudget").GetDouble());
                    airline.Research.ResearchPoints = research.GetProperty("ResearchPoints").GetDouble();
                }

                if (root.TryGetProperty("Finances", out JsonElement finances))
                    foreach (JsonProperty line in finances.EnumerateObject())
                        ReadHistorySeriesInto(airline.Finances.GetOrAdd(line.Name), line.Value);

                // A save from before service levels has none: the airline keeps its seeded Standard
                if (root.TryGetProperty("ServiceLevels", out JsonElement serviceLevels))
                    airline.ServiceLevels = ReadServiceLevels(serviceLevels);

                if (root.TryGetProperty("CabinConfigurations", out JsonElement cabinConfigurations))
                    ReadCabinConfigurations(airline, cabinConfigurations);

                if (root.TryGetProperty("OnOrder", out JsonElement onOrder))
                    ReadOnOrder(airline, onOrder);

                // Ensure that this airline is added to the GameData singleton
                //GameData.Instance.Airlines.Add(airline);

                return airline;
            }
        }

        public override void Write(Utf8JsonWriter writer, Airline value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("Name", value.Name);

            writer.WritePropertyName("Reputation");
            writer.WriteStartArray();
            writer.WriteNumberValue(value.OverallReputation.Value);
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                writer.WriteNumberValue(value.GetReputation(cabinClass).Value);
            writer.WriteEndArray();

            writer.WriteNumber("CashBalance", value.CashBalance.Amount);

            // Always written, even when empty: a missing "Hubs" marks a save from before hubs existed
            // (see SaveGameManager.RestoreHubs, which is also what reads this back).
            writer.WriteStartArray("Hubs");
            foreach (AirlineHub hub in value.Hubs)
            {
                writer.WriteStartObject();
                writer.WriteString("ICAO", hub.Airport.ICAO);
                writer.WriteString("Since", hub.Since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                writer.WriteEndObject();
            }
            writer.WriteEndArray();

            // Catering is [Economy, PremiumEconomy, Business, First]
            writer.WriteStartArray("ServiceLevels");
            foreach (ServiceLevel level in value.ServiceLevels)
            {
                writer.WriteStartObject();
                writer.WriteString("Id", level.Id);
                writer.WriteString("Name", level.Name);
                writer.WriteString("Crew", level.Crew.ToString());
                writer.WriteStartArray("Catering");
                foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                    writer.WriteStringValue(level.GetCatering(cabinClass).ToString());
                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            writer.WriteEndArray();

            writer.WriteStartArray("ResearchedTechnologyIDs");
            foreach (string id in value.ResearchedTechnologyIDs)
                writer.WriteStringValue(id);
            writer.WriteEndArray();

            writer.WriteStartArray("UnlockedCabinClasses");
            foreach (CabinClass cabinClass in value.UnlockedCabinClasses)
                writer.WriteStringValue(cabinClass.ToString());
            writer.WriteEndArray();

            writer.WriteStartArray("CabinConfigurations");
            foreach (SavedCabinConfiguration configuration in value.CabinConfigurations)
            {
                writer.WriteStartObject();
                writer.WriteString("Model", configuration.Model.Name);
                writer.WriteString("Name", configuration.Name);
                CabinLayoutJson.Write(writer, configuration.Cabin);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();

            writer.WriteStartArray("OnOrder");
            foreach (AircraftOnOrder order in value.OnOrder)
            {
                writer.WriteStartObject();
                writer.WriteString("Model", order.Model.Name);
                writer.WriteString("OrderedOn", order.OrderedOn);
                writer.WriteString("DeliveryDate", order.DeliveryDate);
                CabinLayoutJson.Write(writer, order.Cabin);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();

            writer.WriteStartObject("Research");
            writer.WriteNumber("MonthlyBudget", value.Research.MonthlyBudget.Amount);
            writer.WriteNumber("ResearchPoints", value.Research.ResearchPoints);
            writer.WriteEndObject();

            writer.WriteStartObject("Finances");
            foreach (KeyValuePair<string, HistorySeries> line in value.Finances.Series)
            {
                writer.WriteStartObject(line.Key);
                WriteHistorySeries(writer, line.Value);
                writer.WriteEndObject();
            }
            writer.WriteEndObject();

            writer.WriteEndObject();
        }

        // A configuration for a type that no longer exists is dropped, not fatal
        private static void ReadCabinConfigurations(Airline airline, JsonElement array)
        {
            foreach (JsonElement element in array.EnumerateArray())
            {
                string modelName = element.GetProperty("Model").GetString();
                AircraftModel model = GameData.Instance.AircraftModels.FirstOrDefault(m => m.Name == modelName);

                if (model != null)
                    airline.CabinConfigurations.Add(new SavedCabinConfiguration(model,
                        element.GetProperty("Name").GetString(), CabinLayoutJson.Read(element, CabinLayout.CreateDefault(model))));
            }
        }

        // Like the configurations: an order for a type that no longer exists is dropped, not fatal
        private static void ReadOnOrder(Airline airline, JsonElement array)
        {
            foreach (JsonElement element in array.EnumerateArray())
            {
                string modelName = element.GetProperty("Model").GetString();
                AircraftModel model = GameData.Instance.AircraftModels.FirstOrDefault(m => m.Name == modelName);

                if (model != null)
                    airline.OnOrder.Add(new AircraftOnOrder(model, CabinLayoutJson.Read(element, CabinLayout.CreateDefault(model)),
                        element.GetProperty("OrderedOn").GetDateTime(), element.GetProperty("DeliveryDate").GetDateTime()));
            }
        }

        private static List<ServiceLevel> ReadServiceLevels(JsonElement array)
        {
            CabinClass[] cabinClasses = (CabinClass[])Enum.GetValues(typeof(CabinClass));
            List<ServiceLevel> levels = new List<ServiceLevel>();

            foreach (JsonElement element in array.EnumerateArray())
            {
                Enum.TryParse(element.GetProperty("Crew").GetString(), out CabinCrewLevel crew);

                JsonElement cateringArray = element.GetProperty("Catering");
                Dictionary<CabinClass, CateringLevel> catering = new Dictionary<CabinClass, CateringLevel>();
                for (int i = 0; i < cabinClasses.Length && i < cateringArray.GetArrayLength(); i++)
                    if (Enum.TryParse(cateringArray[i].GetString(), out CateringLevel level))
                        catering[cabinClasses[i]] = level;

                levels.Add(new ServiceLevel(element.GetProperty("Id").GetString(), element.GetProperty("Name").GetString(), crew, catering));
            }

            if (!levels.Any(l => l.IsStandard))
                levels.Insert(0, ServiceLevel.CreateStandard());

            return levels;
        }

        // Compact positional arrays ([["yyyy-MM", value], ...] / [["yyyy", value], ...]), zero entries
        // skipped - same style as RouteScheduleConverter's period arrays, since this repeats per line
        // per airline.
        private static void WriteHistorySeries(Utf8JsonWriter writer, HistorySeries series)
        {
            writer.WriteStartArray("Months");
            foreach (HistoryEntry entry in series.Months)
            {
                if (entry.Value == 0)
                    continue;

                writer.WriteStartArray();
                writer.WriteStringValue(entry.Date.ToString("yyyy-MM"));
                writer.WriteNumberValue(entry.Value);
                writer.WriteEndArray();
            }
            writer.WriteEndArray();

            writer.WriteStartArray("Years");
            foreach (HistoryEntry entry in series.Years)
            {
                if (entry.Value == 0)
                    continue;

                writer.WriteStartArray();
                writer.WriteStringValue(entry.Date.ToString("yyyy"));
                writer.WriteNumberValue(entry.Value);
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
        }

        private static void ReadHistorySeriesInto(HistorySeries series, JsonElement element)
        {
            if (element.TryGetProperty("Months", out JsonElement months))
                foreach (JsonElement pair in months.EnumerateArray())
                {
                    string ym = pair[0].GetString();
                    series.Months.Add(new HistoryEntry
                    {
                        Date = new DateTime(int.Parse(ym.Substring(0, 4)), int.Parse(ym.Substring(5, 2)), 1),
                        Value = pair[1].GetDouble()
                    });
                }

            if (element.TryGetProperty("Years", out JsonElement years))
                foreach (JsonElement pair in years.EnumerateArray())
                    series.Years.Add(new HistoryEntry
                    {
                        Date = new DateTime(int.Parse(pair[0].GetString()), 1, 1),
                        Value = pair[1].GetDouble()
                    });
        }
    }

    public class AirlinerConverter : JsonConverter<Airliner>
    {
        public override Airliner Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;

                var registrationNumber = root.GetProperty("RegistrationNumber").GetInt32();
                var modelName = root.GetProperty("Model").GetString();
                var ownerName = root.GetProperty("Owner").GetString();
                var productionDate = Convert.ToDateTime(root.GetProperty("ProductionDate").GetString());

                // Get the model from the GameData singleton
                AircraftModel model = GameData.Instance.AircraftModels.FirstOrDefault(m => m.Name == modelName);
                if (model == null)
                {
                    throw new InvalidOperationException($"Aircraft model '{modelName}' not found in GameData.");
                }

                // Get the airline from the GameData singleton
                Airline owner = GameData.Instance.Airlines.FirstOrDefault(a => a.Name == ownerName);
                if (owner == null)
                {
                    throw new InvalidOperationException($"Airline '{ownerName}' not found in GameData.");
                }

                // Create the registration
                Registration registration = new Registration(owner.Country, registrationNumber);

                // Create the Airliner object - its constructor already defaults every seat to Economy
                // (see Airliner.cs), overwritten below with whatever was actually saved.
                var airliner = new Airliner(registration, model, owner, productionDate);

                // Both missing in saves from before cabins could be fitted: standard seats, no km on record.
                if (root.TryGetProperty("KmFlown", out JsonElement kmFlown))
                    airliner.AddKmFlown(kmFlown.GetDouble());

                airliner.ApplyLayout(CabinLayoutJson.Read(root, airliner.GetLayout()));

                // Add the Airliner to the GameData singleton
                GameData.Instance.Airliners.Add(airliner);

                // Return the Airliner object as required by the JsonConverter
                return airliner;
            }
        }

        public override void Write(Utf8JsonWriter writer, Airliner value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("RegistrationNumber", value.Registration.Number);
            writer.WriteString("Model", value.Model.Name);
            writer.WriteString("Owner", value.Owner.Name);
            writer.WriteString("ProductionDate", value.ProductionDate.ToString("yyyy-MM-dd"));

            writer.WriteNumber("KmFlown", Math.Round(value.KmFlown));

            // This specific airliner's own cabin (see Airliner.cs), independent of Model.maxPax
            CabinLayoutJson.Write(writer, value.GetLayout());

            writer.WriteEndObject();
        }
    }

    public class UsedAircraftListingConverter : JsonConverter<UsedAircraftListing>
    {
        public override UsedAircraftListing Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;
                string modelName = root.GetProperty("Model").GetString();

                // A listing is only an offer: one for a type that no longer exists is dropped, not fatal.
                AircraftModel model = GameData.Instance.AircraftModels.FirstOrDefault(m => m.Name == modelName);
                if (model == null)
                {
                    GameLogger.Log($"LoadGame: skipping a used listing of unknown model {modelName}.");
                    return null;
                }

                DateTime Date(string name) =>
                    DateTime.ParseExact(root.GetProperty(name).GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

                JsonElement seats = root.GetProperty("Seats");
                var listing = new UsedAircraftListing(
                    model,
                    Date("ProductionDate"),
                    root.GetProperty("KmFlown").GetDouble(),
                    new CabinLayout(c => seats[(int)Array.IndexOf(Enum.GetValues(typeof(CabinClass)), c)].GetInt32()),
                    root.GetProperty("SellerName").GetString(),
                    root.GetProperty("SellerRegistration").GetString(),
                    Date("ListedOn"),
                    new Price(root.GetProperty("AskingPrice").GetDouble()));

                // Add to the GameData singleton, like the airliners
                GameData.Instance.UsedListings.Add(listing);
                return listing;
            }
        }

        public override void Write(Utf8JsonWriter writer, UsedAircraftListing value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("Model", value.Model.Name);
            writer.WriteString("ProductionDate", value.ProductionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            writer.WriteNumber("KmFlown", value.KmFlown);

            // [Economy, PremiumEconomy, Business, First], as for an airliner. No fit: listed cabins are
            // always standard seats without options (see UsedMarketService.CreateCabin).
            writer.WriteStartArray("Seats");
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                writer.WriteNumberValue(value.Cabin.GetSeats(cabinClass));
            writer.WriteEndArray();

            writer.WriteString("SellerName", value.SellerName);
            writer.WriteString("SellerRegistration", value.SellerRegistration);
            writer.WriteString("ListedOn", value.ListedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            writer.WriteNumber("AskingPrice", value.AskingPrice.Amount);
            writer.WriteEndObject();
        }
    }

    public class CountryConverter : JsonConverter<Country>
    {
        //public string Name { get; set; }
        //public string ISOCode { get; set; }
        //public Continent Continent { get; set; }

        public override Country Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotImplementedException();
        }

        public override void Write(Utf8JsonWriter writer, Country value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("ISOCode", value.ISO2Code.ToString());
            writer.WriteEndObject();
        }
    }

    public class AirportConverter : JsonConverter<Airport>
    {
        //public string Name { get; set; }
        //public string IATA { get; set; }
        //public string ICAO { get; set; }
        //public Country Country { get; set; }
        //public Coordinates Coordinates { get; set; }
        //public double DemandFactor { get; set; }

        public override Airport Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotImplementedException();
        }

        public override void Write(Utf8JsonWriter writer, Airport value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("ICAO", value.ICAO.ToString());
            writer.WriteEndObject();
        }
    }

    public class RouteConverter : JsonConverter<Route>
    {
        private readonly Airline _owner;

        public RouteConverter() { }
        public RouteConverter(Airline owner)
        {
            _owner = owner;
        }

        public override Route Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;

                var originICAO = root.GetProperty("Origin_ICAO").GetString();
                var destinationICAO = root.GetProperty("Destination_ICAO").GetString();
                JsonElement ticketPriceArray = root.GetProperty("TicketPrice"); // [Economy, PremiumEconomy, Business, First]
                var assignedAirliners = root.GetProperty("AssignedAirliners").EnumerateArray();
                var scheduledFlights = root.GetProperty("ScheduledFlights");

                // Ensure the referenced objects exist in GameData - deliberately NOT *requiring*
                // IsActive here (see ResolveAirportByICAO's own doc comment for why a plain
                // `FirstOrDefault(a => a.ICAO == icao)` isn't safe either, and what replaces it).
                // An airport's active/inactive state is purely a function of its _PeriodModel
                // StartDate/EndDate for the currently loaded date - it's entirely possible for an
                // airport a saved route already flies to have since gone inactive (e.g. its historical
                // closure date has now passed) without the route itself having gone anywhere. IsActive
                // is the right gate for "can a *new* route be created here" (see Airport.GetAirports,
                // used for route creation's airport pickers) - it's the wrong gate for "does this
                // *existing* saved route's airport reference still resolve", which should succeed as
                // long as the airport object exists at all, regardless of its current activity state.
                // Requiring it here made loading throw outright ("Referenced objects not found in
                // GameData") for any save where enough time had passed for a used airport to close.
                Airport origin = ResolveAirportByICAO(originICAO);
                Airport destination = ResolveAirportByICAO(destinationICAO);
                Airline owner = _owner;

                // Genuinely shouldn't happen any more with the IsActive requirement gone above - the
                // only way to land here now is an ICAO that doesn't match any airport at all (seed
                // data changed between versions, a corrupted save, etc.), not an airport that's simply
                // inactive. Still handled as a skip-and-continue rather than a throw: one truly
                // unresolvable route shouldn't take the entire load down with it. Returns null - the
                // caller's JsonSerializer.Deserialize<List<Route>> result is discarded anyway (this
                // converter adds each route to GameData.Instance.Routes itself as it reads), so a null
                // entry here just means one fewer route gets added, not a null reference anywhere else.
                if (origin == null || destination == null || owner == null)
                {
                    GameLogger.Log($"RouteConverter.Read: skipping unresolvable route - Origin_ICAO: {originICAO} ({(origin == null ? "not found" : "ok")}), Destination_ICAO: {destinationICAO} ({(destination == null ? "not found" : "ok")}), Owner: {owner?.Name ?? "not found"}.");
                    return null;
                }

                // A fresh, minimal options set - not a copy of `options` - since RouteScheduleConverter.Read
                // no longer delegates to any other converter (it parses the Outbound leg's fields directly),
                // so it needs nothing else here. Copying `options` would carry over the plain, no-context
                // RouteScheduleConverter already registered there for writing, and since
                // JsonSerializerOptions resolves a type's converter to the first match in the list, that
                // contextless one (present first, from the copy) would shadow this context-aware one
                // (appended after) - silently starving Read of the very origin/destination it needs.
                var scheduleOptions = new JsonSerializerOptions();
                scheduleOptions.Converters.Add(new RouteScheduleConverter(origin, destination));

                var flights = JsonSerializer.Deserialize<ObservableCollection<RouteSchedule>>(scheduledFlights.GetRawText(), scheduleOptions);

                CabinClass[] cabinClasses = (CabinClass[])Enum.GetValues(typeof(CabinClass));

                // Create the route object - the constructor seeds Economy from the array's first entry
                // (and gives the other 3 classes a sane default price/disabled state), all immediately
                // overwritten below with whatever was actually saved for each class.
                var route = new Route(origin, destination, owner, new Price(ticketPriceArray[0].GetDouble()));

                for (int i = 0; i < cabinClasses.Length; i++)
                    route.SetTicketPrice(cabinClasses[i], new Price(ticketPriceArray[i].GetDouble()));

                if (root.TryGetProperty("EnabledClasses", out JsonElement enabledClassesArray))
                {
                    for (int i = 0; i < cabinClasses.Length; i++)
                        route.SetClassEnabled(cabinClasses[i], enabledClassesArray[i].GetBoolean());
                }

                // An older save, or an id its airline no longer has, reads as Standard
                if (root.TryGetProperty("ServiceLevel", out JsonElement serviceLevelId))
                    route.ServiceLevelId = serviceLevelId.GetString();

                // Add assigned airliners to route
                foreach(var value in assignedAirliners)
                {
                    route.AssignAirliner(GameData.Instance.Airliners.First(air => air.Registration.ReturnValue == value.GetString()));
                }

                // Add schedules to route
                foreach(RouteSchedule flight in flights)
                {
                    try
                    {
                        // checkOtherRoutes: false - a save made before airliner double-booking across routes
                        // was checked (known bug #44) may legitimately contain one, and loading must not
                        // silently drop those flights. Per-route conflicts and requirements still apply.
                        route.AddSchedule(flight, checkOtherRoutes: false);
                    }catch (ApplicationException ex)
                    {
                        Console.Error.WriteLine(ex.Message);
                    }
                }

                // Add the route to the GameData singleton
                GameData.Instance.Routes.Add(route);

                // Return the route (as required by the JsonConverter signature)
                return route;
            }
        }

        public override void Write(Utf8JsonWriter writer, Route value, JsonSerializerOptions options)
        {
            // Owner deliberately omitted - Routes is grouped by owning airline name at the GameDataHolder
            // level (see GameDataHolder.Routes), so it's already said once per airline instead of once
            // per route.
            writer.WriteStartObject();
            writer.WriteString("Origin_ICAO", value.Origin.ICAO);
            writer.WriteString("Destination_ICAO", value.Destination.ICAO);

            // [Economy, PremiumEconomy, Business, First]
            writer.WritePropertyName("TicketPrice");
            writer.WriteStartArray();
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                writer.WriteNumberValue(value.GetTicketPrice(cabinClass).Amount);
            writer.WriteEndArray();

            writer.WritePropertyName("EnabledClasses");
            writer.WriteStartArray();
            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
                writer.WriteBooleanValue(value.IsClassEnabled(cabinClass));
            writer.WriteEndArray();

            writer.WriteString("ServiceLevel", value.ServiceLevelId);

            // Write all assigned airliners
            writer.WriteStartArray("AssignedAirliners");
            foreach(Airliner airliner in value.AssignedAirliners)
            {
                writer.WriteStringValue(airliner.Registration.ReturnValue);
            }
            writer.WriteEndArray();

            // Serialize ScheduledFlights using the RouteScheduleConverter
            writer.WritePropertyName("ScheduledFlights");
            JsonSerializer.Serialize(writer, value.ScheduledFlights, options);
            writer.WriteEndObject();
        }
    }

    public class RouteScheduleConverter : JsonConverter<RouteSchedule>
    {
        private readonly Airport _origin;
        private readonly Airport _destination;

        public RouteScheduleConverter() { }
        public RouteScheduleConverter(Airport origin, Airport destination)
        {
            _origin = origin;
            _destination = destination;
        }

        public override RouteSchedule Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;
                JsonElement outboundElement = root.GetProperty("Outbound");

                // Parsed directly rather than via JsonSerializer.Deserialize<RouteLeg> + RouteLegConverter -
                // System.Text.Json resolves a type's converter by taking the first match in
                // JsonSerializerOptions.Converters, and a JsonSerializerOptions built by copying this
                // converter's own `options` (which already has the plain, no-context RouteLegConverter
                // registered at the top level for writing) and then appending a second, context-aware
                // instance would still resolve to that first, contextless one - silently never actually
                // using the appended one. Parsing inline here sidesteps that ambiguity entirely, and
                // RouteLeg's Origin/Destination don't need to round-trip anyway (see RouteLegConverter.Write) -
                // they're always this schedule's own Route's two airports, given directly as _origin/_destination.
                Airliner airliner = GameData.Instance.Airliners.First(air => air.Registration.ReturnValue == outboundElement.GetProperty("Assigned_Airliner").GetString());
                DayOfWeek departureDay = (DayOfWeek)Enum.Parse(typeof(DayOfWeek), outboundElement.GetProperty("Departure_Day").GetString());
                TimeSpan departureTime = TimeSpan.Parse(outboundElement.GetProperty("Departure_Time").GetString());

                var schedule = new RouteSchedule(_origin, _destination, departureDay, departureTime, airliner);

                // TurnaroundTime is currently a fixed 30 minutes for every flight (that's what the
                // constructor above just set it to), but - unlike Origin/Destination, which genuinely
                // never vary per flight - this one is planned to become a real per-flight variable, so
                // it's saved explicitly now rather than assumed from the constructor's default.
                if (root.TryGetProperty("TurnaroundTime", out JsonElement turnaroundElement))
                    schedule.TurnaroundTime = TimeSpan.Parse(turnaroundElement.GetString());

                // This specific flight's own accumulated passenger/revenue history - real gameplay
                // history, not derivable from anything else in the save, so it has to be persisted
                // directly (previously it wasn't saved at all - every flight silently lost its whole
                // history on every load). Only non-zero months/years are ever written (see
                // WritePeriods), so this overlays whatever real data exists onto the fresh, all-zero
                // 13-month skeleton the RouteSchedule constructor above already built - any month with
                // no saved entry simply stays at that already-zero value, which is exactly "assume 0
                // if it wasn't recorded" without needing to store the zero itself.
                if (root.TryGetProperty("Statistics", out JsonElement statisticsElement))
                {
                    if (statisticsElement.TryGetProperty("Months", out JsonElement monthsElement))
                        MergePeriods(schedule.Statistics.Months, monthsElement);

                    if (statisticsElement.TryGetProperty("Years", out JsonElement yearsElement))
                        MergePeriods(schedule.Statistics.Years, yearsElement);
                }

                return schedule;
            }
        }

        public override void Write(Utf8JsonWriter writer, RouteSchedule value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            // Serialize RouteLegs using the RouteLegConverter
            writer.WritePropertyName("Outbound");
            JsonSerializer.Serialize(writer, value.Outbound, options);
            writer.WriteString("TurnaroundTime", value.TurnaroundTime.ToString());

            writer.WritePropertyName("Statistics");
            writer.WriteStartObject();
            WritePeriods(writer, "Months", value.Statistics.Months);
            WritePeriods(writer, "Years", value.Statistics.Years);
            writer.WriteEndObject();

            writer.WriteEndObject();
        }

        /// <summary>
        /// Each month/year is written as a compact positional array rather than a named-property
        /// object - this repeats per period, per flight, per route, across every airline in the game,
        /// so trimming the per-record overhead (no repeated property names) is what actually keeps a
        /// long, many-airline save from ballooning. Order: [Date "yyyy-MM", AirlinerCosts, FuelCosts,
        /// [ [TicketIncome, Passengers, AvailableSeats, DemandMultiplierSum, DemandMultiplierSampleCount]
        /// x4, in CabinClass enum order ], [ one amount per _savedCostCategories ] ]. The second element
        /// stays the total of every non-fuel cost, so whatever the last element does not account for is
        /// Unitemised - which is all of it in a save from before the breakdown (four elements). Costs
        /// aren't per-class (a flight's fuel burn doesn't depend on its cabin mix); TicketIncome/Passengers/etc. aren't written at the
        /// top level at all - RouteStatisticsPeriod computes those as sums across the 4 classes now,
        /// so storing them too would just be redundant. Periods with nothing recorded (a brand new
        /// flight, or a month before the flight existed - everything zero across every class) are
        /// skipped rather than written as a row of zeroes, since "not present" already means "assume 0"
        /// on load - a route with no history at all writes an empty array here instead of 13 zeroed rows.
        /// </summary>
        // The saved order of the cost breakdown. By position, so only ever append.
        private static readonly CostCategory[] _savedCostCategories =
        {
            CostCategory.FlightCrew, CostCategory.CabinCrew, CostCategory.Maintenance, CostCategory.AirportFees,
            CostCategory.NavigationFees, CostCategory.PassengerHandling, CostCategory.Catering
        };

        private static void WritePeriods(Utf8JsonWriter writer, string propertyName, IEnumerable<RouteStatisticsPeriod> periods)
        {
            writer.WritePropertyName(propertyName);
            writer.WriteStartArray();

            foreach (RouteStatisticsPeriod period in periods)
            {
                if (IsZero(period))
                    continue;

                // Written as one compact JSON line (WriteRawValue) rather than through the writer's
                // own array/number calls - the save file is written with WriteIndented=true for
                // readability, which puts every array element on its own line. For this shape
                // ([date, cost, cost, [[5 values] x4]]) that meant ~34 lines per period, so a route
                // with a year or two of history could make a single flight's Statistics block run to
                // hundreds of lines despite the actual data being compact. One line per period keeps
                // the rest of the save file's structure (routes, schedules, airlines) readable while
                // this repetitive, purely-numeric part collapses to something actually scannable - a
                // year of a flight's history becomes a year of one-line-each entries instead of pages
                // of exploded brackets.
                writer.WriteRawValue(BuildPeriodJson(period), true);
            }

            writer.WriteEndArray();
        }

        private static string BuildPeriodJson(RouteStatisticsPeriod period)
        {
            object[] classRows = Enum.GetValues(typeof(CabinClass))
                .Cast<CabinClass>()
                .Select(cabinClass =>
                {
                    ClassPeriodStats classStats = period.ByClass[cabinClass];
                    return (object)new object[]
                    {
                        Math.Round(classStats.TicketIncome.Amount, 2),
                        classStats.Passengers,
                        classStats.AvailableSeats,
                        Math.Round(classStats.DemandMultiplierSum, 4),
                        classStats.DemandMultiplierSampleCount
                    };
                })
                .ToArray();

            object[] row =
            {
                period.Date.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                Math.Round(period.AirlinerCosts.Amount, 2),
                Math.Round(period.FuelCosts.Amount, 2),
                classRows,
                _savedCostCategories.Select(category => Math.Round(period.GetCost(category).Amount, 2)).ToArray()
            };

            return JsonSerializer.Serialize(row);
        }

        private static bool IsZero(RouteStatisticsPeriod period) =>
            period.AirlinerCosts.Amount == 0 &&
            period.FuelCosts.Amount == 0 &&
            period.ByClass.Values.All(c =>
                c.TicketIncome.Amount == 0 &&
                c.Passengers == 0 &&
                c.AvailableSeats == 0 &&
                c.DemandMultiplierSum == 0 &&
                c.DemandMultiplierSampleCount == 0);

        /// <summary>
        /// Overlays saved periods onto <paramref name="target"/> by date, rather than replacing it
        /// outright - for Months, that preserves the RouteSchedule constructor's pre-built 13-entry
        /// all-zero skeleton for every date that has no saved (i.e. non-zero) entry; for Years, which
        /// starts empty, this just adds each saved entry since there's no skeleton to begin with.
        /// </summary>
        private static void MergePeriods(ObservableCollection<RouteStatisticsPeriod> target, JsonElement arrayElement)
        {
            CabinClass[] cabinClasses = (CabinClass[])Enum.GetValues(typeof(CabinClass));

            foreach (JsonElement entry in arrayElement.EnumerateArray())
            {
                DateTime date = DateTime.ParseExact(entry[0].GetString(), "yyyy-MM", CultureInfo.InvariantCulture);

                RouteStatisticsPeriod period = target.FirstOrDefault(p => p.Date == date);
                if (period == null)
                {
                    period = new RouteStatisticsPeriod(date);
                    target.Add(period);
                }

                // The period is still empty here, so adding is setting.
                Price unitemised = new Price(entry[1].GetDouble());

                if (entry.GetArrayLength() > 4)
                {
                    int count = Math.Min(_savedCostCategories.Length, entry[4].GetArrayLength());

                    for (int i = 0; i < count; i++)
                    {
                        Price cost = new Price(entry[4][i].GetDouble());
                        period.AddCost(_savedCostCategories[i], cost);
                        unitemised -= cost;
                    }
                }

                period.AddCost(CostCategory.Unitemised, unitemised);
                period.AddCost(CostCategory.Fuel, new Price(entry[2].GetDouble()));

                JsonElement byClassArray = entry[3];
                for (int i = 0; i < cabinClasses.Length; i++)
                {
                    JsonElement classEntry = byClassArray[i];
                    ClassPeriodStats classStats = period.ByClass[cabinClasses[i]];

                    classStats.TicketIncome = new Price(classEntry[0].GetDouble());
                    classStats.Passengers = classEntry[1].GetInt32();
                    classStats.AvailableSeats = classEntry[2].GetInt32();
                    classStats.DemandMultiplierSum = classEntry[3].GetDouble();
                    classStats.DemandMultiplierSampleCount = classEntry[4].GetInt32();
                }
            }
        }
    }

    /// <summary>
    /// Write-only - a scheduled flight's Outbound leg is parsed directly inside
    /// RouteScheduleConverter.Read instead of round-tripping through here, since Origin/Destination
    /// aren't written at all (see Write below) and providing them would need per-instance context that
    /// JsonSerializerOptions.Converters resolution can't reliably deliver to a nested converter for the
    /// same type (see the comment in RouteScheduleConverter.Read). Still used for Write, via the
    /// parameterless instance registered at the top level in Save/LoadGame's converter list - Write
    /// only needs the RouteLeg instance being serialized, no external context.
    /// </summary>
    public class RouteLegConverter : JsonConverter<RouteLeg>
    {
        public override RouteLeg Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            throw new NotImplementedException("RouteLeg is deserialized directly by RouteScheduleConverter.Read, not via this converter.");
        }

        public override void Write(Utf8JsonWriter writer, RouteLeg value, JsonSerializerOptions options)
        {
            // Origin_ICAO/Destination_ICAO deliberately omitted - always identical to the parent
            // Route's own Origin/Destination, so writing them here would just repeat those two strings
            // once per flight for no reason (reconstructed from the parent Route's context on read).
            writer.WriteStartObject();
            writer.WriteString("Departure_Day", value.DepartureDay.ToString());
            writer.WriteString("Departure_Time", value.DepartureTime.ToString());
            writer.WriteString("Assigned_Airliner", value.AssignedAirliner.Registration.ReturnValue);
            writer.WriteEndObject();
        }
    }

    public class UserDataConverter : JsonConverter<UserData>
    {
        public override UserData Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;

                var airlineName = root.GetProperty("Airline").GetString();

                // Get the airline reference from the GameData singleton
                GameData.Instance.UserData.Airline = GameData.Instance.Airlines.FirstOrDefault(a => a.Name == airlineName);


                // Return the deserialized UserData object (as required by the JsonConverter signature)
                return GameData.Instance.UserData;
            }
        }

        public override void Write(Utf8JsonWriter writer, UserData value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("Airline", value.Airline.Name);
            writer.WriteEndObject();
        }
    }

    public class GlobalModifiersConverter : JsonConverter<GlobalModifiers>
    {
        public override GlobalModifiers Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                var root = doc.RootElement;

                GameData.Instance.GlobalModifiers.CurrentFuelPrice.Amount = root.GetProperty("CurrentFuelPrice").GetDouble();

                // CurrentGlobalPassengers wasn't saved at all before - GameData.GameLoadedTasks used to
                // unconditionally reset both this and CurrentFuelPrice to the raw yearly baseline on
                // every load instead of restoring them, silently discarding whatever smoothed value
                // real gameplay had actually drifted to (see GlobalModifiers.UpdateGlobalPassengers).
                // Since RouteDemand's daily demand pool is calculated straight from
                // CurrentGlobalPassengers, that reset is what collapsed every route's demand to ~0 after
                // loading a save that had been played for a while.
                if (root.TryGetProperty("CurrentGlobalPassengers", out JsonElement passengersElement))
                {
                    GameData.Instance.GlobalModifiers.CurrentGlobalPassengers = passengersElement.GetDouble();
                }
                else
                {
                    // Backward compatibility with saves from before this was persisted - best-effort
                    // fallback to the year's raw baseline rather than leaving it at 0.
                    int year = GameState.Instance.CurrentDate.Year;
                    if (GameData.Instance.GlobalModifiers.GlobalPassengersMap.TryGetValue(year, out double baseline))
                        GameData.Instance.GlobalModifiers.CurrentGlobalPassengers = baseline;
                }

                // Path-dependent compounding value (see GlobalModifiers.InflationIndex) - restore it,
                // never reset. Absent in pre-feature saves, which keep the field's 1.0 default.
                if (root.TryGetProperty("InflationIndex", out JsonElement inflationElement))
                    GameData.Instance.GlobalModifiers.InflationIndex = inflationElement.GetDouble();

                // Return the deserialized GlobalModifiers object (as required by the JsonConverter signature)
                return GameData.Instance.GlobalModifiers;
            }
        }

        public override void Write(Utf8JsonWriter writer, GlobalModifiers value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("CurrentFuelPrice", Math.Round(value.CurrentFuelPrice.Amount, 4));
            writer.WriteNumber("CurrentGlobalPassengers", Math.Round(value.CurrentGlobalPassengers, 2));
            writer.WriteNumber("InflationIndex", value.InflationIndex);
            writer.WriteEndObject();
        }
    }

    #endregion
}
