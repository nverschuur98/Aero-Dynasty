namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// What a <see cref="StatementRow"/> is, which decides its height, weight, background and whether
    /// it folds. Child rows belong to the nearest Parent row above them.
    /// </summary>
    public enum StatementRowKind
    {
        /// <summary>A caption that groups the lines below it ("FLIGHTS"). No values.</summary>
        Section,

        /// <summary>A line that has Child rows under it. Its own values are the sum of the children; clicking it folds them away.</summary>
        Parent,

        /// <summary>An indented breakdown of the Parent above (a cabin class, an aircraft type).</summary>
        Child,

        /// <summary>A plain line.</summary>
        Line,

        /// <summary>A result of the lines above it ("Route result"): bold, faint band, rule above.</summary>
        Subtotal,

        /// <summary>The final result ("Net result", "Balance"): the heaviest row.</summary>
        Total,

        /// <summary>A quiet percentage under a total ("Margin", "Filling %"); a cell may carry a thin bar.</summary>
        Ratio,

        /// <summary>One folded row standing in for lines that exist but are not tracked yet. Label only, no values.</summary>
        Untracked
    }

    /// <summary>How a <see cref="StatementCell"/>'s text is coloured.</summary>
    public enum StatementTone
    {
        /// <summary>The normal light text colour.</summary>
        Normal,

        /// <summary>Money out (muted red).</summary>
        Negative,

        /// <summary>A good result (muted green) - used for positive Subtotal/Total values.</summary>
        Positive,

        /// <summary>Nothing happened: drawn faint so empty rows recede.</summary>
        Zero
    }

    /// <summary>Where a <see cref="StatementColumn"/> sits in the table.</summary>
    public enum StatementColumnKind
    {
        /// <summary>YTD, All time, This month: pinned beside the labels on a faint band, never scrolls away.</summary>
        Summary,

        /// <summary>One month / quarter / year: scrolls horizontally next to the pinned part.</summary>
        Period
    }
}
