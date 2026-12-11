using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace HandDeck.App.Services;

/// <summary>Zamienia kolor "#RRGGBB" na pędzel (niepoprawny kolor → szary).</summary>
public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        try
        {
            if (value is string s && s.Length == 7 && s[0] == '#') return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
        }
        catch (FormatException) { }
        return Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Zamienia nazwę ikony na etykietę w bieżącym języku ("icon.klucz").</summary>
public sealed class IconKeyToLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string key ? Localization.Loc.Instance["icon." + key] : "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Odwrócona widoczność: true → Collapsed.</summary>
public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Widoczne, gdy pierwsza wartość jest true, a druga false (np. akcja groźna bez włączonego potwierdzenia).</summary>
public sealed class AndNotToVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [true, false] ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}