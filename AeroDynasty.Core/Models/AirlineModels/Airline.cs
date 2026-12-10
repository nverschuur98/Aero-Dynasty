using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.TechnologyModels;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.CabinModels;

namespace AeroDynasty.Core.Models.AirlineModels
{
    public class Airline : _BaseModel
    {
        private Price _cashBalance { get; set; }
        private string _name { get; set; }
        private Rating _overallReputation;
        private readonly Dictionary<CabinClass, Rating> _classReputations = new Dictionary<CabinClass, Rating>();

        /// <summary>
        /// Company-level P&amp;L history lines with no per-route home (research spend now; staff, loans,
        /// leasing, etc. later). See <see cref="AirlineFinances"/>.
        /// </summary>
        public AirlineFinances Finances { get; } = new AirlineFinances();

        /// <summary>This airline's R&amp;D program (monthly budget + research-point pool). v1 drives only the player's.</summary>
        public ResearchProgram Research { get; } = new ResearchProgram();

        /// <summary>
        /// IDs of technologies this airline has researched - the source of truth.
        /// Seeded from the data file's pre-researched nodes; ask ResearchManager what can come next.
        /// </summary>
        public HashSet<string> ResearchedTechnologyIDs { get; } = new HashSet<string>();

        /// <summary>Cabin classes this airline may sell. Economy always; the others are unlocked by research.</summary>
        public HashSet<CabinClass> UnlockedCabinClasses { get; } = new HashSet<CabinClass> { CabinClass.Economy };

        /// <summary>The cabins saved per model. Add to it through CabinService.</summary>
        public List<SavedCabinConfiguration> CabinConfigurations { get; } = new List<SavedCabinConfiguration>();

        /// <summary>Paid for, not delivered yet. FleetService adds to it and delivers from it.</summary>
        public List<AircraftOnOrder> OnOrder { get; } = new List<AircraftOnOrder>();

        public string Name
        {
            get
            {
                return _name;
            }
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
            }
        }
        public Country Country { get; set; }

        private IReadOnlyList<ServiceLevel> _serviceLevels = new[] { ServiceLevel.CreateStandard() };

        /// <summary>
        /// This airline's service levels, Standard always among them. Replaced as a whole, never edited in
        /// place; change it through ServiceLevelService.
        /// </summary>
        public IReadOnlyList<ServiceLevel> ServiceLevels
        {
            get => _serviceLevels;
            internal set
            {
                _serviceLevels = value;
                OnPropertyChanged(nameof(ServiceLevels));
            }
        }

        /// <summary>The level with this id, or Standard if there is none.</summary>
        public ServiceLevel GetServiceLevel(string id)
        {
            IReadOnlyList<ServiceLevel> levels = _serviceLevels;
            return levels.FirstOrDefault(l => l.Id == id) ?? levels.First(l => l.IsStandard);
        }

        /// <summary>
        /// This airline's hubs, the first one being the home hub. Grant one through HubService, so the
        /// rules for opening a hub apply to every airline alike.
        /// </summary>
        public ObservableCollection<AirlineHub> Hubs { get; } = new ObservableCollection<AirlineHub>();

        /// <summary>Null for an airline without a hub.</summary>
        public AirlineHub HomeHub => Hubs.FirstOrDefault();

        /// <summary>
        /// General-purpose star rating (1.0-5.0) - what GameTasks.CalculateRouteExecutions' per-class
        /// demand competition combines with each class's own rating (see GetReputation) via
        /// sqrt(overall^2 + class^2), so a strong overall carrier doesn't get shut out of a class it
        /// merely hasn't built a dedicated reputation in yet, and a narrowly-focused one can't win a
        /// class purely on overall prestige either.
        /// </summary>
        public Rating OverallReputation
        {
            get => _overallReputation;
            set
            {
                _overallReputation = value;
                OnPropertyChanged(nameof(OverallReputation));
            }
        }

        /// <summary>The cash from the data file, in <see cref="GlobalModifiers.PriceBaseYear"/> money. Never changes.</summary>
        private readonly double _seedCapital;

        /// <summary>The cash a game starting in <paramref name="startYear"/> gives this airline, inflation included.</summary>
        public Price GetStartingCapital(int startYear)
        {
            return new Price(_seedCapital) * GlobalModifiers.GetPriceLevel(GameData.Instance.Inflations, startYear);
        }

        public Price CashBalance
        {
            get
            {
                return _cashBalance;
            }
            set
            {
                _cashBalance = value;
                OnPropertyChanged(nameof(CashBalance));
            }
        }

        /// <param name="classReputations">
        /// Per-class star ratings. When null (e.g. seeding a brand new game from AirlineData.json,
        /// which only has one reputation number per airline), every class defaults to a fresh Rating
        /// equal to <paramref name="overallReputation"/> - no invented variance, since nothing today
        /// specifies how an airline's class-specific reputations should differ from its overall one at
        /// creation time. They can diverge later through gameplay/manual tuning.
        /// </param>
        public Airline(string name, Country country, Price cashbalance, double overallReputation, IDictionary<CabinClass, Rating> classReputations = null)
        {
            Name = name;
            Country = country;
            CashBalance = cashbalance;
            _seedCapital = cashbalance.Amount;
            OverallReputation = new Rating(overallReputation);

            foreach (CabinClass cabinClass in Enum.GetValues(typeof(CabinClass)))
            {
                _classReputations[cabinClass] = classReputations != null && classReputations.TryGetValue(cabinClass, out Rating rating)
                    ? rating
                    : new Rating(overallReputation);
            }
        }

        /// <summary>
        /// This airline's reputation specifically within one cabin class (e.g. a carrier can be
        /// excellent in Economy and mediocre in First) - see OverallReputation for the general-purpose
        /// rating these combine with in demand competition.
        /// </summary>
        public Rating GetReputation(CabinClass cabinClass) => _classReputations[cabinClass];

        public void SetReputation(CabinClass cabinClass, Rating rating)
        {
            _classReputations[cabinClass] = rating;
        }

        #region Cash Transactions
        /// <summary>
        /// Add an amount to the cash balance
        /// </summary>
        /// <param name="amount">the amount to add</param>
        /// <exception cref="Exception"></exception>
        public void addCash(double amount)
        {
            CashBalance += amount;
            OnPropertyChanged(nameof(CashBalance));
        }

        /// <summary>
        /// Add an amount to the cash balance
        /// </summary>
        /// <param name="amount"></param>
        public void addCash(Price amount)
        {
            CashBalance += amount.Amount;
            OnPropertyChanged(nameof(CashBalance));
        }

        /// <summary>
        /// Returns if there is sufficient cash
        /// </summary>
        /// <param name="amount">the amount to pay</param>
        /// <returns></returns>
        private bool _sufficientCash(double amount)
        {
            if (amount <= CashBalance.Amount)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Returns if there is sufficient cash
        /// </summary>
        /// <param name="amount">the amount to pay</param>
        /// <returns></returns>
        public bool SufficientCash(Price amount)
        {
            return _sufficientCash(amount.Amount);
        }

        /// <summary>
        /// Returns if there is sufficient cash
        /// </summary>
        /// <param name="amount">the amount to pay</param>
        /// <returns></returns>
        public bool SufficientCash(double amount)
        {
            return _sufficientCash(amount);
        }

        /// <summary>
        /// Subtracts an amount from the cash balance
        /// </summary>
        /// <param name="amount"></param>
        /// <exception cref="Exception"></exception>
        private void _subtractCash(double amount)
        {
            if (SufficientCash(amount))
            {
                CashBalance.Amount -= amount;
                OnPropertyChanged(nameof(CashBalance));
            }
            else
            {
                throw new Exception("Not enough cash");
            }
        }

        /// <summary>
        /// Subtract an amount from the cash balance
        /// </summary>
        /// <param name="amount">the amount to subtract</param>
        public void SubtractCash(Price amount)
        {
            _subtractCash(amount.Amount);
        }

        /// <summary>
        /// Subtract an amount from the cash balance
        /// </summary>
        /// <param name="amount">the amount to subtract</param>
        public void SubtractCash(Double amount)
        {
            _subtractCash(amount);
        }

        #endregion
    }
}
