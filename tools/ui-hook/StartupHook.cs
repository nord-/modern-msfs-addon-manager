using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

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
            // "True" once the start-up scan is over, so a script need not guess how long it takes.
            case "ready":
                bool Is(object model, string name) => (bool)model.GetType().GetProperty(name)!.GetValue(model)!;
                return window.DataContext is { } main ? $"{!Is(main, "ShowScanning") && !Is(main, "IsScanning")}" : "False";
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
            // Files dropped on the first control of a type: "drop WebView2CompositionControl C:\Temp\readme.txt".
            case "drop":
                var drop = parts[1].Split(' ', 2);
                if (Find(window, drop[0]) is not { } on)
                    return $"error: no {drop[0]}";
                return $"effects={Raise(on, DragDrop.PreviewDragOverEvent, DragDrop.DragOverEvent, drop[1])} dropped={Raise(on, DragDrop.PreviewDropEvent, DragDrop.DropEvent, drop[1])}";
            // A card opens by mouse only, so the first card on the wall, or the first whose name holds the text, is opened through the view model.
            case "open-card":
                var cards = (System.Collections.IEnumerable)window.DataContext.GetType().GetProperty("Cards")!.GetValue(window.DataContext)!;
                if (cards.Cast<object>().FirstOrDefault(c => parts.Length < 2 || c.ToString()!.Contains(parts[1], StringComparison.OrdinalIgnoreCase)) is not { } card)
                    return "error: no card on the page";
                var open = (ICommand)window.DataContext.GetType().GetProperty("OpenCardCommand")!.GetValue(window.DataContext)!;
                open.Execute(card);
                break;
            // A SimBrief answer from a file, so a run never calls SimBrief.
            case "flight":
                var parse = Assembly.Load("AddonManager.Infrastructure").GetType("AddonManager.Infrastructure.SimBriefAnswer")!.GetMethod("Parse")!;
                if (parse.Invoke(null, [File.ReadAllText(parts[1])]) is not { } flight)
                    return "error: not a flight";
                window.DataContext.GetType().GetMethod("ShowFlight")!.Invoke(window.DataContext, [flight]);
                break;
            // How many elements of a type are loaded, hidden ones too: "count CardView".
            case "count":
                return $"{All(window, parts[1]).Count()}";
            // Scrolls the first ScrollViewer inside a control, or only says where it is: "scroll CardWall 5000".
            case "scroll":
                var scroll = parts[1].Split(' ', 2);
                if (Find(window, scroll[0]) is not { } within || All(within, nameof(ScrollViewer)).FirstOrDefault() is not ScrollViewer viewer)
                    return $"error: no ScrollViewer in {scroll[0]}";
                if (scroll.Length > 1)
                {
                    viewer.ScrollToVerticalOffset(double.Parse(scroll[1], CultureInfo.InvariantCulture));
                    viewer.UpdateLayout();
                }
                return $"offset={viewer.VerticalOffset.ToString(CultureInfo.InvariantCulture)} of {viewer.ScrollableHeight.ToString(CultureInfo.InvariantCulture)}";
            // The window as WPF draws it, also when the screen is locked and PrintWindow gives white. No WebView2.
            case "render":
                var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(window);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
                using (var file = File.Create(parts[1]))
                    png.Save(file);
                break;
            default:
                return $"error: unknown command '{command}'";
        }
        return State(window);
    }

    // As WPF does for a real drag: the preview event, then the bubbling one, which carries on as handled.
    private static DragDropEffects Raise(UIElement target, RoutedEvent preview, RoutedEvent bubble, string file)
    {
        var e = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [new DataObject(DataFormats.FileDrop, new[] { file }), DragDropKeyStates.None, DragDropEffects.All, target, new Point()], null)!;
        e.RoutedEvent = preview;
        target.RaiseEvent(e);
        var handled = e.Handled;
        e.RoutedEvent = bubble;
        e.Handled = handled;
        target.RaiseEvent(e);
        return e.Effects;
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

    private static IEnumerable<FrameworkElement> All(DependencyObject root, string type)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement element && element.GetType().Name == type)
                yield return element;
            foreach (var found in All(child, type))
                yield return found;
        }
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
