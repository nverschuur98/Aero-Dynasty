using AeroDynasty.Core.Models.Core;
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

        protected override void InsertItem(int index, AircraftOrderLine item)
        {
            item.PropertyChanged += OnLineChanged;
            base.InsertItem(index, item);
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
