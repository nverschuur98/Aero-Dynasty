using System;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using AeroDynasty.Core.Models.AirlineModels;
using AeroDynasty.Core.Models.TechnologyModels;
using AeroDynasty.Core.Utilities;

namespace AeroDynasty.ViewModels.Management
{
    public enum TechNodeState
    {
        Researched,
        Available,
        Locked
    }

    /// <summary>
    /// One node on the technology-tree canvas. Canvas position is computed by
    /// <see cref="ResearchViewModel"/> (branch band + sub-row) and passed in. The look is a strict
    /// three-state scheme - Researched / Available / Locked - with no per-branch colour (the branch is
    /// conveyed by which horizontal band the node sits in). Clicking runs <see cref="ResearchCommand"/>;
    /// <see cref="ResearchManager.TryResearch"/> re-checks every condition, so an invalid click is a
    /// harmless no-op.
    /// </summary>
    public class TechNodeViewModel : _BaseViewModel
    {
        public const double NodeWidth = 150;
        public const double NodeHeight = 52;

        // The game starts in Jan 1946 (GameState.SetupGameState). A node available from then isn't
        // meaningfully year-gated, so its card shows "n/a" for the year rather than "1946".
        private const int GameStartYear = 1946;
        /// <summary>Horizontal distance between column origins. The gap between adjacent nodes is this minus <see cref="NodeWidth"/>.</summary>
        public const double ColSpacing = 210;

        // Muted three-state palette, matched to Colors.xaml tokens (frozen - shared across all nodes).
        private static readonly Brush ResearchedBorder = Frozen(0x40, 0x78, 0x4D); // IncomeColorD20
        private static readonly Brush ResearchedFill = FrozenArgb(0x2E, 0x40, 0x78, 0x4D);
        private static readonly Brush AvailableBorder = Frozen(0x32, 0x77, 0x82);  // SecondaryColorD10
        private static readonly Brush AvailableFill = FrozenArgb(0x12, 0xE0, 0xE1, 0xDD);
        private static readonly Brush LockedBorder = Frozen(0x59, 0x59, 0x63);
        private static readonly Brush TextNormal = Frozen(0xE0, 0xE1, 0xDD);        // LightAccentColor
        private static readonly Brush TextDim = Frozen(0x9E, 0x9F, 0x9D);           // LightAccentColorD30

        private readonly Airline _player;

        public Technology Technology { get; }
        public string Name => Technology.Name;
        public string Description => Technology.Description;

        public double CanvasLeft { get; }
        public double CanvasTop { get; }

        public TechNodeState State { get; private set; }
        public Brush NodeBorderBrush { get; private set; }
        public Brush NodeBackground { get; private set; }
        public Brush NodeForeground { get; private set; }
        public double NodeOpacity { get; private set; }
        public string StatusLabel { get; private set; }

        public ICommand ResearchCommand { get; }

        public TechNodeViewModel(Technology technology, Airline player, double canvasLeft, double canvasTop,
            Action<TechNodeViewModel> researchCallback)
        {
            Technology = technology;
            _player = player;
            CanvasLeft = canvasLeft;
            CanvasTop = canvasTop;

            ResearchCommand = new RelayCommand(() => researchCallback(this));

            Recompute();
        }

        public void Refresh() => Recompute();

        private void Recompute()
        {
            bool prereqsMet = Technology.RequiredTechnologyIDs.All(id => _player.ResearchedTechnologyIDs.Contains(id));
            bool dateReached = GameState.Instance.CurrentDate >= Technology.AvailableDate;

            if (Technology.IsResearched)
                State = TechNodeState.Researched;
            else if (prereqsMet && dateReached)
                State = TechNodeState.Available;
            else
                State = TechNodeState.Locked;

            // The card always carries the availability year - "n/a" when the tech isn't year-gated.
            string year = Technology.AvailableDate.Year <= GameStartYear
                ? "n/a"
                : Technology.AvailableDate.Year.ToString();

            switch (State)
            {
                case TechNodeState.Researched:
                    NodeBorderBrush = ResearchedBorder;
                    NodeBackground = ResearchedFill;
                    NodeForeground = TextNormal;
                    NodeOpacity = 1.0;
                    StatusLabel = $"{year} · Researched";
                    break;

                case TechNodeState.Available:
                    NodeBorderBrush = AvailableBorder;
                    NodeBackground = AvailableFill;
                    NodeForeground = TextNormal;
                    NodeOpacity = 1.0;
                    StatusLabel = $"{year} · " + (Technology.ResearchCost <= 0 ? "Ready" : $"{Technology.ResearchCost:N0} pts");
                    break;

                default:
                    NodeBorderBrush = LockedBorder;
                    NodeBackground = Brushes.Transparent;
                    NodeForeground = TextDim;
                    NodeOpacity = 0.75;
                    StatusLabel = $"{year} · " + (dateReached ? "prereq needed" : "locked");
                    break;
            }

            OnPropertyChanged(nameof(State));
            OnPropertyChanged(nameof(NodeBorderBrush));
            OnPropertyChanged(nameof(NodeBackground));
            OnPropertyChanged(nameof(NodeForeground));
            OnPropertyChanged(nameof(NodeOpacity));
            OnPropertyChanged(nameof(StatusLabel));
        }

        private static Brush Frozen(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Brush FrozenArgb(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
