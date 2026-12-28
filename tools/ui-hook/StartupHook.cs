using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

// The runtime requires this name, outside any namespace (DOTNET_STARTUP_HOOKS).
internal class StartupHook
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    public static void Initialize()
    {
        var folder = Environment.GetEnvironmentVariable("UI_HOOK_DIR");
        if (folder is null)
            return;
        new Thread(() => Serve(folder)) { IsBackground = true }.Start();
    }

    private static void Serve(string folder)
    {
        var request = Path.Combine(folder, "command.txt");
        var answer = Path.Combine(folder, "answer.txt");
        while (true)
        {
            Thread.Sleep(100);
            if (!File.Exists(request))
                continue;
            string result;
            try
            {
                var command = File.ReadAllText(request).Trim();
                File.Delete(request);
                result = OnUiThread(command);
            }
            catch (Exception e)
            {
                result = $"error: {e.Message}";
            }
            File.WriteAllText(answer + ".tmp", result);
            File.Move(answer + ".tmp", answer, overwrite: true);
        }
    }

    // A method of its own, so WPF is loaded only when a command arrives, not inside the hook.
    private static string OnUiThread(string command) =>
        Application.Current is { } app ? app.Dispatcher.Invoke(() => Run(command)) : "error: no application yet";

    private static string Run(string command)
    {
        if (Application.Current.MainWindow is not { } window)
            return "error: no window yet";
        var parts = command.Split(' ', 2);
        var focused = Keyboard.FocusedElement as UIElement;
        switch (parts[0])
        {
            case "state":
                break;
            case "focus":
                if (Find(window, parts[1]) is not { } target)
                    return $"error: no {parts[1]}";
                Keyboard.Focus(target);
                break;
            case "tab":
                focused?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                break;
            case "shifttab":
                focused?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
                break;
            case "key":
                InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Enum.Parse<Key>(parts[1]))
                {
                    RoutedEvent = Keyboard.KeyDownEvent,
                });
                break;
            // A card opens by mouse only, so the first card on the wall is opened through the view model.
            case "open-card":
                if (Find(window, "CardView") is not FrameworkElement card)
                    return "error: no card on the page";
                var open = (ICommand)window.DataContext.GetType().GetProperty("OpenCardCommand")!.GetValue(window.DataContext)!;
                open.Execute(card.DataContext);
                break;
            default:
                return $"error: unknown command '{command}'";
        }
        return State(window);
    }

    // WPF reports no keyboard focus while a WebView2 holds it; "logical" still names the control then.
    private static string State(Window window)
    {
        var focused = Keyboard.FocusedElement as FrameworkElement;
        var dialog = "";
        for (DependencyObject? e = focused; e is Visual; e = VisualTreeHelper.GetParent(e))
            if (e.GetType().Name.EndsWith("Dialog", StringComparison.Ordinal))
                dialog = e.GetType().Name;
        return $"focused={focused?.GetType().Name ?? "null"} name='{focused?.Name}' dialog='{dialog}' " +
               $"logical={FocusManager.GetFocusedElement(window)?.GetType().Name ?? "null"} " +
               $"win32OnWindow={GetFocus() == new WindowInteropHelper(window).Handle}";
    }

    private static FrameworkElement? Find(DependencyObject root, string type)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement { IsVisible: true } element && element.GetType().Name == type)
                return element;
            if (Find(child, type) is { } found)
                return found;
        }
        return null;
    }
}
