using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace AeroDynasty.WPF.Views.Page
{
    /// <summary>
    /// Interaction logic for LoadingOverlay.xaml
    /// </summary>
    public partial class LoadingOverlay : UserControl
    {
        // Visible property
        public static readonly DependencyProperty VisibleProperty =
            DependencyProperty.Register(
                nameof(Visible),
                typeof(bool),
                typeof(LoadingOverlay),
                new PropertyMetadata(false, OnVisibleChanged));

        public bool Visible
        {
            get => (bool)GetValue(VisibleProperty);
            set => SetValue(VisibleProperty, value);
        }

        // Message property
        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(
                nameof(Message),
                typeof(string),
                typeof(LoadingOverlay),
                new PropertyMetadata("Please wait..."));

        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        private static void OnVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is LoadingOverlay overlay)
            {
                bool visible = (bool)e.NewValue;
                overlay.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

                // Only spin while actually shown, so the animation isn't ticking uselessly in the background.
                if (overlay.FindResource("SpinStoryboard") is Storyboard storyboard)
                {
                    if (visible)
                        storyboard.Begin(overlay, true);
                    else
                        storyboard.Stop(overlay);
                }
            }
        }

        public LoadingOverlay()
        {
            InitializeComponent();

            // Initialize Visibility based on the initial Visible property value
            Visibility = Visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
