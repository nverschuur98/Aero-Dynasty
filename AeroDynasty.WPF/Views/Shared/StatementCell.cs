namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// One value in a <see cref="StatementTable"/>. The consumer formats the text (money, count,
    /// percentage) - the table only lays it out and colours it by <see cref="Tone"/>.
    /// </summary>
    public class StatementCell
    {
        /// <summary>What is shown, already formatted (e.g. "$137,382", "($106,000)", "22%", "–").</summary>
        public string Text { get; set; }

        public StatementTone Tone { get; set; }

        /// <summary>0 to 100 draws a thin bar under the text (Ratio rows). NaN (the default) draws none.</summary>
        public double Bar { get; set; } = double.NaN;

        /// <summary>Hover text, typically the exact amount and period. Null/empty = no tooltip.</summary>
        public string ToolTip { get; set; }

        public StatementCell()
        {
        }

        public StatementCell(string text, StatementTone tone = StatementTone.Normal, double bar = double.NaN, string toolTip = null)
        {
            Text = text;
            Tone = tone;
            Bar = bar;
            ToolTip = toolTip;
        }
    }
}
