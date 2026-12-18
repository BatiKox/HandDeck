using System.Windows;
using System.Windows.Controls;

namespace HandDeck.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void ShowNetwork(object sender, RoutedEventArgs e)
    {
        Search.Clear();
        ((Expander)sender).Dispatcher.InvokeAsync(() => ((Expander)sender).BringIntoView());
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        var query = Search.Text.Trim();
        var found = false;
        foreach (var card in Sections.Children.OfType<Border>())
        {
            var match = query.Length == 0 || Matches(card, query);
            card.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            found |= match;
        }
        Empty.Visibility = found ? Visibility.Collapsed : Visibility.Visible;
    }

    private static bool Matches(DependencyObject node, string query)
    {
        string? text = node switch
        {
            TextBlock t => t.Text,
            HeaderedContentControl h => h.Header as string,
            ContentControl c => c.Content as string,
            _ => null
        };
        return text?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true ||
            LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>().Any(child => Matches(child, query));
    }
}
