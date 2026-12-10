using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.RouteViews
{
    /// <summary>
    /// One toggleable line in a MultiTrendChart, plus the matching checkbox in its companion legend
    /// list - both bind to the same instance, so checking/unchecking a box immediately redraws the
    /// chart via IsVisible's PropertyChanged. Lives here (not in a ViewModel layer) since it's a
    /// shared display-model type both AeroDynasty.WPF's chart control and the App layer's
    /// ViewModels need to reference, and AeroDynasty.WPF must not depend back on the App project.
    /// </summary>
    public class TrendSeries : INotifyPropertyChanged
    {
        private bool _isVisible;

        public string Name { get; }
        public Brush Color { get; }
        public IEnumerable<(DateTime Date, double Value)> Values { get; }

        /// <summary>
        /// Governs axis-bound behavior (see ChartAxisScaling) - percentage series pin to a 0-100
        /// baseline unless the actual data falls outside it.
        /// </summary>
        public bool IsPercentage { get; }

        /// <summary>
        /// Purely a legend-list styling hint (indent/italic, mirroring the statistics table's
        /// sub-row treatment for per-class breakdowns) - has no effect on the chart itself.
        /// </summary>
        public bool IsSubSeries { get; }

        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible == value)
                    return;

                _isVisible = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
            }
        }

        public TrendSeries(string name, Brush color, IEnumerable<(DateTime Date, double Value)> values, bool isPercentage = false, bool isVisible = true, bool isSubSeries = false)
        {
            Name = name;
            Color = color;
            Values = values;
            IsPercentage = isPercentage;
            IsSubSeries = isSubSeries;
            _isVisible = isVisible;
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
