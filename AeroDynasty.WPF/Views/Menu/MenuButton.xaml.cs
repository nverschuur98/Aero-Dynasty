using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace AeroDynasty.WPF.Views.Menu
{
    /// <summary>
    /// Interaction logic for MenuButton.xaml
    /// </summary>
    public partial class MenuButton : UserControl
    {
        public static readonly DependencyProperty CommandProperty = 
            DependencyProperty.Register(
                "Command", 
                typeof(ICommand), 
                typeof(MenuButton), 
                new PropertyMetadata(null));

        public static readonly DependencyProperty CommandParameterProperty =
            DependencyProperty.Register(
                "CommandParameter",
                typeof(object),
                typeof(MenuButton),
                new PropertyMetadata(null));

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(
                "Label", 
                typeof(string), 
                typeof(MenuButton), 
                new PropertyMetadata(null));

        /// <summary>Primary call-to-action styling: coral fill with dark text (e.g. a wizard's Finish button).</summary>
        public static readonly DependencyProperty IsPrimaryProperty =
            DependencyProperty.Register(
                "IsPrimary",
                typeof(bool),
                typeof(MenuButton),
                new PropertyMetadata(false));

        /// <summary>Toggled/selected styling: a coral outline, without the full primary fill (e.g. the active option in a group).</summary>
        public static readonly DependencyProperty IsActiveProperty =
            DependencyProperty.Register(
                "IsActive",
                typeof(bool),
                typeof(MenuButton),
                new PropertyMetadata(false));

        /// <summary>Smaller padding and text, for chip-style buttons that sit inline with other content (presets, suggestions).</summary>
        public static readonly DependencyProperty IsCompactProperty =
            DependencyProperty.Register(
                "IsCompact",
                typeof(bool),
                typeof(MenuButton),
                new PropertyMetadata(false));

        /// <summary>Styling for actions that throw something away: a crimson fill (e.g. "Delete level").</summary>
        public static readonly DependencyProperty IsDestructiveProperty =
            DependencyProperty.Register(
                "IsDestructive",
                typeof(bool),
                typeof(MenuButton),
                new PropertyMetadata(false));

        /// <summary>
        /// A line icon shown instead of a label (leave <see cref="Label"/> unset, and set a ToolTip that says
        /// what the button does).
        /// </summary>
        public static readonly DependencyProperty IconProperty =
            DependencyProperty.Register(
                "Icon",
                typeof(Geometry),
                typeof(MenuButton),
                new PropertyMetadata(null));

        public Geometry Icon
        {
            get => (Geometry)GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        public bool IsDestructive
        {
            get => (bool)GetValue(IsDestructiveProperty);
            set => SetValue(IsDestructiveProperty, value);
        }

        public bool IsCompact
        {
            get { return (bool)GetValue(IsCompactProperty); }
            set { SetValue(IsCompactProperty, value); }
        }

        public ICommand Command
        {
            get { return (ICommand)GetValue(CommandProperty); }
            set { SetValue(CommandProperty, value); }
        }

        public object CommandParameter
        {
            get { return GetValue(CommandParameterProperty); }
            set { SetValue(CommandParameterProperty, value); }
        }

        public string Label
        {
            get { return (string)GetValue(LabelProperty); }
            set { SetValue(LabelProperty, value); }
        }

        public bool IsPrimary
        {
            get => (bool)GetValue(IsPrimaryProperty);
            set => SetValue(IsPrimaryProperty, value);
        }

        public bool IsActive
        {
            get => (bool)GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        public MenuButton()
        {
            InitializeComponent();
        }
    }
}
