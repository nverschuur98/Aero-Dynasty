using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using AeroDynasty.Core.Enums;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.Core;
using AeroDynasty.Core.Models.TechnologyModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management
{
    /// <summary>
    /// One branch's horizontal band on the tree canvas. Bands are stacked top-to-bottom in a
    /// StackPanel (so they always fill the canvas width), each with its <see cref="Height"/>, a name
    /// label, and - for alternating bands - a faint <see cref="Background"/> tint, so a node's branch
    /// reads from which band it sits in.
    /// </summary>
    public class TechBandViewModel
    {
        public string Name { get; }
        public double Height { get; }
        public Brush Background { get; }

        public TechBandViewModel(string name, double height, bool tinted)
        {
            Name = name;
            Height = height;

            if (tinted)
            {
                SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(0x0C, 0xE0, 0xE1, 0xDD));
                brush.Freeze();
                Background = brush;
            }
            else
            {
                Background = Brushes.Transparent;
            }
        }
    }

    /// <summary>
    /// The Technology Tree screen: a research-budget slider (in its own card above) + points/drag
    /// readout, and a sideways node canvas laid out as one horizontal band per branch. Drives the
    /// player airline's <see cref="Airline.Research"/> directly; unlock clicks go through
    /// <see cref="ResearchManager.Research"/>. Refreshed every game tick by ResearchView's code-behind.
    /// </summary>
    public class ResearchViewModel : _BaseViewModel
    {
        private const double SubRowSpacing = 66;
        private const double BandHeaderHeight = 24; // name label + top padding
        private const double BandBottomPadding = 14;
        private const double CanvasRightPadding = 40;
        private const double CanvasLeftMargin = 10; // matches the branch title's left indent

        private readonly Airline _player;

        public IReadOnlyList<TechNodeViewModel> Nodes { get; }
        public IReadOnlyList<TechBandViewModel> Bands { get; }

        /// <summary>Natural pixel size of the node/connector layer. The band layer stretches wider than
        /// this to fill the viewport; the node layer stays this size, left-aligned.</summary>
        public double CanvasWidth { get; }
        public double CanvasHeight { get; }

        public ResearchViewModel()
        {
            _player = GameData.Instance.UserData.Airline;
            IReadOnlyList<Technology> techs = GameData.Instance.Technologies;

            List<TechNodeViewModel> nodes = new List<TechNodeViewModel>();
            List<TechBandViewModel> bands = new List<TechBandViewModel>();

            double y = 0;
            int bandIndex = 0;
            foreach (TechnologyBranch branch in Enum.GetValues(typeof(TechnologyBranch)))
            {
                List<Technology> branchTechs = techs.Where(t => t.Branch == branch).ToList();
                if (branchTechs.Count == 0)
                    continue;

                int maxSubRow = branchTechs.Max(t => t.Row);
                double contentTop = y + BandHeaderHeight;
                double bandHeight = BandHeaderHeight + (maxSubRow + 1) * SubRowSpacing + BandBottomPadding;

                foreach (Technology tech in branchTechs)
                    nodes.Add(new TechNodeViewModel(
                        tech, _player,
                        CanvasLeftMargin + tech.Column * TechNodeViewModel.ColSpacing,
                        contentTop + tech.Row * SubRowSpacing,
                        Research));

                bands.Add(new TechBandViewModel(FormatBranch(branch), bandHeight, bandIndex % 2 == 1));

                y += bandHeight;
                bandIndex++;
            }

            Nodes = nodes;
            Bands = bands;

            int maxColumn = techs.Any() ? techs.Max(t => t.Column) : 0;
            CanvasWidth = CanvasLeftMargin + maxColumn * TechNodeViewModel.ColSpacing + TechNodeViewModel.NodeWidth + CanvasRightPadding;
            CanvasHeight = y;
        }

        public double BudgetMax => ResearchProgram.BudgetMax;

        public double MonthlyBudgetAmount
        {
            get => _player.Research.MonthlyBudget.Amount;
            set
            {
                _player.Research.MonthlyBudget = new Price(value);
                OnPropertyChanged(nameof(MonthlyBudgetAmount));
                OnPropertyChanged(nameof(BudgetDisplay));
                OnPropertyChanged(nameof(PointsSummary));
            }
        }

        public string BudgetDisplay => $"{_player.Research.MonthlyBudget} / mo";
        public double ResearchPoints => _player.Research.ResearchPoints;
        public double PointsPerMonth => _player.Research.MonthlyPointYield();
        public string PointsSummary => $"{ResearchPoints:N0} pts  (+{PointsPerMonth:N0} / mo)";

        public double OutdatedTechDrag => ResearchManager.GetOutdatedTechDrag(_player);

        public string DragSummary
        {
            get
            {
                double drag = OutdatedTechDrag;
                if (drag <= 0)
                    return string.Empty;

                List<string> names = ResearchManager.OutdatedTechnologies(_player).Select(t => t.Name).ToList();
                return $"Outdated-tech drag: -{drag:N1} stars  ({string.Join(", ", names)})";
            }
        }

        public void Refresh()
        {
            OnPropertyChanged(nameof(BudgetMax));
            OnPropertyChanged(nameof(ResearchPoints));
            OnPropertyChanged(nameof(PointsPerMonth));
            OnPropertyChanged(nameof(PointsSummary));
            OnPropertyChanged(nameof(OutdatedTechDrag));
            OnPropertyChanged(nameof(DragSummary));

            foreach (TechNodeViewModel node in Nodes)
                node.Refresh();
        }

        private void Research(TechNodeViewModel node)
        {
            if (ResearchManager.Research(_player, node.Technology).Success)
                Refresh();
        }

        /// <summary>"FlightOperations" -> "Flight Operations". v1's visible branches are all single words.</summary>
        private static string FormatBranch(TechnologyBranch branch)
        {
            string name = branch.ToString();
            return string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
        }
    }
}
