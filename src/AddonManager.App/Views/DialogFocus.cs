using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace AddonManager.App.Views;

/// <summary>Gives a dialog panel the keyboard while it shows: focus moves in, Tab stays in, and focus goes back on close.</summary>
internal static class DialogFocus
{
    public static void Hold(FrameworkElement dialog)
    {
        KeyboardNavigation.SetTabNavigation(dialog, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(dialog, KeyboardNavigationMode.Cycle);
        IInputElement? before = null;
        dialog.IsVisibleChanged += (_, _) =>
        {
            if (dialog.IsVisible)
            {
                // WPF reports no keyboard focus while a WebView2 holds it; the logical focus still names it.
                before = Keyboard.FocusedElement ?? FocusManager.GetFocusedElement(Window.GetWindow(dialog));
                // Only after layout: earlier, a WebView2 that holds the focus keeps it.
                // On the first control, not the panel: Shift+Tab from the panel itself leaves it.
                dialog.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => dialog.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)));
            }
            else
            {
                var back = before;
                before = null;
                if (back is not null)
                    dialog.Dispatcher.BeginInvoke(() => Keyboard.Focus(back));
            }
        };
    }
}
