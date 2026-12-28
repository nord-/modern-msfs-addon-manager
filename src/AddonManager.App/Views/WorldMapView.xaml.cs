using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AddonManager.App.Map;
using AddonManager.App.ViewModels;
using AddonManager.Core.Flights;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AddonManager.App.Views;

/// <summary>Hosts the map page in WebView2 and passes messages; it starts the first time the page is shown.</summary>
public partial class WorldMapView : UserControl
{
    private bool started;
    private CoreWebView2? page;
    private bool ready;
    private string? pendingCenter;
    private WebView2CompositionControl? web;

    public WorldMapView()
    {
        InitializeComponent();
        IsVisibleChanged += async (_, _) =>
        {
            if (started || !IsVisible)
                return;
            started = true;
            try
            {
                await StartAsync();
            }
            catch (Exception)
            {
                // No WebView2 runtime, or one that does not start: the rest of the app works without the map.
                Fail();
            }
        };
    }

    /// <summary>Where WebView2 keeps its own data.</summary>
    public string DataFolder { get; set; } = "";

    /// <summary>Opens a link in the user's browser; it may throw.</summary>
    public Action<string> OpenLink { get; set; } = _ => { };

    private async Task StartAsync()
    {
        // Before the first await: the search works while the page is still loading.
        if (DataContext is MainViewModel main)
        {
            main.Map.PropertyChanged += OnMapChanged;
            main.PropertyChanged += OnMainChanged;
            main.Map.CenterRequested += code =>
            {
                pendingCenter = ready ? null : MapMessages.Center(code);
                Send(MapMessages.Center(code));
            };
        }

        // The composition control draws into WPF, so the dialog can lie on top of the map.
        var view = new WebView2CompositionControl { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x0C, 0x0C, 0x0C) };
        web = view;
        Root.Children.Add(view);
        var environment = await CoreWebView2Environment.CreateAsync(null, DataFolder);
        await view.EnsureCoreWebView2Async(environment);
        var core = view.CoreWebView2;

        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;

        // All source kinds, or the worker's request is not caught.
        core.AddWebResourceRequestedFilter(MapAssets.Filter, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, e) => e.Response = MapAssets.Find(e.Request.Uri) is { } found
            ? environment.CreateWebResourceResponse(found.Content, 200, "OK", $"Content-Type: {found.ContentType}")
            : environment.CreateWebResourceResponse(null, 404, "Not Found", "");

        core.NavigationStarting += (_, e) => e.Cancel = e.Uri != MapAssets.PageUrl;
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            Open(e.Uri);
        };
        core.WebMessageReceived += (_, e) => Receive(e.WebMessageAsJson);
        core.ProcessFailed += (_, e) =>
        {
            // Not from inside the control's own event.
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)
                Dispatcher.BeginInvoke(Fail);
        };
        page = core;
        core.Navigate(MapAssets.PageUrl);
    }

    private const string DownloadPage = "https://developer.microsoft.com/microsoft-edge/webview2/";

    // No reload and no counter: a restart of the app is the retry.
    private void Fail()
    {
        ready = false;
        page = null;
        if (web is not null)
        {
            Root.Children.Remove(web);
            web.Dispose();
            web = null;
        }

        Failure.Visibility = Visibility.Visible;
    }

    private void OnGetWebView2Click(object sender, RoutedEventArgs e) => Open(DownloadPage);

    private void Open(string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return;
        try
        {
            OpenLink(url);
        }
        catch (Exception)
        {
            // No browser to open it with; the map stays as it is.
        }
    }

    private void Receive(string json)
    {
        if (DataContext is not MainViewModel main || MapMessages.Parse(json) is not { } message)
            return;

        switch (message)
        {
            case { Type: "ready" }:
                ready = true;
                Send(MapMessages.Rings(main.Map.Rings));
                if (pendingCenter is not null)
                    Send(pendingCenter);
                pendingCenter = null;
                SendFlight(main, fit: true);
                break;
            case { Type: "failed" }:
                // Not from inside the control's own event.
                Dispatcher.BeginInvoke(Fail);
                break;
            case { Type: "click", Value: { } code }:
                main.Map.Click(code);
                break;
            case { Type: "key", Value: "F5" } when main.RescanCommand.CanExecute(null):
                main.RescanCommand.Execute(null);
                break;
            case { Type: "key", Value: "Escape" }:
                main.DiscardCardCommand.Execute(null);
                break;
        }
    }

    private void OnMapChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(WorldMapViewModel.Rings) || sender is not WorldMapViewModel map)
            return;
        Send(MapMessages.Rings(map.Rings));
        // The route ends at the rings, which may have come or gone.
        if (DataContext is MainViewModel { FlightPanel: not null } main)
            SendFlight(main, fit: false);
    }

    private void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.FlightPanel) && sender is MainViewModel main)
            SendFlight(main, fit: true);
    }

    private void SendFlight(MainViewModel main, bool fit)
        => Send(main.FlightPanel is { } panel ? MapMessages.Flight(FlightRoute.Of(panel.Flight, main.Map.Rings), fit) : MapMessages.NoFlight);

    // Before the page has said "ready" there is nobody to hear it; "ready" sends the newest rings and the last centre asked for.
    private void Send(string json)
    {
        if (ready)
            page?.PostWebMessageAsJson(json);
    }
}
