using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AddonManager.App.ViewModels;

namespace AddonManager.App.Views;

/// <summary>The card dialog's Tags column (#50). Inherits the <c>CardDialogViewModel</c>.</summary>
public partial class CardDialogTags : UserControl
{
    public CardDialogTags() => InitializeComponent();

    private CardDialogViewModel? Dialog => DataContext as CardDialogViewModel;

    private void OnTagPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Dialog is not { } dialog)
            return;
        switch (e.Key)
        {
            case Key.Up:
                dialog.MoveTagSelection(-1);
                e.Handled = true;
                break;
            case Key.Down:
                dialog.MoveTagSelection(1);
                e.Handled = true;
                break;
            case Key.Enter:
                // Execute does not check CanExecute.
                if (dialog.AddTagCommand.CanExecute(null))
                    dialog.AddTagCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape:
                // Esc closes the list first; with the list closed it reaches the window and closes the dialog.
                e.Handled = dialog.CloseTagSuggestions();
                break;
        }
    }

    private void OnTagLostFocus(object sender, KeyboardFocusChangedEventArgs e) => Dialog?.HideTagSuggestions();

    private void OnTagSuggestionPress(object sender, MouseButtonEventArgs e)
    {
        if (Dialog is not { } dialog || ItemsControl.ContainerFromElement((ItemsControl)sender, (DependencyObject)e.OriginalSource) is not ListBoxItem item)
            return;
        e.Handled = true;
        if (dialog.PickTagCommand.CanExecute(item.DataContext))
            dialog.PickTagCommand.Execute(item.DataContext);
    }
}
