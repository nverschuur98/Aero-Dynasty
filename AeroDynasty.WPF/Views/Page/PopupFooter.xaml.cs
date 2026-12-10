using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AeroDynasty.WPF.Views.Page
{
    /// <summary>
    /// The footer of a popup: a free-form <see cref="Summary"/> on the left and the popup's actions on the
    /// right - a primary one (coral, e.g. "Apply prices") and an optional secondary one (e.g. "Close").
    /// The secondary button hides itself when no <see cref="SecondaryCommand"/> is bound.
    /// </summary>
    public partial class PopupFooter : UserControl
    {
        public static readonly DependencyProperty SummaryProperty =
            DependencyProperty.Register(nameof(Summary), typeof(object), typeof(PopupFooter), new PropertyMetadata(null));

        public static readonly DependencyProperty PrimaryLabelProperty =
            DependencyProperty.Register(nameof(PrimaryLabel), typeof(string), typeof(PopupFooter), new PropertyMetadata(null));

        public static readonly DependencyProperty PrimaryCommandProperty =
            DependencyProperty.Register(nameof(PrimaryCommand), typeof(ICommand), typeof(PopupFooter), new PropertyMetadata(null));

        /// <summary>Whether the primary button can be pressed. Driven by this flag, not ICommand.CanExecute (see known bug #9).</summary>
        public static readonly DependencyProperty IsPrimaryEnabledProperty =
            DependencyProperty.Register(nameof(IsPrimaryEnabled), typeof(bool), typeof(PopupFooter), new PropertyMetadata(true));

        public static readonly DependencyProperty SecondaryLabelProperty =
            DependencyProperty.Register(nameof(SecondaryLabel), typeof(string), typeof(PopupFooter), new PropertyMetadata(null));

        public static readonly DependencyProperty SecondaryCommandProperty =
            DependencyProperty.Register(nameof(SecondaryCommand), typeof(ICommand), typeof(PopupFooter),
                new PropertyMetadata(null, OnSecondaryCommandChanged));

        public object Summary
        {
            get => GetValue(SummaryProperty);
            set => SetValue(SummaryProperty, value);
        }

        public string PrimaryLabel
        {
            get => (string)GetValue(PrimaryLabelProperty);
            set => SetValue(PrimaryLabelProperty, value);
        }

        public ICommand PrimaryCommand
        {
            get => (ICommand)GetValue(PrimaryCommandProperty);
            set => SetValue(PrimaryCommandProperty, value);
        }

        public bool IsPrimaryEnabled
        {
            get => (bool)GetValue(IsPrimaryEnabledProperty);
            set => SetValue(IsPrimaryEnabledProperty, value);
        }

        public string SecondaryLabel
        {
            get => (string)GetValue(SecondaryLabelProperty);
            set => SetValue(SecondaryLabelProperty, value);
        }

        public ICommand SecondaryCommand
        {
            get => (ICommand)GetValue(SecondaryCommandProperty);
            set => SetValue(SecondaryCommandProperty, value);
        }

        public PopupFooter()
        {
            InitializeComponent();
            SecondaryButton.Visibility = Visibility.Collapsed;
        }

        private static void OnSecondaryCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PopupFooter footer)
                footer.SecondaryButton.Visibility = e.NewValue == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
