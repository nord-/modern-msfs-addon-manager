using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using AddonManager.App.ViewModels;

namespace AddonManager.App.Views;

/// <summary>
/// The GSX section (spec 6) of the card dialog and of the airport dialog, which has no profiles and so no switch. Inherits the dialog's view
/// model.
/// </summary>
public partial class CardDialogGsx : UserControl
{
    public CardDialogGsx() => InitializeComponent();

    // Not a command binding: a switch builds new rows, and keyboard focus has to move to the new switch of the same profile.
    private async void OnProfileSwitchClick(object sender, RoutedEventArgs e)
    {
        var pressed = (ToggleButton)sender;
        if (DataContext is not CardDialogViewModel dialog || pressed.DataContext is not GsxProfileRow row || dialog.ToggleProfileCommand.IsRunning)
            return;

        var focused = pressed.IsKeyboardFocused;
        await dialog.ToggleProfileCommand.ExecuteAsync(row);
        // After the board events still queued, which build the rows once more.
        if (focused)
            await Dispatcher.InvokeAsync(() => Switch(Rows, row.Name)?.Focus(), DispatcherPriority.ContextIdle);
    }

    private static ToggleButton? Switch(DependencyObject parent, string name)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is ToggleButton { DataContext: GsxProfileRow row } toggle && row.Name == name)
                return toggle;
            if (Switch(child, name) is { } found)
                return found;
        }

        return null;
    }
}
