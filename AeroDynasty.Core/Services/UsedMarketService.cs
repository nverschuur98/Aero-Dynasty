using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AircraftModels;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AeroDynasty.Core.Services
{
    /// <summary>
    /// The one implementation of <see cref="IUsedMarketService"/>. Stateless: the listings live in
    /// GameData.UsedListings. The numbers are the ones approved in AeroDynasty.AI/context/used_market_plan.md;
    /// the pure rules (weights, price) are static methods of their own so they are easy to tune.
    /// </summary>
    public class UsedMarketService : IUsedMarketService
    {
        // Market size and turnover
        private const int _minListings = 25;
        private const int _maxListings = 40;
        private const double _monthlySaleChance = 0.20;
        private const int _maxMonthsListed = 6;

        // How often a type turns up
        private const double _rampStartYears = 1;
        private const double _rampFullYears = 5;
        private const double _fadeYears = 5;

        // The airframe
        private const double _minKmPerYear = 90000;
        private const double _maxKmPerYear = 190000;

        // The price
        private const double _depreciationPerYear = 0.07;
        private const double _minAgeFactor = 0.25;
        private const double _kmPriceSpread = 0.10;
        private const double _priceNoise = 0.10;
        private const double _maxShareOfNew = 0.85;

        // First class, where the player has unlocked it: how often a cabin has one, and the share of its length
        private const double _firstCabinChance = 0.5;
        private const double _minFirstShare = 0.10;
        private const double _maxFirstShare = 0.20;

        private static readonly Random _random = new Random();

        public IReadOnlyList<UsedAircraftListing> GetListings()
        {
            return GameData.Instance.UsedListings.ToList();
        }

        public void Refresh()
        {
            DateTime today = GameState.Instance.CurrentDate;

            List<UsedAircraftListing> gone = GameData.Instance.UsedListings
                .Where(l => l.ListedOn.AddMonths(_maxMonthsListed) <= today || _random.NextDouble() < _monthlySaleChance)
                .ToList();

            foreach (UsedAircraftListing listing in gone)
                GameData.Instance.UsedListings.Remove(listing);

            GameData.Instance.UserData.Basket.DropListings(gone);

            TopUp(today);
        }

        public string CheckPurchase(Airline buyer, IReadOnlyList<UsedAircraftListing> listings)
        {
            if (buyer == null)
                return "An order needs an airline to buy it.";

            if (listings == null || listings.Count == 0)
                return "The order is empty.";

            if (listings.Distinct().Count() != listings.Count)
                return "A used airliner can only be bought once.";

            foreach (UsedAircraftListing listing in listings)
            {
                if (listing == null || !GameData.Instance.UsedListings.Contains(listing))
                    return $"The {listing?.Model.Name} {listing?.SellerRegistration} is no longer for sale.";
            }

            // Without one the airliners cannot be registered (Registration throws).
            if (!GameData.Instance.RegistrationTemplates.Any(t => t.Country == buyer.Country))
                return $"Aircraft cannot be registered in {buyer.Country?.Name}.";

            Price total = GetTotal(listings);

            if (!buyer.SufficientCash(total))
            {
                Price missing = total - buyer.CashBalance;
                return $"Not enough cash: {missing.Currency.FormatWhole(missing.Amount)} short.";
            }

            return null;
        }

        public OperationResult<IReadOnlyList<Airliner>> Purchase(Airline buyer, IReadOnlyList<UsedAircraftListing> listings)
        {
            string problem = CheckPurchase(buyer, listings);

            if (problem != null)
                return OperationResult<IReadOnlyList<Airliner>>.Fail(problem);

            // Paid in one go, so the order can never stop halfway.
            buyer.SubtractCash(GetTotal(listings));

            List<Airliner> bought = new List<Airliner>();

            foreach (UsedAircraftListing listing in listings)
            {
                // Added one at a time: the next registration number is worked out from GameData.Airliners.
                Airliner airliner = new Airliner(new Registration(buyer.Country), listing.Model, buyer, listing.ProductionDate);
                airliner.ApplyLayout(listing.Cabin);
                airliner.AddKmFlown(listing.KmFlown);

                GameData.Instance.Airliners.Add(airliner);
                GameData.Instance.UsedListings.Remove(listing);
                bought.Add(airliner);
            }

            return OperationResult<IReadOnlyList<Airliner>>.Ok(bought);
        }

        public OperationResult<IReadOnlyList<Airliner>> PlaceOrder(Airline buyer, IReadOnlyList<AircraftOrderLine> lines, IFleetService fleet)
        {
            List<UsedAircraftListing> used = lines.Where(l => l.IsUsed).Select(l => l.Listing).ToList();
            List<AircraftOrderLine> fresh = lines.Where(l => !l.IsUsed).ToList();

            // First the whole order against the cash, so a shortfall names what is missing for all of it
            Price total = lines.Aggregate(new Price(0), (sum, line) => sum + line.TotalPrice);

            if (buyer != null && !buyer.SufficientCash(total))
            {
                Price missing = total - buyer.CashBalance;
                return OperationResult<IReadOnlyList<Airliner>>.Fail($"Not enough cash: {missing.Currency.FormatWhole(missing.Amount)} short.");
            }

            string problem = (used.Count > 0 ? CheckPurchase(buyer, used) : null)
                ?? (fresh.Count > 0 || used.Count == 0 ? fleet.CheckPurchase(buyer, fresh) : null);

            if (problem != null)
                return OperationResult<IReadOnlyList<Airliner>>.Fail(problem);

            List<Airliner> bought = new List<Airliner>();

            // Neither can be refused any more: both were just checked and the cash covers the two together
            // New aircraft are only ordered here (they arrive later), so the list holds the used ones
            if (fresh.Count > 0)
                fleet.Purchase(buyer, fresh);
            if (used.Count > 0)
                bought.AddRange(Purchase(buyer, used).Value);

            return OperationResult<IReadOnlyList<Airliner>>.Ok(bought);
        }

        // Pure rules

        /// <summary>
        /// A type's chance of being the next one listed, relative to the others: how many were built, times a
        /// ramp (nothing in its first year, full from year five), times a fade over the last years of its period.
        /// </summary>
        public static double GetWeight(AircraftModel model, DateTime today)
        {
            double ramp = Clamp((GetYears(model.StartDate, today) - _rampStartYears) / (_rampFullYears - _rampStartYears));
            double fade = Clamp(GetYears(today, model.EndDate) / _fadeYears);

            return model.TotalBuilt * ramp * fade;
        }

        /// <summary>
        /// What a used airframe is asked for: today's new price, less age, give or take its km (1.0 at the
        /// average for its age) and <paramref name="noise"/> (around 1.0), and never close to a new one.
        /// </summary>
        public static Price GetAskingPrice(Price newPrice, double ageYears, double kmFlown, double noise)
        {
            double ageFactor = Math.Max(_minAgeFactor, 1.0 - _depreciationPerYear * ageYears);

            double averageKmPerYear = (_minKmPerYear + _maxKmPerYear) / 2;
            double halfRange = (_maxKmPerYear - _minKmPerYear) / 2;
            double kmPerYear = ageYears > 0 ? kmFlown / ageYears : averageKmPerYear;
            double kmFactor = 1.0 - _kmPriceSpread * Math.Max(-1.0, Math.Min(1.0, (kmPerYear - averageKmPerYear) / halfRange));

            return newPrice * Math.Min(_maxShareOfNew, ageFactor * kmFactor * noise);
        }

        // Private funcs

        private static void TopUp(DateTime today)
        {
            Airline player = GameData.Instance.UserData.Airline;

            // Sellers whose country can register an aircraft, so the listing has a registration to show
            List<Airline> sellers = GameData.Instance.Airlines
                .Where(a => a != player && GameData.Instance.RegistrationTemplates.Any(t => t.Country == a.Country))
                .ToList();

            List<AircraftModel> models = GameData.Instance.AircraftModels
                .Where(m => m.IsActive && GetWeight(m, today) > 0)
                .ToList();

            if (sellers.Count == 0 || models.Count == 0)
                return;

            List<double> weights = models.Select(m => GetWeight(m, today)).ToList();
            int target = _random.Next(_minListings, _maxListings + 1);

            while (GameData.Instance.UsedListings.Count < target)
            {
                AircraftModel model = models[PickIndex(weights)];
                Airline seller = sellers[_random.Next(sellers.Count)];

                GameData.Instance.UsedListings.Add(CreateListing(model, seller, player, today));
            }
        }

        private static UsedAircraftListing CreateListing(AircraftModel model, Airline seller, Airline player, DateTime today)
        {
            // Built between the type's introduction and the last day it was built, but at least a year ago
            DateTime earliest = model.StartDate;
            DateTime latest = today.AddYears(-1);
            DateTime lineClosed = new DateTime(model.ProductionEndYear, 12, 31);

            if (lineClosed < latest)
                latest = lineClosed;
            if (latest < earliest)
                latest = earliest;

            DateTime built = earliest.AddDays(_random.Next((latest - earliest).Days + 1));

            double age = GetYears(built, today);
            double km = Math.Round(age * Between(_minKmPerYear, _maxKmPerYear));
            Price price = GetAskingPrice(model.Price, age, km, Between(1 - _priceNoise, 1 + _priceNoise));

            return new UsedAircraftListing(model, built, km, CreateCabin(model, player),
                seller.Name, CreateRegistrationText(seller.Country), today, price);
        }

        // All Economy, or Economy and First. Never a class the player has not unlocked.
        private static CabinLayout CreateCabin(AircraftModel model, Airline player)
        {
            if (model.maxPax <= 0 || model.SeatsAbreast <= 0
                || player == null || !player.UnlockedCabinClasses.Contains(CabinClass.First)
                || _random.NextDouble() >= _firstCabinChance)
                return CabinLayout.CreateDefault(model);

            CabinCatalog catalog = GameData.Instance.CabinCatalog;
            SeatType economy = catalog.GetSeatType(CabinClass.Economy, null);
            SeatType first = catalog.GetSeatType(CabinClass.First, null);

            // A First seat takes more floor than the Economy seats it replaces
            double economyLength = (double)economy.RowLength / Math.Max(1, model.SeatsAbreast + economy.AbreastChange);
            double firstLength = (double)first.RowLength / Math.Max(1, model.SeatsAbreast + first.AbreastChange);

            double share = Between(_minFirstShare, _maxFirstShare);
            int firstSeats = (int)(model.maxPax * share * economyLength / firstLength);
            int economySeats = (int)(model.maxPax * (1 - share));

            if (firstSeats <= 0)
                return CabinLayout.CreateDefault(model);

            return new CabinLayout(c => c == CabinClass.Economy ? economySeats : c == CabinClass.First ? firstSeats : 0);
        }

        // Text only: the seller's airliners are not simulated, so the number is not checked against any.
        private static string CreateRegistrationText(Country country)
        {
            RegistrationTemplate template = GameData.Instance.RegistrationTemplates.First(t => t.Country == country);
            double combinations = Math.Pow(template.IsLetterFormat ? 26 : 10, template.Format.Length);

            return new Registration(country, _random.Next(1, (int)Math.Min(combinations, 100000))).ReturnValue;
        }

        private static int PickIndex(IReadOnlyList<double> weights)
        {
            double roll = _random.NextDouble() * weights.Sum();

            for (int i = 0; i < weights.Count; i++)
            {
                roll -= weights[i];

                if (roll < 0)
                    return i;
            }

            return weights.Count - 1;
        }

        private static double Between(double low, double high) => low + _random.NextDouble() * (high - low);

        private static double Clamp(double value) => Math.Max(0.0, Math.Min(1.0, value));

        private static double GetYears(DateTime from, DateTime to) => (to - from).TotalDays / 365.25;

        private static Price GetTotal(IReadOnlyList<UsedAircraftListing> listings)
        {
            return listings.Aggregate(new Price(0), (sum, listing) => sum + listing.AskingPrice);
        }
    }
}
