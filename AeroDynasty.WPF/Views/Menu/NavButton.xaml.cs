using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AeroDynasty.WPF.Views.Menu
{
    /// <summary>
    /// A flat navigation button for the top section bar and the per-section sidebars - distinct from
    /// <see cref="MenuButton"/> (the bordered, upper-cased *action* button). No border by default,
    /// Title Case, a subtle fill on hover, and a coral accent edge when <see cref="IsActive"/>: an
    /// underline for <see cref="System.Windows.Controls.Orientation.Horizontal"/> (the top nav) and a
    /// left bar for <see cref="System.Windows.Controls.Orientation.Vertical"/> (a sidebar rail).
    /// </summary>
    public partial class NavButton : UserControl
    {
        public static readonly DependencyProperty CommandProperty =
            DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(NavButton), new PropertyMetadata(null));

        public static readonly DependencyProperty CommandParameterProperty =
            DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(NavButton), new PropertyMetadata(null));

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(nameof(Label), typeof(string), typeof(NavButton), new PropertyMetadata(null));

        // A new DP scoped to NavButton, matching MenuButton's own IsEnabled DP - not an override of
        // the inherited UIElement.IsEnabled.
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.Register(nameof(IsEnabled), typeof(bool), typeof(NavButton), new PropertyMetadata(true));

        /// <summary>True for whichever nav target the app is currently showing - draws the accent edge.</summary>
        public static readonly DependencyProperty IsActiveProperty =
            DependencyProperty.Register(nameof(IsActive), typeof(bool), typeof(NavButton), new PropertyMetadata(false));

        /// <summary>Horizontal = top nav (accent underline, centred). Vertical = sidebar rail (accent left bar, left-aligned).</summary>
        public static readonly DependencyProperty OrientationProperty =
            DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(NavButton), new PropertyMetadata(Orientation.Horizontal));

        public ICommand Command
        {
            get => (ICommand)GetValue(CommandProperty);
            set => SetValue(CommandProperty, value);
        }

        public object CommandParameter
        {
            get => GetValue(CommandParameterProperty);
            set => SetValue(CommandParameterProperty, value);
        }

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public bool IsEnabled
        {
            get => (bool)GetValue(IsEnabledProperty);
            set => SetValue(IsEnabledProperty, value);
        }

        public bool IsActive
        {
            get => (bool)GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        public Orientation Orientation
        {
            get => (Orientation)GetValue(OrientationProperty);
            set => SetValue(OrientationProperty, value);
        }

        public NavButton()
        {
            InitializeComponent();
        }
    }
}
