using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.AirportModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.RouteModels;
using AeroDynasty.Core.Models.TechnologyModels;
using static AeroDynasty.Core.Utilities.SaveGameManager;

namespace AeroDynasty.Core.Utilities
{
    public class GameData : _BaseViewModel
    {
        //Singleton Instance
        private static GameData _instance;
        public static GameData Instance => _instance ?? (_instance = new GameData());

        //Observable Core Data
        public ObservableCollection<Area> Areas { get; private set; }
        public List<AreaChange> AreaChanges { get; private set; }

        /// <summary>
        /// The complete, date-sorted area-ownership timeline from AreaChangeData.json - an untouched
        /// copy taken at load time. <see cref="AreaChanges"/> above is a work queue:
        /// GameTasks.CheckAreaChanges removes each change as it applies it, so once the clock has
        /// moved (or a game has been played earlier in this session) it can no longer say who owned an
        /// area on a given date. This list never shrinks, which is what lets
        /// AreaChangeManager.GetAreasOfNationOn answer for any date - e.g. the New Game wizard asking
        /// about a start year the game clock hasn't reached.
        /// </summary>
        public IReadOnlyList<AreaChange> AreaChangeTimeline { get; private set; }

        public ObservableCollection<Country> Countries { get; private set; }
        public ObservableCollection<RegistrationTemplate> RegistrationTemplates { get; set; }

        //Observable non-change Data
        public GlobalModifiers GlobalModifiers { get; private set; }
        public CostModifiers CostModifiers { get; private set; }
        public ObservableCollection<Airline> Airlines { get; private set; }
        public ObservableCollection<Airport> Airports { get; private set; }
        public ObservableCollection<Manufacturer> Manufacturers { get; private set; }
        public ObservableCollection<AircraftModel> AircraftModels { get; private set; }

        /// <summary>What the used airliner market offers. Changed on the UI thread only (see UsedMarketService).</summary>
        public ObservableCollection<UsedAircraftListing> UsedListings { get; private set; }
        public List<RouteDemand> RouteDemands { get; set; }
        public List<Technology> Technologies { get; private set; }
        public CabinCatalog CabinCatalog { get; private set; }
        
        //Observable change Data
        public ObservableCollection<Route> Routes { get; set; }
        public ObservableCollection<Airliner> Airliners { get; set; }
        
        //Maps
        public Dictionary<Area, Country> AreaCountryMap { get; private set; }
        public Dictionary<int, Country> CountryMap { get; private set; }
        public Dictionary<Country, RegistrationTemplate> RegistrationTemplateMap { get; set; }
        public Dictionary<int, double> Inflations { get; private set; }
        
        // Userdata
        private UserData _userData { get; set; }
        public UserData UserData
        {
            get => _userData;
            set
            {
                _userData = value;
                OnPropertyChanged(nameof(UserData));
            }
        }

        //Commands

        //Private Constructor
        private GameData()
        {
            GameLogger.Log($"AeroDynasty starting up. Simulation diagnostics logged to this file.");

            // Setup the game data
            SetupGameData();

            // Init airline
            UserData = new UserData();

            // Register all game tasks
            RegisterGameTasks();
        }

        //Private funcs

        /// <summary>
        /// Load all core data
        /// Core data will never change during any game
        /// </summary>
        private void LoadCoreData()
        {
            LoadAreas();
            LoadCountries();
            LoadAreaChanges();
            SetAreaCountryMap();
            LoadGlobalModifiers();
            LoadInflations();
            LoadCostData();
            LoadCabinData();
        }

        /// <summary>
        /// Load non change data
        /// Non change data will not be edited by the user, but can be edited by the game
        /// </summary>
        private void LoadNonChangeData()
        {
            LoadAirlines();
            LoadAirports();
            LoadManufacturers();
            LoadAircrafts();
            LoadTechnologies();
            SeedResearchState();
            RouteDemands = new List<RouteDemand>();
        }

        /// <summary>
        /// Load change data
        /// This is data that will be edited by the user
        /// </summary>
        private void LoadChangedata()
        {
            LoadAirliners();
            LoadRoutes();
            UsedListings = new ObservableCollection<UsedAircraftListing>();
        }

        /// <summary>
        /// Loading the airline data from the data files
        /// </summary>
        /// <exception cref="Exception"></exception>
        private void LoadAirlines()
        {
            try
            {
                string JSONString = File.ReadAllText("Assets/AirlineData.json");
                JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
                JsonElement JSONRoot = JSONDoc.RootElement;

                // Create a list to hold the airlines
                var airlines = new List<Airline>();

                foreach (JsonElement airlineData in JSONRoot.EnumerateArray())
                {
                    // Extract the data
                    string name = airlineData.GetProperty("Name").ToString();
                    double cashbalance = Convert.ToDouble(airlineData.GetProperty("Cash Balance").ToString());
                    double reputation = Convert.ToDouble(airlineData.GetProperty("Reputation").ToString());
                    string countrycode = airlineData.GetProperty("CountryCode").ToString();

                    // TODO: Replace countryCode with area id
                    var country = Countries.FirstOrDefault(c => c.ISO2Code == countrycode);
                    if (country != null)
                    {
                        Airline airline = new Airline(name, country, new Price(cashbalance), reputation);
                        airlines.Add(airline);
                    }
                    else
                    {
                        throw new Exception($"No such country found while creating airline: {name}.");

                    }
                }

                Airlines = new ObservableCollection<Airline>(airlines);
            }
            catch
            {
                throw new Exception("Error while creating airlines.");
            }
        }

        /// <summary>
        /// Loading the airport data from the data files
        /// </summary>
        private void LoadAirports()
        {
#if DEBUG
            // Start the stopwatch to time the tasks
            var stopwatch = Stopwatch.StartNew();
#endif

            string JSONString = File.ReadAllText("Assets/AirportData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement JSONRoot = JSONDoc.RootElement;

            // Create a list to hold the airports
            var airports = new List<Airport>();

            foreach (JsonElement airportData in JSONRoot.EnumerateArray())
            {
                // Extract the data
                string airportName = airportData.GetProperty("Name").ToString();
                
                // Get Area
                int areaID = airportData.GetProperty("Area").GetInt32();
                Area area = Areas.FirstOrDefault(a => a.ID == areaID);

                string iata = airportData.GetProperty("IATA").ToString();
                string icao = airportData.GetProperty("ICAO").ToString();
                string town = airportData.GetProperty("Town").ToString();
                AirportType airportType = (AirportType)Enum.Parse(typeof(AirportType), airportData.GetProperty("Type").ToString());
                FocusSeason airportSeason = (FocusSeason)Enum.Parse(typeof(FocusSeason), airportData.GetProperty("Season").ToString());

                // Get size property
                JsonElement size = airportData.GetProperty("Size");
                AirportSize passengerSize = (AirportSize)Enum.Parse(typeof(AirportSize), size.GetProperty("PassengerSize").ToString());

                DateTime startDate;
                DateTime endDate;

                // Extract the period if it exists
                if (airportData.TryGetProperty("Period", out JsonElement period))
                {
                    // Parse the "From" and "To" dates
                    startDate = period.TryGetProperty("From", out var fromProperty) && DateTime.TryParseExact(fromProperty.GetString(), "dd-MM-yyyy", null, System.Globalization.DateTimeStyles.None, out var sdate)
                        ? sdate
                        : new DateTime(1900, 01, 01);

                    endDate = period.TryGetProperty("To", out var toProperty) && DateTime.TryParseExact(toProperty.GetString(), "dd-MM-yyyy", null, System.Globalization.DateTimeStyles.None, out var edate)
                        ? edate
                        : new DateTime(2199, 12, 31);
                }
                else
                {
                    // If "Period" does not exist, use default dates
                    startDate = new DateTime(1900, 01, 01);
                    endDate = new DateTime(2199, 12, 31);
                }

                // Extract the coordinates
                JsonElement _coordinates = airportData.GetProperty("Coordinates");
                double latitude = _coordinates.GetProperty("Latitude").GetDouble();  // Correctly get double value
                double longitude = _coordinates.GetProperty("Longitude").GetDouble();  // Correctly get double value

                Coordinates coordinates = new Coordinates(latitude, longitude);

                // Get runways property
                List<Runway> runways = new List<Runway>();
                if(airportData.TryGetProperty("Runways", out JsonElement _runways))
                {
                    foreach(JsonElement runway in _runways.EnumerateArray())
                    {
                        string name = runway.GetProperty("Name").GetString();
                        int length = runway.GetProperty("Length").GetInt32();
                        RunwaySurface surface = (RunwaySurface)Enum.Parse(typeof(RunwaySurface), runway.GetProperty("Surface").ToString());

                        runways.Add(new Runway(name, surface, length));
                    }
                }

                // Get expansions property
                List<AirportExpansion> expansions = null;
                if(airportData.TryGetProperty("Expansions", out JsonElement _expansions))
                {
                    expansions = new List<AirportExpansion>();

                    foreach (JsonElement expansion in _expansions.EnumerateArray())
                    {
                        // Get the type of expansion
                        AirportExpansionType type = (AirportExpansionType)Enum.Parse(typeof(AirportExpansionType), expansion.GetProperty("Type").GetString());

                        AirportExpansion _expansion;

                        switch (type)
                        {
                            case AirportExpansionType.ChangeAirportName:
                                _expansion = ChangeAirportNameExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.ChangeAirportType:
                                _expansion = ChangeAirportTypeExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.ChangeAirportTown:
                                _expansion = ChangeAirportTownExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.ChangeAirportSize:
                                _expansion = ChangeAirportSizeExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.NewRunway:
                                _expansion = NewRunwayExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.ChangeRunway:
                                _expansion = ChangeRunwayExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.ChangeRunwayName:
                                _expansion = ChangeRunwayNameExpansion.TryReadJson(expansion);
                                break;
                            case AirportExpansionType.CloseRunway:
                                _expansion = CloseRunwayExpansion.TryReadJson(expansion);
                                break;
                            default:
                                Console.WriteLine("No such expansion implemented");
                                continue;
                        }

                        expansions.Add(_expansion);
                    }
                }

                // Create the Airport instance with the Country reference
                var airport = new Airport(airportName, iata, icao, airportType, passengerSize, airportSeason, area, coordinates, town, runways, expansions);

                // Set the period for the airport
                airport.SetPeriod(startDate, endDate);

                airports.Add(airport);

            }
            // Assign the populated list to the ObservableCollection
            Airports = new ObservableCollection<Airport>(airports);
#if DEBUG
            // Stop the stopwatch after all tasks are completed
            stopwatch.Stop();

            // Log or display the time it took to complete the tasks
            Console.WriteLine($"Loading Airports completed in {stopwatch.ElapsedMilliseconds} ms");
#endif
        }

        /// <summary>
        /// Loading the manufacturer data from the data files
        /// </summary>
        /// <exception cref="Exception"></exception>
        private void LoadManufacturers()
        {
            string JSONString = File.ReadAllText("Assets/ManufacturerData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement JSONRoot = JSONDoc.RootElement;

            //Create a list to hold the manufacturers
            var manufacturers = new List<Manufacturer>();

            foreach (JsonElement manufacturer in JSONRoot.EnumerateArray())
            {
                //Extract data
                string Name = manufacturer.GetProperty("Name").ToString();
                string Description = manufacturer.GetProperty("Description").ToString();
                string CountryCode = manufacturer.GetProperty("Country").ToString();
                DateTime FoundingDate;
                Country Country;

                if (!manufacturer.GetProperty("FoundingDate").TryGetDateTime(out FoundingDate))
                {
                    throw new Exception($"Failed to convert {manufacturer.GetProperty("FoundingDate").ToString()} into DateTime");
                }

                // TODO: Replace countrycode with area id
                Country = Countries.FirstOrDefault(c => c.ISO2Code == CountryCode);
                if (Country == null)
                {
                    throw new Exception($"Failed to convert {CountryCode} into a country");
                }

                //Add to local list
                manufacturers.Add(new Manufacturer(Name, Description, Country, FoundingDate));

            }

            //Create the observable collection
            Manufacturers = new ObservableCollection<Manufacturer>(manufacturers);
        }

        /// <summary>
        /// Loads the technology tree definitions from Assets/TechnologyData.json into
        /// <see cref="Technologies"/>. Definitional data only - which nodes an airline has actually
        /// researched is restored separately from the save game; a fresh game starts with just the
        /// nodes flagged "IsResearched": true in the data file. See AeroDynasty.AI/context/technology.md.
        /// </summary>
        private void LoadTechnologies()
        {
            string jsonString = File.ReadAllText("Assets/TechnologyData.json");
            JsonDocument jsonDoc = JsonDocument.Parse(jsonString);
            JsonElement jsonRoot = jsonDoc.RootElement;

            var technologies = new List<Technology>();

            foreach (JsonElement node in jsonRoot.GetProperty("Technologies").EnumerateArray())
            {
                string id = node.GetProperty("ID").ToString();

                string branchName = node.GetProperty("Branch").ToString();
                if (!Enum.TryParse(branchName, true, out TechnologyBranch branch))
                {
                    throw new Exception($"Technology '{id}' has an unknown Branch '{branchName}'.");
                }

                if (!node.GetProperty("AvailableDate").TryGetDateTime(out DateTime availableDate))
                {
                    throw new Exception($"Technology '{id}' has an unparseable AvailableDate.");
                }

                DateTime? expectedDate = null;
                if (node.TryGetProperty("ExpectedDate", out JsonElement expectedElement)
                    && expectedElement.ValueKind != JsonValueKind.Null)
                {
                    if (!expectedElement.TryGetDateTime(out DateTime parsedExpected))
                    {
                        throw new Exception($"Technology '{id}' has an unparseable ExpectedDate.");
                    }
                    expectedDate = parsedExpected;
                }

                var requiredIds = new List<string>();
                if (node.TryGetProperty("RequiredTechnologyIDs", out JsonElement requiredElement))
                {
                    foreach (JsonElement req in requiredElement.EnumerateArray())
                    {
                        requiredIds.Add(req.ToString());
                    }
                }

                bool isBaseline = node.TryGetProperty("IsResearched", out JsonElement researchedElement)
                    && researchedElement.ValueKind == JsonValueKind.True;

                technologies.Add(new Technology
                {
                    ID = id,
                    Name = node.GetProperty("Name").ToString(),
                    Description = node.GetProperty("Description").ToString(),
                    Branch = branch,
                    Column = node.GetProperty("Column").GetInt32(),
                    Row = node.GetProperty("Row").GetInt32(),
                    RequiredTechnologyIDs = requiredIds,
                    AvailableDate = availableDate,
                    ExpectedDate = expectedDate,
                    ResearchCost = node.GetProperty("ResearchCost").GetDouble(),
                    IsBaseline = isBaseline,
                    Effects = ParseTechnologyEffects(node, id)
                });
            }

            Technologies = technologies;
        }

        /// <summary>
        /// Parses one technology's optional "Effects" array. v1 recognises UnlocksCabinClass,
        /// Reputation and ClassReputation only (see <see cref="TechnologyEffect"/>); an unknown type
        /// throws rather than being silently dropped.
        /// </summary>
        private static List<TechnologyEffect> ParseTechnologyEffects(JsonElement node, string technologyId)
        {
            var effects = new List<TechnologyEffect>();

            if (!node.TryGetProperty("Effects", out JsonElement effectsElement))
            {
                return effects;
            }

            foreach (JsonElement effect in effectsElement.EnumerateArray())
            {
                string typeName = effect.GetProperty("Type").ToString();
                if (!Enum.TryParse(typeName, true, out TechnologyEffectType type))
                {
                    throw new Exception($"Technology '{technologyId}' has an unknown effect Type '{typeName}'.");
                }

                CabinClass? cabinClass = null;
                if (effect.TryGetProperty("CabinClass", out JsonElement cabinElement)
                    && cabinElement.ValueKind != JsonValueKind.Null)
                {
                    string cabinName = cabinElement.ToString();
                    if (!Enum.TryParse(cabinName, true, out CabinClass parsedCabin))
                    {
                        throw new Exception($"Technology '{technologyId}' effect has an unknown CabinClass '{cabinName}'.");
                    }
                    cabinClass = parsedCabin;
                }

                double amount = effect.TryGetProperty("Amount", out JsonElement amountElement)
                    ? amountElement.GetDouble()
                    : 0.0;

                effects.Add(new TechnologyEffect { Type = type, CabinClass = cabinClass, Amount = amount });
            }

            return effects;
        }

        /// <summary>
        /// Seeds every airline's <see cref="Models.AirlineModels.Airline.ResearchedTechnologyIDs"/> from
        /// the technologies flagged pre-researched in the data file (e.g. Economy Class). A loaded game
        /// then adds what each airline researched itself (see SaveGameManager.AirlineConverter).
        /// </summary>
        private void SeedResearchState()
        {
            foreach (Airline airline in Airlines)
                foreach (Technology tech in Technologies.Where(t => t.IsBaseline))
                    airline.ResearchedTechnologyIDs.Add(tech.ID);
        }

        /// <summary>
        /// Loading the area data from the data files
        /// </summary>
        private void LoadAreas()
        {
            string JSONString = File.ReadAllText("Assets/AreaData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement JSONRoot = JSONDoc.RootElement;

            Areas = new ObservableCollection<Area>();

            foreach (JsonElement area in JSONRoot.EnumerateArray())
            {
                int id = area.GetProperty("Id").GetInt32();
                string name = area.GetProperty("Name").GetString();

                Areas.Add(new Area(id, name));
            }
        }

        /// <summary>
        /// Loading the country data from the data files
        /// </summary>
        private void LoadCountries()
        {
            string JSONString = File.ReadAllText("Assets/CountryData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement JSONRoot = JSONDoc.RootElement;

            Countries = new ObservableCollection<Country>();
            RegistrationTemplates = new ObservableCollection<RegistrationTemplate>();

            foreach (JsonElement country in JSONRoot.EnumerateArray())
            {
                //Create the country
                string name = country.GetProperty("Name").ToString();
                int ID = country.GetProperty("ID").GetInt32();
                string ISO2Code = country.GetProperty("ISO2Code").ToString();
                string ISO3Code = country.GetProperty("ISO3Code").ToString();

                Country _country = new Country();
                _country.Name = name;
                _country.ID = ID;
                _country.ISO2Code = ISO2Code;
                _country.ISO3Code = ISO3Code;

                Countries.Add(_country);
                _country = Countries.Last();

                //Create the registration template
                if (country.TryGetProperty("Registration", out JsonElement registration))
                {
                    try
                    {
                        string countryID = registration.GetProperty("CountryIdentifier").ToString();
                        bool separator = Convert.ToBoolean(registration.GetProperty("Separator").ToString());
                        string format = registration.GetProperty("Format").ToString();

                        RegistrationTemplates.Add(new RegistrationTemplate(countryID, separator, format, _country));
                    }catch
                    {
                        Console.WriteLine($"error while reading {_country.Name} - {registration.ToString()}");
                    }
                    
                }
            }

            // Create a mapping of CountryCode to Country instance
            try
            {
                CountryMap = Countries.ToDictionary(c => c.ID, c => c);
            }
            catch (ArgumentException)
            {
                // Find the duplicate ID by grouping
                var duplicateIds = Countries.GroupBy(c => c.ID)
                                            .Where(g => g.Count() > 1)
                                            .Select(g => g.Key);

                Console.WriteLine($"Error: Duplicate ID(s) found - {string.Join(", ", duplicateIds)}");
            }

            //Create a mapping of Country to Template
            RegistrationTemplateMap = RegistrationTemplates.ToDictionary(t => t.Country, t => t);
        }

        /// <summary>
        /// Loading the area change data from the data files
        /// </summary>
        private void LoadAreaChanges()
        {
            string JSONString = File.ReadAllText("Assets/AreaChangeData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement JSONRoot = JSONDoc.RootElement;

            // Setup the empty list
            AreaChanges = new List<AreaChange>();

            foreach (JsonElement change in JSONRoot.EnumerateArray())
            {
                int areaID = change.GetProperty("AreaId").GetInt32();
                int countryID = change.GetProperty("CountryId").GetInt32();
                DateTime date = DateTime.ParseExact(change.GetProperty("FromDate").GetString(), "dd-MM-yyyy", null);
                bool ignoreWar = change.GetProperty("IgnoreWar").GetBoolean();


                Area area = Areas.First(ar => ar.ID == areaID);
                Country country = Countries.First(co => co.ID == countryID);

                AreaChanges.Add(new AreaChange(area, country, date, ignoreWar));
            }

            // Order the change list by date. This used to be a bare `AreaChanges.OrderBy(...)` whose
            // result was discarded (LINQ doesn't sort in place), so the list stayed in file order - and
            // CheckAreaChanges applies changes in list order, the last one winning per area. Two areas
            // (128 Croatia (South), 133 Serbia (Central)) have a stray out-of-order entry at the end of
            // their block in AreaChangeData.json, so they ended up owned by the wrong country (known_bugs
            // #41). OrderBy is a stable sort: changes sharing a date keep their file order.
            AreaChanges = AreaChanges.OrderBy(ac => ac.ChangeDate).ToList();

            // Untouched copy of the full timeline - AreaChanges gets drained as changes are applied (see
            // AreaChangeTimeline's doc comment for why that makes it useless for "as of date X" lookups).
            AreaChangeTimeline = AreaChanges.ToList();
        }

        /// <summary>
        /// Set the AreaCountry mapping based on initial setting
        /// </summary>
        private void SetAreaCountryMap()
        {
            SetAreaCountryMap(new DateTime(1900, 1, 1));
        }

        /// <summary>
        /// Set the AreaCountry mapping based on date
        /// </summary>
        private void SetAreaCountryMap(DateTime date)
        {
            // Set dictionary
            AreaCountryMap = new Dictionary<Area, Country>();

            // Set each area at least to a country
            foreach (Area area in Areas)
            {
                Country country = Countries.First();
                AreaCountryMap.Add(area, country);
            }
        }

        /// <summary>
        /// Loading the global modifiers
        /// </summary>
        private void LoadGlobalModifiers()
        {
            // Initiate the global modifier object
            GlobalModifiers = new GlobalModifiers();

            // Select json file
            string JSONString = File.ReadAllText("Assets/GlobalData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement root = JSONDoc.RootElement;

            // Private function for reading all year values to a dictionary
            void readYearValue(JsonElement element, Dictionary<int, double> dictionary)
            {
                foreach (JsonProperty yearElement in element.EnumerateObject())
                {
                    // Convert the property name to an integer (year)
                    int year = int.Parse(yearElement.Name);

                    // Get the value as a double
                    double value = yearElement.Value.GetDouble();

                    // Example: Do something with the year and price
                    dictionary.Add(year, value);
                }
            }

            // Access the "FuelPrices" object
            GlobalModifiers.FuelPriceMap = new Dictionary<int, double>();
            JsonElement fuelPrices = root.GetProperty("FuelPrices");
            readYearValue(fuelPrices, GlobalModifiers.FuelPriceMap);

            // Access the "GlobalPassengers" object
            GlobalModifiers.GlobalPassengersMap = new Dictionary<int, double>();
            JsonElement globalPassengers = root.GetProperty("GlobalPassengers");
            readYearValue(globalPassengers, GlobalModifiers.GlobalPassengersMap);

            GlobalModifiers.CurrentFuelPrice = GlobalModifiers.CreateFuelPrice(0);
            GlobalModifiers.CurrentGlobalPassengers = 0;
            //GlobalModifiers.CurrentFuelPrice = new Price(GlobalModifiers.FuelPriceMap[y]);
            //GlobalModifiers.CurrentGlobalPassengers = GlobalModifiers.GlobalPassengersMap[y];
        }

        /// <summary>
        /// Loads the year -> annual inflation-rate-percent map from Assets/InflationData.json into
        /// <see cref="Inflations"/>. Consumed by GameTasks.CalculateInflation (compounds
        /// GlobalModifiers.InflationIndex each January) and ResearchManager (the "inflation_indexed_pricing"
        /// tech's per-route price escalation).
        /// </summary>
        private void LoadInflations()
        {
            string JSONString = File.ReadAllText("Assets/InflationData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement root = JSONDoc.RootElement;

            Inflations = new Dictionary<int, double>();
            foreach (JsonProperty yearElement in root.GetProperty("inflation_data").EnumerateObject())
                Inflations.Add(int.Parse(yearElement.Name), yearElement.Value.GetDouble());
        }

        /// <summary>
        /// Loads the flight cost rates and historical curves from Assets/CostData.json into
        /// <see cref="CostModifiers"/>. Every rate is required. A category without a curve is allowed
        /// (it stays 1.0), a curve for a category that does not exist is not.
        /// </summary>
        private void LoadCostData()
        {
            string JSONString = File.ReadAllText("Assets/CostData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement root = JSONDoc.RootElement;
            JsonElement rates = root.GetProperty("Rates");

            double Number(string name) => rates.GetProperty(name).GetDouble();

            JsonElement engineFactors = rates.GetProperty("MaintenanceEngineFactor");

            JsonElement cateringFactors = rates.GetProperty("CateringLevelFactor");

            FlightCostRates costRates = new FlightCostRates
            {
                GroundHours = Number("GroundHours"),
                FlightCrewHourly = new Price(Number("FlightCrewHourly")),
                CabinCrewHourly = new Price(Number("CabinCrewHourly")),
                MaintenancePerTonneHour = new Price(Number("MaintenancePerTonneHour")),
                MaintenanceEngineFactor = Enum.GetValues(typeof(EngineType)).Cast<EngineType>()
                    .ToDictionary(type => type, type => engineFactors.GetProperty(type.ToString()).GetDouble()),
                MaintenanceAgeFreeYears = rates.GetProperty("MaintenanceAgeFreeYears").GetInt32(),
                MaintenanceAgePerYear = Number("MaintenanceAgePerYear"),
                MaintenanceAgeCap = Number("MaintenanceAgeCap"),
                OutOfProductionFactor = Number("OutOfProductionFactor"),
                AirportPerTonne = new Price(Number("AirportPerTonne")),
                NavigationUnitRate = new Price(Number("NavigationUnitRate")),
                HandlingPerPassenger = new Price(Number("HandlingPerPassenger")),
                CateringPerPassenger = new Price(Number("CateringPerPassenger")),
                CateringLevelFactor = Enum.GetValues(typeof(CateringLevel)).Cast<CateringLevel>()
                    .ToDictionary(level => level, level => cateringFactors.GetProperty(level.ToString()).GetDouble()),
                PreservationPerTonneMonth = new Price(Number("PreservationPerTonneMonth"))
            };

            var curves = new Dictionary<CostCategory, HistoricalCurve>();
            foreach (JsonProperty curve in root.GetProperty("HistoricalModifiers").EnumerateObject())
            {
                CostCategory category = (CostCategory)Enum.Parse(typeof(CostCategory), curve.Name);
                curves.Add(category, new HistoricalCurve(curve.Value.EnumerateObject()
                    .Select(point => new KeyValuePair<int, double>(int.Parse(point.Name), point.Value.GetDouble()))));
            }

            CostModifiers = new CostModifiers(costRates, curves);
        }

        /// <summary>
        /// Loading the seat types and seat options. The first seat type listed for a class is its standard
        /// seat, so every class needs at least one.
        /// </summary>
        private void LoadCabinData()
        {
            string JSONString = File.ReadAllText("Assets/CabinData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement root = JSONDoc.RootElement;

            string Technology(JsonElement element) =>
                element.TryGetProperty("Technology", out JsonElement id) ? id.GetString() : null;

            List<SeatType> seatTypes = root.GetProperty("SeatTypes").EnumerateArray()
                .Select(s => new SeatType(
                    s.GetProperty("ID").GetString(),
                    (CabinClass)Enum.Parse(typeof(CabinClass), s.GetProperty("CabinClass").GetString()),
                    s.GetProperty("Name").GetString(),
                    s.GetProperty("RowLength").GetInt32(),
                    s.GetProperty("AbreastChange").GetInt32(),
                    new Price(s.GetProperty("Price").GetDouble()),
                    s.GetProperty("FromYear").GetInt32(),
                    Technology(s)))
                .ToList();

            List<CabinOption> options = root.GetProperty("Options").EnumerateArray()
                .Select(o => new CabinOption(
                    o.GetProperty("ID").GetString(),
                    (CabinOptionCategory)Enum.Parse(typeof(CabinOptionCategory), o.GetProperty("Category").GetString()),
                    o.GetProperty("Name").GetString(),
                    new Price(o.GetProperty("Price").GetDouble()),
                    o.GetProperty("FromYear").GetInt32(),
                    Technology(o)))
                .ToList();

            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                if (!seatTypes.Any(s => s.CabinClass == cabinClass))
                    throw new Exception($"CabinData.json has no seat type for {cabinClass}.");
            }

            CabinCatalog = new CabinCatalog(seatTypes, options);
        }

        private AircraftModel LoadAircraftFromJson(JsonElement aircraft, Manufacturer manufacturer)
        {
            //Create a new aircraftModel and set the correct properties
            AircraftModel aircraftModel = new AircraftModel(
                aircraft.GetProperty("Name").ToString(),
                aircraft.GetProperty("Family").ToString(),
                new Price(Convert.ToDouble(aircraft.GetProperty("Price").ToString())),
                (AircraftType)Enum.Parse(typeof(AircraftType), aircraft.GetProperty("AircraftType").ToString()),
                (EngineType)Enum.Parse(typeof(EngineType), aircraft.GetProperty("EngineType").ToString()),
                Convert.ToInt32(aircraft.GetProperty("CruisingSpeed").ToString()),
                Convert.ToInt32(aircraft.GetProperty("maxPax").ToString()),
                Convert.ToInt32(aircraft.GetProperty("maxCargo").ToString()),
                Convert.ToInt32(aircraft.GetProperty("maxRange").ToString()),
                Convert.ToInt32(aircraft.GetProperty("minRunwayLength").ToString()),
                aircraft.GetProperty("FuelConsumptionRate").GetDouble(),
                aircraft.GetProperty("MaximumTakeoffWeight").GetInt32(),
                aircraft.GetProperty("FlightCrew").GetInt32(),
                aircraft.GetProperty("CabinCrew").GetInt32(),
                aircraft.GetProperty("ProductionEndYear").GetInt32(),
                aircraft.GetProperty("CabinLength").GetInt32(),
                aircraft.GetProperty("SeatsAbreast").GetInt32(),
                manufacturer);

            if (aircraft.TryGetProperty("TotalBuilt", out JsonElement totalBuilt))
                aircraftModel.TotalBuilt = totalBuilt.GetInt32();

            DateTime startDate;
            DateTime endDate;

            // Extract the period if it exists
            if (aircraft.TryGetProperty("Period", out JsonElement period))
            {
                // Parse the "From" and "To" dates
                startDate = period.TryGetProperty("From", out var fromProperty) && DateTime.TryParseExact(fromProperty.GetString(), "dd-MM-yyyy", null, System.Globalization.DateTimeStyles.None, out var sdate)
                    ? sdate
                    : new DateTime(1900, 01, 01);

                endDate = period.TryGetProperty("To", out var toProperty) && DateTime.TryParseExact(toProperty.GetString(), "dd-MM-yyyy", null, System.Globalization.DateTimeStyles.None, out var edate)
                    ? edate
                    : new DateTime(2199, 12, 31);
            }
            else
            {
                // If "Period" does not exist, use default dates
                startDate = new DateTime(1900, 01, 01);
                endDate = new DateTime(2199, 12, 31);
            }

            //Set the period in which the aircraft is active.
            aircraftModel.SetPeriod(startDate, endDate);

            return aircraftModel;
        }

        /// <summary>
        /// Loading the aircraft data from the data files
        /// </summary>
        private void LoadAircrafts()
        {
            string JSONString = File.ReadAllText("Assets/ManufacturerData.json");
            JsonDocument JSONDoc = JsonDocument.Parse(JSONString);
            JsonElement JSONRoot = JSONDoc.RootElement;

            //Create a list to hold the aircrafts
            var aircrafts = new List<AircraftModel>();

            //Loop trough all the manufacturers and process the aircrafts
            foreach (JsonElement manufacturer in JSONRoot.EnumerateArray())
            {
                // Use LINQ to find the manufacturer by name
                Manufacturer Manufacturer = Manufacturers.FirstOrDefault(m => m.Name.Equals(manufacturer.GetProperty("Name").ToString(), StringComparison.OrdinalIgnoreCase));

                // Check if the Aircrafts property exists and is an array
                if (manufacturer.TryGetProperty("Aircrafts", out JsonElement aircraftsElement) && aircraftsElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement aircraft in aircraftsElement.EnumerateArray())
                    {

                        AircraftModel aircraftModel = LoadAircraftFromJson(aircraft, Manufacturer);

                        //Add the model to the aircrafts list
                        aircrafts.Add(aircraftModel);
                    }
                }

                //End of the manufacturer
            }

            //Create the observable collection
            AircraftModels = new ObservableCollection<AircraftModel>(aircrafts);

        }

        /// <summary>
        /// Loading the airliner data
        /// </summary>
        private void LoadAirliners()
        {
            Airliners = new ObservableCollection<Airliner>();
        }

        /// <summary>
        /// Loading the route data
        /// </summary>
        private void LoadRoutes()
        {
            Routes = new ObservableCollection<Route>();
        }

        /// <summary>
        /// Register all the game tasks that need to be execuded
        /// </summary>
        private void RegisterGameTasks()
        {
            //GameState.Instance.RegisterDailyTask(GameTasks.TestTask);
            GameState.Instance.RegisterDailyTask(GameTasks.CalculateRouteExecutions);
            GameState.Instance.RegisterDailyTask(GameTasks.CalculateFuelPrice);
            GameState.Instance.RegisterDailyTask(() => GameTasks.CheckIsActive());
            GameState.Instance.RegisterDailyTask(GameTasks.CheckAreaChanges);
            GameState.Instance.RegisterDailyTask(GameTasks.DeliverAircraft);

            GameState.Instance.RegisterMonthlyTask(GameTasks.CalculateGlobalPassengers);
            GameState.Instance.RegisterMonthlyTask(GameTasks.CalculateInflation);
            GameState.Instance.RegisterMonthlyTask(GameTasks.CalculateRouteDemand);
            GameState.Instance.RegisterMonthlyTask(ResearchManager.ProcessMonthly);
            GameState.Instance.RegisterMonthlyTask(GameTasks.RefreshUsedMarket);
        }

        // Public funcs
        public void SetupGameData()
        {
            // Load Core first
            LoadCoreData();

            // Load non-change data
            LoadNonChangeData();

            // Load change data
            LoadChangedata();
        }

        /// <summary>
        /// Date-driven consistency checks that are safe (and correct) to re-run every time a game
        /// becomes playable, whether that's a brand new game or one just loaded from a save - neither
        /// touches anything that carries state across time (area ownership and airport/aircraft
        /// activation are purely a function of the current date), unlike CurrentFuelPrice/
        /// CurrentGlobalPassengers/RouteDemands, which do carry state and must NOT be reset here (see
        /// InitializeNewGameModifiers, which is where that reset belongs - only for a truly new game
        /// that has no prior state to preserve).
        /// </summary>
        public async Task GameLoadedTasks()
        {
            await GameTasks.CheckAreaChanges();

            // skipRouteDemandReactions: true here specifically - both callers of GameLoadedTasks (New
            // Game/Load Game) immediately follow it with an explicit, properly-parallelized
            // GameTasks.CalculateRouteDemand(true) full sweep, so letting every airport's first-ever
            // activation check fire its own individual RouteDemand recalculation here would be
            // redundant - and, since those are serialized one at a time, catastrophically slow for
            // the thousands of airports that are typically already active on a fresh start.
            await GameTasks.CheckIsActive(skipRouteDemandReactions: true);
        }

        /// <summary>
        /// Seeds CurrentFuelPrice/CurrentGlobalPassengers from the starting year's baseline (both
        /// default to 0 straight out of SetupGameData/LoadGlobalModifiers) and does the initial route
        /// demand generation - only appropriate for a brand new game. A loaded game must NOT go through
        /// this: CurrentFuelPrice/CurrentGlobalPassengers are smoothed, path-dependent values that drift
        /// slowly from this same baseline over real gameplay (see GlobalModifiers.UpdateFuelPrice/
        /// UpdateGlobalPassengers), so resetting them to the raw baseline on every load was quietly
        /// discarding all of that accumulated drift - and since RouteDemand's daily demand pool is
        /// calculated from CurrentGlobalPassengers, that reset is what made every route's demand collapse
        /// after loading a save that had been played for a while. A loaded game restores the exact saved
        /// values instead (see the SaveGameManager converters) and reconstructs RouteDemands from those,
        /// so it never needs this seeding step at all.
        /// </summary>
        public async Task InitializeNewGameModifiers()
        {
            // Activate everything period-driven (airports, aircraft models, area ownership) for the
            // start date FIRST. Nothing here depends on the fuel/passenger seeding below, and doing it
            // first means a failure while seeding the baselines can't leave the world with zero active
            // airports - which is exactly what a new game showed before this reorder.
            await GameLoadedTasks();

            int y = GameState.Instance.CurrentDate.Year;
            GlobalModifiers.CurrentFuelPrice = GlobalModifiers.CreateFuelPrice(GlobalModifiers.FuelPriceMap[y]);
            GlobalModifiers.CurrentGlobalPassengers = GlobalModifiers.GlobalPassengersMap[y];

            await GameTasks.CalculateFuelPrice();
            await GameTasks.CalculateGlobalPassengers();
            await GameTasks.CalculateRouteDemand(true);
        }
    }
}
