# Modern MSFS Addon Manager

An addon manager for Microsoft Flight Simulator 2020. It turns add-ons on and off by linking them into the Community folder, so your files stay where you keep them, and shows them as cards and on a World Map.

## Download

Take `ModernMsfsAddonManager.exe` from the [latest release](https://github.com/nord-/modern-msfs-addon-manager/releases/latest) and run it from any folder; there is no installer. It needs Windows x64 and the [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0), and Windows links you there when the runtime is missing. The exe is not signed, so Windows may stop the first start with "Windows protected your PC"; **More info → Run anyway** starts it.

## Getting started

On first start, pick the folders that hold your add-ons (your Libraries). Folders that Community already links into, for example from another addon manager, are suggested. You can add and remove Libraries later under Settings. It shows the cards from the last scan at once and looks for changes behind them; while it runs it follows changes in your Libraries and the GSX folder by itself, and F5 or the refresh button reads everything again. While MSFS runs, nothing in Community or the GSX folder is changed.

## Features

- **Cards** under Scenery, Aircraft and Other, grouped per airport and per aircraft, each with a switch. Turning an add-on on creates a directory junction in Community; turning it off removes the link, never your files. Scenery and Aircraft have tabs: airports or landscapes and the rest, aircraft or instruments and the rest.
- **Built-in** aircraft and airports, Marketplace purchases included, have cards too: give them your own name, image and tags. The airports are hidden until you turn on "Show built-in".
- **Organise** them: rename, set an image or ICAO codes, merge, split and drag to another section. Where you have several copies of a Package, you choose which one is used.
- **Find** them: search by code, name, creator or tag, and press Enter to keep a search term as a filter. Turn everything shown on or off at once. Tags come from your folder names and can be edited.
- **World Map** of the airports with scenery or a GSX profile: built in or add-on, on or off, with search by code and name.
- **SimBrief**: your latest flight on the World Map, with what you have for both airports and the aircraft, one button that turns on what is off and one that starts MSFS.
- **GSX Pro**: each airport card shows whether it has a profile, a switch per profile turns it off (renamed to `.off`) and on again, and profiles or a .zip dropped on the window are added. A profile with the same file name is overwritten. All of this can be turned off under Settings.
- **Search flightsim.to** for scenery your flight lacks and for GSX profiles.

The map is drawn with [MapLibre GL JS](https://github.com/maplibre/maplibre-gl-js) (BSD-3-Clause) on map data from [OpenFreeMap](https://openfreemap.org), © [OpenMapTiles](https://www.openmaptiles.org/), data from [OpenStreetMap](https://www.openstreetmap.org/copyright).

MSFS 2024 is not supported yet.

## Development

It needs the .NET 11 SDK. Run the app with `dotnet run --project src/AddonManager.App`. Add `-- --data-dir <folder>` to keep the database in another folder (`<folder>\userdata.db`) instead of `%LOCALAPPDATA%\ModernMsfsAddonManager`, so a development run never touches your real file.

### Command-line tool

`src/AddonManager.Cli` is a developer tool for checking the engine against a real installation: `status`, `scan`, `cards` and `export-content`. Each command uses the Packages root you picked in the app when one is stored. `cards` follows Community in memory, so it gives the same card states as the app, and it saves no user data.

The behaviour is specified in [docs/design/rework.md](docs/design/rework.md), and [ANALYS.md](ANALYS.md) (Swedish) holds the background and decisions.

## License

[MIT](LICENSE)
