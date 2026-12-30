using System.Windows;
using System.Windows.Controls;
using AddonManager.App.ViewModels;

namespace AddonManager.App.Views;

/// <summary>The read-only dialog panel of an airport without a card or of a built-in aircraft; bound to an <c>AirportDialogViewModel</c>.</summary>
public partial class AirportDialog : UserControl
{
    public AirportDialog()
    {
        InitializeComponent();
        DialogFocus.Hold(this);
        // As in the card dialog: a click inside the panel must not reach the overlay, which closes it.
        MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            Focus();
        };
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this)?.DataContext is MainViewModel main)
            main.CloseCardCommand.Execute(null);
    }
}
