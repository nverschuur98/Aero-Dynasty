using System.Windows;
using System.Windows.Data;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// One column of a <see cref="RecordTable"/>, declared in XAML inside RecordTable.Columns. Give it
    /// either a <see cref="Binding"/> (plain text, the common case) or a <see cref="CellTemplate"/>
    /// (pills, stars, a two-line name, a bar - anything).
    /// </summary>
    public class RecordColumn
    {
        /// <summary>Column title, shown upper-cased. Units go in <see cref="Unit"/>/<see cref="Prefix"/>, or here ("Range km").</summary>
        public string Header { get; set; }

        /// <summary>Name by which <see cref="RecordTable.HiddenColumns"/> can leave this column out. Optional.</summary>
        public string Key { get; set; }

        /// <summary>A small caption above the title that groups neighbouring columns ("Capacity"). Optional.</summary>
        public string Group { get; set; }

        /// <summary>
        /// Pixels ("150") or a star share of what is left ("*", "2*"). Star columns only make sense when
        /// the table is NOT inside a horizontal ScrollViewer (there is no "what is left" in there).
        /// </summary>
        public GridLength Width { get; set; } = new GridLength(120);

        /// <summary>Alignment of the title and of plain-text cells. Right for numbers.</summary>
        public HorizontalAlignment Alignment { get; set; } = HorizontalAlignment.Left;

        /// <summary>What a plain-text cell shows (may carry a StringFormat). Ignored when CellTemplate is set.</summary>
        public BindingBase Binding { get; set; }

        /// <summary>
        /// A unit written muted before a plain-text value, taken from the row (a currency symbol, "from $").
        /// Optional.
        /// </summary>
        public BindingBase Prefix { get; set; }

        /// <summary>A unit written muted after a plain-text value ("km/h"). Optional.</summary>
        public string Unit { get; set; }

        /// <summary>Text style of a plain-text cell. Defaults to TableCellText, or TableCellNumber when right-aligned.</summary>
        public Style TextStyle { get; set; }

        public DataTemplate CellTemplate { get; set; }

        /// <summary>
        /// Makes the heading clickable: this is what <see cref="RecordTable.SortCommand"/> is run with, and
        /// what <see cref="RecordTable.SortedBy"/> is matched against. Optional.
        /// </summary>
        public string SortKey { get; set; }
    }
}
