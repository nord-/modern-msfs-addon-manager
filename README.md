# Modern MSFS Addon Manager

A modern addon manager for Microsoft Flight Simulator 2020, built with .NET.

> **Status:** in development. The link engine, the content scan and the card wall are done, as a headless engine with a command-line tool. The app turns cards on and off and removes Packages that are gone; changes made in Community outside the app are adopted silently, and nothing changes while MSFS runs. The app scans your Libraries at startup, on F5 and after you add or remove a Library, and shows "Scanning…" until the scan is complete; nothing watches your folders in the background. Every card has a switch, and the app has a new look after BOB Dispatcher. Cards can be searched, renamed, given an image and ICAO codes, split and merged, and dragged to another section; Scenery is split into Airports and Landscapes / Other. The card dialog shows each Package, lets you choose between copies of the same Package, shows the GSX profiles of an Airport, and has a button that reads that card again. Cards have tags, taken from your folder names and editable, and the search finds them. Drop a GSX profile, as files or a .zip, anywhere on the window to add it to GSX; a profile with the same file name is overwritten. Settings adds and removes Libraries, one list for all kinds of add-ons, and can turn everything about GSX off. The app is being reworked (issue #35) to make it smaller and simpler; the design is in the [rework spec](docs/design/rework.md), which replaces the [MVP spec](docs/superpowers/specs/2026-10-25-mvp-design.md), and [ANALYS.md](ANALYS.md) (Swedish) holds the analysis and decisions.

## Download

Take `ModernMsfsAddonManager.exe` from the [latest release](https://github.com/nord-/modern-msfs-addon-manager/releases/latest) and run it from any folder; there is no installer. It needs Windows x64 and the [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0), and Windows links you there when the runtime is missing. The exe is not signed, so Windows may stop the first start with "Windows protected your PC"; **More info → Run anyway** starts it.

A merge to `master` makes a release when its commits call for one: `feat!` or `BREAKING CHANGE` raises the major version (the minor before 1.0), `feat` the minor, `fix`, `perf` and a revert the patch.

## Running the app

Run it with `dotnet run --project src/AddonManager.App`. On first start the app asks for the folders that hold your add-ons. Add `-- --data-dir <folder>` to keep the database in another folder (`<folder>\userdata.db`) instead of `%LOCALAPPDATA%\ModernMsfsAddonManager`, so a development run never touches your real file.

## Command-line tool

`src/AddonManager.Cli` is a developer tool for checking the engine against a real installation: `status`, `scan`, `cards` and `export-content`. Each command uses the Packages root you picked in the app when one is stored. `cards` follows Community in memory, so it gives the same card states as the app, and it saves no user data.

## Goals

- Toggle addons on and off by linking packages into the Community folder (directory junctions). Your files stay where you put them.
- Addons shown as cards under Scenery, Aircraft and Other, grouped per airport and per aircraft, which you can merge, move and rename. Search terms can be kept as filters, and everything shown turned on or off at once.
- World Map of the airports with scenery or a GSX profile: built in or add-on, on or off, with search by code and name. It is drawn with [MapLibre GL JS](https://github.com/maplibre/maplibre-gl-js) (BSD-3-Clause) on map data from [OpenFreeMap](https://openfreemap.org), © [OpenMapTiles](https://www.openmaptiles.org/), data from [OpenStreetMap](https://www.openstreetmap.org/copyright).
- Your latest SimBrief flight on the World Map: whether both airports have scenery and a GSX profile and whether you have the aircraft, and one button that turns on what is off and one that starts MSFS.
- A GSX pill on each airport card (installed, missing or two profiles), with a search link for GSX profiles, and a switch per profile that turns it off (renamed to `.off`) and on again.
- Find scenery for airports you don't have yet (links to flightsim.to and other stores).
- A clean, modern user interface.

## Scope

- MSFS 2020: required.
- MSFS 2024: planned, not part of the first version.

## License

[MIT](LICENSE)
