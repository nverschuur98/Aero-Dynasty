using System.Windows;
using System.Windows.Controls;

namespace AeroDynasty.WPF.Views.Shared
{
    public enum NoticeSeverity
    {
        /// <summary>A neutral heads-up (e.g. "Premium Economy unlocks when researched").</summary>
        Info,

        /// <summary>Something the player probably wants to reconsider (e.g. oversupplied route, price far above market).</summary>
        Warning,

        /// <summary>Something that is going wrong or blocks the action (e.g. a route that is losing money, a pair you already fly).</summary>
        Critical
    }

    /// <summary>
    /// A one-line (wrapping) message strip. Bind <see cref="Text"/> to the message, or to an empty
    /// string / null when there is nothing to say: the bar then collapses on its own.
    /// </summary>
    public partial class NoticeBar : UserControl
    {
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register(nameof(Text), typeof(string), typeof(NoticeBar), new PropertyMetadata(null, OnTextChanged));

        public static readonly DependencyProperty SeverityProperty =
            DependencyProperty.Register(nameof(Severity), typeof(NoticeSeverity), typeof(NoticeBar), new PropertyMetadata(NoticeSeverity.Info));

        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public NoticeSeverity Severity
        {
            get => (NoticeSeverity)GetValue(SeverityProperty);
            set => SetValue(SeverityProperty, value);
        }

        public NoticeBar()
        {
            InitializeComponent();
            Visibility = Visibility.Collapsed;
        }

        private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is NoticeBar bar)
                bar.Visibility = string.IsNullOrWhiteSpace(bar.Text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
