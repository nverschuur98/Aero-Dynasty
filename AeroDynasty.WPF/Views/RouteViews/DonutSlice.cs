using System.Windows.Media;

namespace AeroDynasty.WPF.Views.RouteViews
{
    /// <summary>
    /// One wedge of a DonutChart. Value is expected to already be a positive magnitude (e.g. an
    /// expense's absolute value, not the negative Price it's stored as) - the chart only cares about
    /// proportions, not sign.
    /// </summary>
    public class DonutSlice
    {
        public string Label { get; }
        public double Value { get; }
        public Brush Color { get; }

        public DonutSlice(string label, double value, Brush color)
        {
            Label = label;
            Value = value;
            Color = color;
        }
    }
}
