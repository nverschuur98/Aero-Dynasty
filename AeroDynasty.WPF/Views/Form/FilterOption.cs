namespace AeroDynasty.WPF.Views.Form
{
    /// <summary>One filter button of a <see cref="FilterBar"/>.</summary>
    public class FilterOption
    {
        /// <summary>What <see cref="FilterBar.SelectedKey"/> becomes when this button is pressed.</summary>
        public string Key { get; set; }

        /// <summary>The button text, including any count ("All · 4,712").</summary>
        public string Label { get; set; }

        public FilterOption()
        {
        }

        public FilterOption(string key, string label)
        {
            Key = key;
            Label = label;
        }
    }
}
