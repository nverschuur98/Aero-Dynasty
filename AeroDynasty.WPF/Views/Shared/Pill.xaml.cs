using System.Windows;
using System.Windows.Controls;

namespace AeroDynasty.WPF.Views.Shared
{
    /// <summary>
    /// A small status tag ("No round trips yet", "Large", "Losing money"). Same three severities as
    /// <see cref="NoticeBar"/>, for a label that sits inside a row or card rather than a message strip.
    /// </summary>
    public partial class Pill : UserControl
    {
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register(nameof(Text), typeof(string), typeof(Pill), new PropertyMetadata(null));

        public static readonly DependencyProperty SeverityProperty =
            DependencyProperty.Register(nameof(Severity), typeof(NoticeSeverity), typeof(Pill), new PropertyMetadata(NoticeSeverity.Info));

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

        public Pill()
        {
            InitializeComponent();
        }
    }
}
