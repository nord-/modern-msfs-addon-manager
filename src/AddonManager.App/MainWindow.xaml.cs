using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using AddonManager.App.Session;
using AddonManager.App.ViewModels;
using AddonManager.App.Views;
using AddonManager.Core.Cards;
using AddonManager.Infrastructure;
using Wpf.Ui.Controls;

namespace AddonManager.App;

/// <summary>The main window: the menu, the banner, the tabs, the card wall and the overlays. All state comes from the view models.</summary>
public partial class MainWindow : FluentWindow
{
    private readonly string placementFile;
    private readonly WindowPlacement? placement;

    /// <param name="placementFile">Where the window's place is kept; without one on a screen the window opens centered in its default size.</param>
    public MainWindow(MainViewModel main, FirstRunViewModel firstRun, SettingsViewModel settings, string webViewFolder, string placementFile, Action<string> openLink)
    {
        InitializeComponent();
        this.placementFile = placementFile;
        if (WindowPlacement.Load(placementFile) is { } saved && saved.IsOnScreen())
        {
            placement = saved;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }

        DataContext = main;
        FirstRun.DataContext = firstRun;
        Settings.DataContext = settings;
        WorldMap.DataFolder = webViewFolder;
        WorldMap.OpenLink = openLink;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (placement is null)
            return;
        placement.Apply(new WindowInteropHelper(this).Handle);
        if (placement.Maximized)
            WindowState = WindowState.Maximized;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        WindowPlacement.Of(new WindowInteropHelper(this).Handle)?.Save(placementFile);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>The open Yes/No question, if any.</summary>
    private ContentDialog? asking;

    /// <summary>Asks Yes or No in the app's own dialog over the window; Yes is the default button unless <paramref name="defaultNo"/>, and Esc answers No.</summary>
    public async Task<bool> ConfirmAsync(string caption, string text, bool defaultNo)
    {
        var dialog = new ContentDialog(DialogHost)
        {
            Title = caption,
            Content = text,
            PrimaryButtonText = "Yes",
            CloseButtonText = "No",
            DefaultButton = defaultNo ? ContentDialogButton.Close : ContentDialogButton.Primary,
        };
        asking = dialog;
        try
        {
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally
        {
            asking = null;
        }
    }

    /// <summary>
    /// ContentDialog handles no keys, so Esc would reach the window's Escape binding and close the card dialog behind the question.
    /// While a question is open, Esc answers No and goes no further, wherever the focus is.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && asking is { } dialog)
        {
            e.Handled = true;
            dialog.Hide(ContentDialogResult.None);
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    private MainViewModel Main => (MainViewModel)DataContext;

    private void OnMapSearchKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Up:
                Main.Map.MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.Down:
                Main.Map.MoveSelection(1);
                e.Handled = true;
                break;
            case Key.Enter:
                Main.Map.Choose(Main.Map.SelectedMatch);
                e.Handled = true;
                break;
            case Key.Escape:
                // Esc closes the list first; with the list closed it reaches the window's binding.
                e.Handled = Main.Map.CloseMatches();
                break;
        }
    }

    private void OnMapSearchLostFocus(object sender, KeyboardFocusChangedEventArgs e) => Main.Map.CloseMatches();

    // A scan hides the box; its list must not stay behind.
    private void OnMapSearchVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
            Main?.Map.CloseMatches();
    }

    private void OnMapMatchPress(object sender, MouseButtonEventArgs e)
    {
        // A press on the scroll bar is not on a row, and scrolls as usual.
        if (ItemsControl.ContainerFromElement((ItemsControl)sender, (DependencyObject)e.OriginalSource) is not ListBoxItem item)
            return;
        e.Handled = true;
        Main.Map.Choose(item.DataContext as AirportRing);
    }

    private void OnMapMatchSelected(object sender, SelectionChangedEventArgs e)
    {
        var list = (ListBox)sender;
        if (list.SelectedItem is { } selected)
            list.ScrollIntoView(selected);
    }

    // Files can be dropped anywhere in the window. The preview events come before the cards', the menu's, the text boxes' and the map's own handlers.
    protected override void OnPreviewDragOver(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = Main.Phase == SessionPhase.Ready && asking is null ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        base.OnPreviewDragOver(e);
    }

    protected override void OnPreviewDrop(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Handled = true;
            // After the drop has returned, so Explorer does not wait for the copying.
            if (Main.Phase == SessionPhase.Ready && asking is null && e.Data.GetData(DataFormats.FileDrop) is string[] files)
                Dispatcher.BeginInvoke(new Action(() => _ = Main.DropFilesAsync(files)));
        }

        base.OnPreviewDrop(e);
    }

    private readonly HoverDelay tabHover = new();

    // A card held over a tab header opens the tab; the header itself takes no drop.
    private void OnTabDragOver(object sender, DragEventArgs e)
    {
        if (DropHighlight.Dragged(e) is not null && ((ListBoxItem)sender).DataContext is TabViewModel tab && tabHover.Over(tab, Environment.TickCount64))
            Main.SelectedTab = tab;
        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    // A card dropped on a menu item: the item's Tag is its section, and the Border it holds draws the drop border.
    private void OnSectionDragOver(object sender, DragEventArgs e)
    {
        var item = (ListBoxItem)sender;
        if (item.Content is Border border)
            DropHighlight.Over(e, border, DropHighlight.Dragged(e) is { } dragged && item.Tag is MenuSection section && Main.CanDropOnSection(dragged, section));
    }

    private void OnSectionDragLeave(object sender, DragEventArgs e)
    {
        var item = (ListBoxItem)sender;
        if (item.Content is Border border)
            DropHighlight.Leave(e, item, border);
    }

    private void OnSectionDrop(object sender, DragEventArgs e)
    {
        var item = (ListBoxItem)sender;
        if (item.Content is Border border)
            DropHighlight.Clear(border);
        e.Handled = true;
        if (DropHighlight.Dragged(e) is { } dragged && item.Tag is MenuSection section)
            Dispatcher.BeginInvoke(new Action(() => _ = Main.DropOnSectionAsync(dragged, section)));
    }
}
