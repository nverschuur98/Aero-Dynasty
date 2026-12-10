using AeroDynasty.Core.Models.AirlinerModels;
using AeroDynasty.Core.Models.CabinModels;
using AeroDynasty.Core.Models.Core;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace AeroDynasty.Core.Models.AircraftModels
{
    /// <summary>
    /// The order being put together. It raises its own totals when a line is added, removed or changed, so
    /// every screen showing the basket can bind to it directly. Not saved.
    /// </summary>
    public class AircraftBasket : ObservableCollection<AircraftOrderLine>
    {
        public int AircraftCount => this.Sum(l => l.Amount);
        public Price Total => this.Aggregate(new Price(0), (sum, line) => sum + line.TotalPrice);
        public string TotalText => Total.Currency.FormatWhole(Total.Amount);

        /// <summary>Says which used airliners dropped out of the basket; null when none did.</summary>
        public string Notice
        {
            get => _notice;
            private set
            {
                _notice = value;
                OnPropertyChanged(new PropertyChangedEventArgs(nameof(Notice)));
            }
        }
        private string _notice;

        /// <summary>Takes out the lines of listings that left the used market, and says so in <see cref="Notice"/>.</summary>
        public void DropListings(IReadOnlyCollection<UsedAircraftListing> gone)
        {
            List<AircraftOrderLine> lines = this.Where(l => l.IsUsed && gone.Contains(l.Listing)).ToList();
            if (lines.Count == 0)
                return;

            foreach (AircraftOrderLine line in lines)
                Remove(line);

            string names = string.Join(", ", lines.Select(l => $"{l.Model.Name} {l.Listing.SellerRegistration}"));
            Notice = $"No longer for sale, so taken out of your basket: {names}.";
        }

        /// <summary>Adds new aircraft, on the line that already holds this model with this cabin if there is one.</summary>
        public void AddNew(AircraftModel model, CabinLayout cabin, int amount)
        {
            AircraftOrderLine line = this.FirstOrDefault(l => !l.IsUsed && l.Model == model && l.Cabin.SameAs(cabin));

            if (line != null)
                line.Amount += amount;
            else
                Add(new AircraftOrderLine(model, cabin, amount));
        }

        protected override void InsertItem(int index, AircraftOrderLine item)
        {
            item.PropertyChanged += OnLineChanged;
            base.InsertItem(index, item);
            Notice = null;
        }

        protected override void SetItem(int index, AircraftOrderLine item)
        {
            this[index].PropertyChanged -= OnLineChanged;
            item.PropertyChanged += OnLineChanged;
            base.SetItem(index, item);
        }

        protected override void RemoveItem(int index)
        {
            this[index].PropertyChanged -= OnLineChanged;
            base.RemoveItem(index);
        }

        protected override void ClearItems()
        {
            foreach (AircraftOrderLine line in this)
                line.PropertyChanged -= OnLineChanged;

            base.ClearItems();
            Notice = null;
        }

        protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
        {
            base.OnCollectionChanged(e);
            RaiseTotals();
        }

        private void OnLineChanged(object sender, PropertyChangedEventArgs e) => RaiseTotals();

        private void RaiseTotals()
        {
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(AircraftCount)));
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Total)));
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(TotalText)));
        }
    }
}
