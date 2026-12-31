# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project status

Plans 1 (link engine), 2 (content scan), 3 (the card wall) and 3b (card model) are done; their sim-machine runs were the handover issues #15 and #17. Plan 4 (GSX, plan on PR #19) is implemented and its scenario tests run on the re-exported fixture. Plans 5a (the WPF app shell), 5b (a switch per card, Remove, every change refused while MSFS runs), 5c (card editing), 5d (Settings: add and remove Libraries per menu section; issue #24) and 5e (the new look after BOB Dispatcher; issues #25 and #30) are implemented, 5d and 5e with their manual checks pending. The #35 rework replaces plan 5f (issue #29 is closed by it): five plans, in order, 1) remove every rule that got a no, 2) Community, simpler, 3) Libraries, 4) cards, wall and dialog, 5) storage. Rework plan 1 is done (PR #37, checked on the sim machine): the app scans only at startup, on F5 and after a Library change and shows "Scanning…" until the scan completes (#34), with no watcher and no quiet period; Pending, the Not shown list, External and Fixed cards, the card and banner warnings, folder tags, Replaces built-in, the asset pack test, the content settings, shipped and disabled GSX profiles, the traffic light, the summary line, the dialog's info part, Remove's question and the link coverage are gone. Rework plan 2 is done (#39, Community, simpler; PR #43, checked on the sim machine). Rework plan 3 is done (#40, Libraries; PR #46, checked on the sim machine): one Library list without menu sections, Remove rebuilds the wall without a scan, Add and Remove are refused while MSFS runs, and first run and Settings show "Linked from other folders". Rework plan 4 is done (#41, cards, wall and dialog; PR #52, checked on the sim machine); a build from before it cannot read a `userdata.db` saved after. Rework plan 5 is done (#42, storage), so the rework (#35) is closed: `userdata.db` has one version (`PRAGMA user_version`), a file from before the rework is renamed to `userdata.db.before-rework-<time>` and replaced, nothing is checked or repaired, a damaged file can be deleted from the error page, and one instance runs per signed-in user. World Map is implemented (#51, spec [`docs/superpowers/specs/2026-12-26-world-map-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/312094e07102723007424a26e1ebc398e5be3c56/docs/superpowers/specs/2026-12-26-world-map-design.md)), its manual check on the sim machine pending. Five small issues are implemented, their manual check pending: .NET 11 (#54), "Show GSX profiles" in Settings (#36), Refresh of one card (#47), GSX profiles dropped on the window as files or a .zip (#49), and tags (#50); `userdata.db` is version 3 since then, and an older build cannot open it. A switch per GSX profile (#53; it renames `.ini` to `.off` and back) is implemented, its manual check pending; it and the drop (#49) are the only things that write in the GSX folder. Window place, saved filters per section, Enable all/Disable all, Start MSFS and removing tags in Settings (#65–#69) are implemented, their manual check pending. The SimBrief flight on the World Map (#45, spec [`docs/superpowers/specs/2026-12-28-simbrief-flight-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/2977cf7e2a4c6034c102b4163c1ac795e55077b5/docs/superpowers/specs/2026-12-28-simbrief-flight-design.md)) is implemented, its manual check pending. Starting from the cache, following changes in the Libraries and the GSX folder, a refresh button and cards created only when in view (#80, spec [`docs/superpowers/specs/2026-12-31-start-faster-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/703c22829096530b84827e4105eddc3c517957d5/docs/superpowers/specs/2026-12-31-start-faster-design.md)) are implemented, their manual check pending; this replaces what rework plan 1 says above about when the app scans and about no watcher. A card per built-in aircraft (#71) and the path in the dialog as a link to the folder (#72) are implemented. Liveries, added files and mods are on their aircraft's card, and a card can be dropped on a built-in aircraft's card (#74), its manual check pending. Aircraft has the tabs "Aircraft" and "Instruments / Other" (#78). The name, image and tags of a built-in aircraft's card can be changed, and built-in airports have cards too, shown with the switch "Show built-in" on the Airports tab, off by default (#76). Spec: `docs/design/rework.md`, which replaces the MVP spec (`2026-10-25-mvp-design.md`) and the plan specs before it as the source of truth; its Appendix A gives every rule of #35 its outcome. `ANALYS.md` (Swedish) is the source of truth for background, decisions and open questions; read it before proposing designs. When a decision is made, record it there (with date).

## Commands

- Build: `dotnet build ModernMsfsAddonManager.slnx`
- Test all: `dotnet test ModernMsfsAddonManager.slnx`
- Test subset: `dotnet test ModernMsfsAddonManager.slnx --filter FullyQualifiedName~<Name>`
- Run the app: `dotnet run --project src/AddonManager.App [-- --data-dir <folder>]`; `--data-dir` uses `<folder>\userdata.db` instead of `%LOCALAPPDATA%\ModernMsfsAddonManager\userdata.db`, so a development run never touches the real file.
- Status against the real machine (it never creates `userdata.db` and never writes user rows: a missing file means no Libraries; opening an existing file may touch its cache tables and WAL side files, and resets the cache tables when their version differs): `dotnet run --project src/AddonManager.Cli -- status [--library <path>]`
- Content scan against the real machine (writes only the cache tables of `%LOCALAPPDATA%\ModernMsfsAddonManager\userdata.db` and `--token-links`; on a machine without the file it creates it with an empty user schema, but never writes user rows): `dotnet run --project src/AddonManager.Cli -- scan [--full] [--token-links <file>] [--library <path>]`
- Card wall, with each card's state, the GSX status per Airport (only the `.ini` and `.off` profiles of the GSX folder are read, never changed), so it gives the same card states as the app, against the real machine (`scan` and `cards` write only the cache tables of `%LOCALAPPDATA%\ModernMsfsAddonManager\userdata.db`, and on a machine without the file create it with an empty user schema, but never write user rows; user data is never saved): `dotnet run --project src/AddonManager.Cli -- cards [--full] [--packages] [--library <path>]`
- Export the content fixture (writes only the cache tables, creating the file with an empty user schema when missing, and `--out`): `dotnet run --project src/AddonManager.Cli -- export-content --out <file> [--library <path>]`
- Every command above that locates the install uses the Packages root stored in `userdata.db` when one is set (picked on first run, via `InstallLocator.FromPackagesRoot`), and detects it from `UserCfg.opt` otherwise.

## What we're building

A modern addon manager for **MSFS 2020** (MSFS 2024 is out of MVP scope), replacing MSFS Addons Linker / BOB Dispatcher for Rickard's own use. Repo: https://github.com/nord-/modern-msfs-addon-manager (public, MIT).

Priority of addon types: 1) **Scenery** (airports, map, GSX profiles), 2) **Aircraft**, 3) everything else lumped as "Övrigt" with plain on/off only.

## Decided constraints

- **.NET 11** (Rickard, 2026-12-28, #54).
- **License: MIT.** Dave's GSX Profile Manager (GPL-3.0) may be read as reference only — never copy or translate its code into C#. Ideas, file formats and paths are fine to reuse.
- **Never move the user's files implicitly.** Addons stay where the user keeps them (e.g. `C:\Sim\Addons\…`); enable/disable = create/remove a **directory junction** in Community (no admin needed, unlike symlinks). Uninstalling or switching tools must never leave Community broken.
- Community will contain a mix the app must classify and respect: our junctions, foreign junctions (Addons Linker, Orbx, FSDT, Neofly), symlinks (SayIntentions), real folders, broken links, stray files. Existing Addons Linker junctions must migrate painlessly.
- MSFS reads Community only at startup: detect a running sim and refuse every change while it runs; nothing is queued for when it closes (rework spec section 7).
- Keep sim-specific parts (paths, content formats, built-in airports) behind replaceable abstractions so MSFS 2024 can be added later.
- A Package belongs to an Airport via an **airport record in its BGL files**, the Airport code as a separate token in its name/title, or a manual link — never from loose name heuristics. See the design decisions in `ANALYS.md`. Read GSX profiles only from `%APPDATA%\Virtuali\GSX\MSFS\*.ini`, and `*.off` there for profiles turned off (Airport code = leading 3–4 letters/digits followed by `-`, `_`, `.` or end of name, case-insensitive; see rework spec section 6); no profiles inside scenery folders, no `.py` files.
- Map tiles must work without an API key. Finding uninstalled scenery = deep links to flightsim.to/SimMarket (no download APIs exist; no scraping).

## Tech (decided, see `docs/adr/0003-wpf-with-webview2-leaflet-map.md` and `docs/adr/0004-maplibre-with-openfreemap.md`)

C# / WPF + WPF-UI. Map via WebView2 + MapLibre GL JS with OpenFreeMap tiles that need no API key. SimConnect managed wrapper when needed. Dark theme only, English UI only (no localization). Shipped as a framework-dependent single-file exe on GitHub Releases.

## Repo conventions

- A finished implementation plan always ends with pushing the branch and creating a pull request (Rickard, 2026-12-26); do not ask which way to finish.
- Test headless by default, as far as it goes (Rickard, 2026-12-28): unit tests first; what only the running app can show is checked without mouse, keyboard or an unlocked desktop, always with `--data-dir`. Use `tools/ui-hook` (see its README) for WPF focus and keys, the map page, menu selection and screenshots. Simulated mouse or keyboard input only when nothing else can show it, and only after asking. Say what stayed unchecked.
- Releases are automatic (#48): a push to `master` whose commits since the last `v*` tag include `feat`, `fix`, `perf`, a revert or a breaking change tags the next version and publishes the exe (`tools/next-version.ps1`, self-test with `-Test`). So the commit type decides whether a release is made. A `Release-As: X.Y.Z` line in a commit body names the version itself.
- Line endings are CRLF (`.gitattributes`: `* text=auto eol=crlf`).
- `ANALYS.md` is Swedish; `README.md` is English.

## Agent skills

### Issue tracker

Issues are tracked in GitHub Issues for `nord-/modern-msfs-addon-manager` via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default labels: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root (created lazily). See `docs/agents/domain.md`.
