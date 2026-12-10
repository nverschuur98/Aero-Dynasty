using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AeroDynasty.WPF.Views.Behaviors
{
    /// <summary>
    /// The app's standard tooltip content: a bold "headline" row over a dimmer, wrapping "detail" row.
    /// The chrome (background / border / padding / corner radius) comes from the app-wide implicit
    /// ToolTip style in Style.xaml, not from here - this only supplies that specific content layout.
    ///
    /// Two entry points, identical output, so nothing re-implements the layout:
    ///  - code:  <c>element.ToolTip = AppTooltip.Build(headline, detail);</c>  (see MapView)
    ///  - XAML / DataTemplates:  <c>Behaviors:AppTooltip.Headline="..." Behaviors:AppTooltip.Detail="..."</c>
    ///    on any <see cref="FrameworkElement"/> (both bindable).
    /// </summary>
    public static class AppTooltip
    {
        public static ToolTip Build(string headline, string detail)
        {
            var panel = new StackPanel();

            panel.Children.Add(new TextBlock
            {
                Text = headline,
                Foreground = (Brush)Application.Current.Resources["LightAccentBrush"],
                FontFamily = new FontFamily("Montserrat"),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12
            });

            panel.Children.Add(new TextBlock
            {
                Text = detail,
                Foreground = (Brush)Application.Current.Resources["LightAccentBrush"],
                FontFamily = new FontFamily("Montserrat"),
                FontSize = 11,
                Opacity = 0.8,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 300
            });

            return new ToolTip { Content = panel };
        }

        // --- Declarative use (attached properties) --------------------------------------

        public static readonly DependencyProperty HeadlineProperty = DependencyProperty.RegisterAttached(
            "Headline", typeof(string), typeof(AppTooltip), new PropertyMetadata(null, OnContentChanged));

        public static readonly DependencyProperty DetailProperty = DependencyProperty.RegisterAttached(
            "Detail", typeof(string), typeof(AppTooltip), new PropertyMetadata(null, OnContentChanged));

        public static void SetHeadline(DependencyObject element, string value) => element.SetValue(HeadlineProperty, value);
        public static string GetHeadline(DependencyObject element) => (string)element.GetValue(HeadlineProperty);

        public static void SetDetail(DependencyObject element, string value) => element.SetValue(DetailProperty, value);
        public static string GetDetail(DependencyObject element) => (string)element.GetValue(DetailProperty);

        private static void OnContentChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
        {
            if (!(element is FrameworkElement frameworkElement))
                return;

            string headline = GetHeadline(frameworkElement);
            string detail = GetDetail(frameworkElement);

            frameworkElement.ToolTip = (headline == null && detail == null)
                ? null
                : Build(headline ?? string.Empty, detail ?? string.Empty);
        }
    }
}
