using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AeroDynasty.WPF.Views.Page
{
    /// <summary>
    /// Interaction logic for ModalHost.xaml
    /// </summary>
    public partial class ModalHost : UserControl
    {
        public static readonly DependencyProperty VisibleProperty =
            DependencyProperty.Register(
                nameof(Visible),
                typeof(bool),
                typeof(ModalHost),
                new PropertyMetadata(false, OnVisibleChanged));

        public bool Visible
        {
            get => (bool)GetValue(VisibleProperty);
            set => SetValue(VisibleProperty, value);
        }

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(
                nameof(Title),
                typeof(string),
                typeof(ModalHost),
                new PropertyMetadata(null));

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        // Hides ContentControl.Content on purpose: that one holds this control's own XAML (the frame),
        // this one holds what the caller puts inside it.
        public static new readonly DependencyProperty ContentProperty =
            DependencyProperty.Register(
                nameof(Content),
                typeof(object),
                typeof(ModalHost),
                new PropertyMetadata(null));

        public new object Content
        {
            get => GetValue(ContentProperty);
            set => SetValue(ContentProperty, value);
        }

        /// <summary>Wide card (for content like the route planner) instead of the small default dialog.</summary>
        public static readonly DependencyProperty IsLargeProperty =
            DependencyProperty.Register(
                nameof(IsLarge),
                typeof(bool),
                typeof(ModalHost),
                new PropertyMetadata(false));

        public bool IsLarge
        {
            get => (bool)GetValue(IsLargeProperty);
            set => SetValue(IsLargeProperty, value);
        }

        public static readonly DependencyProperty CloseCommandProperty =
            DependencyProperty.Register(
                nameof(CloseCommand),
                typeof(ICommand),
                typeof(ModalHost),
                new PropertyMetadata(null));

        public ICommand CloseCommand
        {
            get => (ICommand)GetValue(CloseCommandProperty);
            set => SetValue(CloseCommandProperty, value);
        }

        private static void OnVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ModalHost host)
                host.Visibility = (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public ModalHost()
        {
            InitializeComponent();

            Visibility = Visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Backdrop_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            RaiseClose();
        }

        private void Card_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // Stop the click from bubbling to the backdrop, which would otherwise close the modal on
            // every click inside the card itself.
            e.Handled = true;
        }

        private void CloseButton_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true;
            RaiseClose();
        }

        private void RaiseClose()
        {
            if (CloseCommand != null && CloseCommand.CanExecute(null))
                CloseCommand.Execute(null);
        }
    }
}
