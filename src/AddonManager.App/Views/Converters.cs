using System.Globalization;
using System.Windows;
using System.Windows.Data;
using AddonManager.Core.Cards;
using Wpf.Ui.Controls;

namespace AddonManager.App.Views;

/// <summary>The placeholder symbol of a card's tab.</summary>
public sealed class TabSymbolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        CardTab.Airports => SymbolRegular.AirplaneTakeOff24,
        CardTab.Landscapes => SymbolRegular.Image24,
        CardTab.Assets => SymbolRegular.Box24,
        CardTab.Aircraft => SymbolRegular.Airplane24,
        CardTab.Instruments => SymbolRegular.Gauge24,
        _ => SymbolRegular.Apps24,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible when the value is a non-empty string or a non-null object; with parameter <c>Invert</c> the other way round.</summary>
public sealed class PresentToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var present = value is string s ? s.Length > 0 : value is not null;
        if (parameter is "Invert")
            present = !present;
        return present ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
