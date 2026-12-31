# Rework design: the app as decided (issue #35)

Date: 2026-12-08. Issue: #35. Replaces as the source of truth: the MVP spec (`2026-10-25-mvp-design.md`) and the plan specs before it. Where they disagree with this spec, this spec wins.

## 1. How to read this spec

Every rule names where it comes from:

- **[R …]** a decision by Rickard, with its date or issue. "R 2026-12-08" means an answer or an approved mockup in the #35 design session.
- **[K ok]** a proposal by Kjell that Rickard approved on 2026-12-08, as part of an approved mockup or design section, or in the audit of this spec.

What this spec does not say, the app does not do: silence means the simplest behaviour, and anything else is a question for Rickard, not a rule the plan or a review may add.

The numbers in brackets (rule 12) are the rule numbers in issue #35. Appendix A gives every one of them, 1–124, its outcome.

## 2. Screens

The approved mockups are local files in the main checkout (git-ignored, Swedish notes): `D:\private-projects\msfs-manager\.superpowers\brainstorm\724640-1796741982\content\` `first-run.html`, `card-wall-v2.html`, `dialog-v3.html`, `settings.html`, `duplicates.html` (variant A), `aircraft-wall.html` (Aircraft and Other; type code variant a, built-in livery variant b). They are for reference only; the text of this spec governs. Where a later answer overrides a mockup is listed on #35 (https://github.com/nord-/modern-msfs-addon-manager/issues/35#issuecomment-7531769946). The look is BOB Dispatcher's, as built in plan 5e [R #25]: dark, rounded, no Material.

### 2.1 Packages root (only when MSFS is not found)

Shown before first run, and only when the Packages root cannot be read from `UserCfg.opt` [K ok, rule 98]. Text: "MSFS wasn't found. Pick the folder that holds Community." The picked folder is saved and used at later starts [K ok].

### 2.2 First run

First run is a start with no Libraries [rule 99, simpler].

- Heading "Where do you keep your add-ons?", text "Add the folders that hold your add-ons. The app finds airports, scenery and aircraft by itself." [R #32]
- One list of Libraries, each with Remove, and the button "＋ Add Library…" [R #32].
- Section "Linked from other folders", text "Community has links to add-ons in these folders. Add them, or they are not shown." One row per folder, "<folder> · N add-ons", with Add [R #26, grouping per folder K ok]. FSDT's folder is never suggested [R rule 21, confirmed 2026-12-08]. The section is shown only when it has rows.
- The button "Done", disabled until at least one Library is in the list [K ok].
- Done shows "Scanning…" until the scan is done, then the card wall [R #34].

### 2.3 Shell

- Left menu in BOB's style with icons: the app name on top, then Scenery, Aircraft, Other, and Settings at the bottom [R #25, R 2026-10-28].
- Banner under the page heading: only errors and "MSFS is running. Close it to change add-ons." [K ok, rules 78, 112].
- F5 rescans, and so does the button next to the page heading ("Refresh (F5)"), which is a spinner while a scan runs [R #80, R 2026-12-31]; one card has its own Refresh (2.5).
- The window opens where it was closed, in the same size and maximized or not; when its title bar would be on no screen it opens centered in its default size [R #65, R 2026-12-29].
- GSX profile files, or a .zip that holds them, can be dropped anywhere in the window, also on the map and on an open dialog (6) [R #49, R 2026-12-28].

### 2.4 Card wall

- Page heading is the menu section's name. No summary line [R 2026-12-08, rule 113].
- Search box at the top right: filters the cards of the current tab by code, name, creator [R 2026-12-08] and tags [R #50].
- Enter in the search box makes the text a filter: a pill under the tabs, with × to remove it. Each menu section has its own filters; they are saved and apply at the next start. A card shows when it answers every filter and the text in the box [R #66, R 2026-12-29].
- "Enable all" and "Disable all", to the right of the tabs, turn the cards shown now on or off (the section and tab, after the filters and the text) in one change. They ask first and say how many cards change; a button with nothing to change is disabled [R #67, R 2026-12-29].
- Tabs in Scenery: "Airports" (cards with an ICAO code) and "Landscapes / Other" (all other cards) [R 2026-12-08, rule 33]. Tabs in Aircraft: "Aircraft" (cards with an aircraft: a built-in one, or a Package that is, repaints, adds to or modifies one) and "Instruments / Other" (all other cards, such as instruments, air traffic, a livery whose aircraft is not installed, and what the user moved there) [R #78, R 2026-12-31]. A Package counts as an aircraft only with `content_type` `AIRCRAFT` or `LIVERY`, so an aircraft with another type that the user moves to Aircraft is on "Instruments / Other". The menu section Other has no tabs. Holding a dragged card over a tab for half a second switches to it, so the card can be dropped on a card there [R 2026-12-26].
- Order: cards with a code by their (first) code, then cards without a code by name [K ok, rule 117].
- Every card has the same size. The image fills the upper part; the text and the foot lie in a panel at the bottom, over a blurred, darkened copy of the image with a short fade at its top, and the panel grows upwards when the pills wrap [R 2026-12-30].
- A card shows, top to bottom:
  - the image;
  - the title: the code, muted, followed by the name [R rule 124]; a card without a code shows only its name. On Scenery cards the code is the ICAO code; on Aircraft cards it is the type designator, the first when the card has several [R 2026-12-08];
  - the Package name as a subtitle when two cards on the tab have the same title [R rule 56];
  - creator and version, each shown alone when the other is missing [R rule 121];
  - "⚠ Conflict" in yellow when a Package of the card that is on replaces an airport that another Package that is on, on any card, replaces too; the tooltip names them (3.5) [R 2026-12-30];
  - "⚠ Duplicates" in yellow when the card holds two or more copies of one Package (3.3) [R 2026-12-08];
  - the foot: the switch on the left, the pills right-aligned [R 2026-12-08].
- The switch [R rules 118–120]: on when any switchable Package of the card is on; a click on a card that is partly on turns all off; no switch when nothing on the card can be switched, such as a built-in aircraft (4.2). A refused click goes to the banner and the switch snaps back [K ok, rule 78].
- Pills, from the right: GSX, text only, green with one profile that is on, amber with more than one, red with none (6) [R rules 92, 93]; MARKETPLACE on every card with at least one built-in part, also beside the user's own Packages, since that is a duplicate or an add-on to it; blue, and amber with a tooltip while a Package that is on replaces the airport instead of adding to it (3.5) [R rule 122, R 2026-12-30]; then the card's tags in grey (4.5), wrapping upward [R #50, R 2026-12-28], at most three lines.
- A card whose Packages are all Not found shows "Not found" and a Remove button instead of the switch [R rule 50].
- Drag a card onto another card to merge (asks first), onto a menu section to move (never asks) [R rules 48, 53, 54]. A card cannot be dragged to a tab, since the tab follows the code [rule 29, simpler]. The card of a built-in aircraft (4.2) cannot be dragged; an Aircraft card dropped on it is put on that aircraft (asks first) and takes the name, image and tags the user gave it [#76] [R #74, R 2026-12-30].

### 2.5 Card dialog

Opened by a click on a card. A built-in aircraft (4.2) opens the same dialog, without a switch: its name, image and tags can be changed [R #76]. So does a built-in airport (4.1), whose ICAO code cannot be changed.

- Header: the image with the menu "Image ▾" (the Packages' thumbnails, "Choose file…", "Automatic"), the Refresh button ⟳ and the close button, the name (editable, saved at once), the ICAO codes as chips with × and an "add code…" field with suggestions, and the card's switch [R 2026-10-28, R rule 58, R rule 118].
- ⟳ reads everything on the card again, changed or not. Opening a card reads its changed Packages again in the background, and the dialog follows if anything was new (3.2) [R #47, R 2026-12-28].
- Column "Tags", to the right of the sections: one row per tag with ×, and a text box with the tags of all cards as suggestions and the button Add [R #50, R 2026-12-28].
- Section "Packages", one row per Package [R rule 121, R #30]:
  - a Library Package: a switch of its own, on one row when it has copies, which turns only that Package on or off, while the card's switch still sets them all [R 2026-12-30]; its name; "creator · vX"; its path; a Split button when the card has at least two Packages that are not GSX profiles [R 2026-10-28, K ok rule 41];
  - a built-in part: its name; "creator · vX · built in"; the MARKETPLACE pill [K ok]; its path;
  - on a card the user put on a built-in aircraft: the button "Unlink from built-in aircraft" [R #74];
  - a Not found Package: its name and "· Not found"; its path; Remove, which forgets it at once without a question [R rule 50, K ok rule 40];
  - copies of one Package: the copy in use reads "In use", every other copy has "Use this copy", and the dialog says "Only one can be on." [R 2026-12-08]. "Use this copy" is shown only while the Package is on, since no choice is stored [R 2026-12-26].
  - a path is a link that opens the folder in Explorer; a folder that is gone since the scan is said in the banner. The path of a Not found Package is plain text [R #72, R 2026-12-30].
- Section "GSX", on every card with an ICAO code:
  - the heading "GSX" with no pill, and a magnifier button (tooltip "Search flightsim.to") that opens `https://flightsim.to/miscellaneous/gsx-pro?q=<first code>` [R #30, R 2026-12-08];
  - one row per profile: a switch that turns it on and off (6), dimmed while off [R #53, R 2026-12-28], its file name, and "by <creator> · v<version> · for <scenario>" on one line, cut with "…" at the row's width, the full line as a tooltip; no path [R 2026-12-08, tooltip K ok];
  - "No GSX profile for <code>." as plain yellow text with no frame, once per code without a profile [R 2026-12-08]; "No GSX profile is on for <code>." when the code's profiles are all off [R #53, R 2026-12-28].

### 2.6 Settings

- Section "Libraries": the list with Remove per folder and "＋ Add Library…" [R #32]. Add saves at once and scans the new Library; Remove saves at once and runs no scan (3.1) [R 2026-12-08]. The Library list and "Show GSX profiles" are disabled while a scan runs [#80, K ok].
- Section "Linked from other folders", the same as on first run, shown only when it has rows [K ok].
- Section "GSX": the switch "Show GSX profiles", on by default. Off: no GSX pills, no GSX sections in the dialogs, no dashed rings on the map, and the GSX folder is not read. The change needs no scan [R #36, R 2026-12-28].
- Section "About": the version number and the path of the database file, read only [K ok, rule 105].
- Section "SimBrief": one field, "Navigraph alias or Pilot ID", saved when it is left or on Enter; empty removes it. What it is for is in the [SimBrief flight design](https://github.com/nord-/modern-msfs-addon-manager/blob/2977cf7e2a4c6034c102b4163c1ac795e55077b5/docs/superpowers/specs/2026-12-28-simbrief-flight-design.md) [R #45, R 2026-12-28].
- Section "Tags": every tag a card has, also a card that is not shown (a profile-only card while GSX is off), in a column, each with ×, which asks first and then removes the tag from every card. A folder tag stays away from the cards there are; a new add-on in such a folder gets it (4.5) [R #69, R 2026-12-29].
- Nothing else: no Packages root, no Not shown list, no Community list, no search templates, no thresholds or lists, no update notice [R 2026-12-08].

## 3. Libraries and scanning

### 3.1 Libraries

- One list of Libraries. A Package's menu section comes from its content, never from its Library [R #32]. Libraries may be nested [R rule 20].
- Add saves the list and scans the new Library; the page stays as it is meanwhile [R #80, R 2026-12-31].
- Remove saves the list and drops the Library's Packages from the board at once, with no scan [R 2026-12-08]. Links in Community to those Packages are left untouched, so MSFS still loads them; they show under "Linked from other folders" [R 2026-12-08, R #26].
- Add and Remove are refused while MSFS runs, like every other change (7) [rule 76, simpler].
- A Library whose folder is not there (a drive that is not connected): its Packages show as Not found until the folder is back [rule 6, simpler].
- A failed save shows the error and reads the list again from the file [rule 77, simpler].

### 3.2 Scanning

- The app scans at startup, on F5 and after Add, and when something changes in a Library or the GSX folder. Community is not watched [R #80, R 2026-12-31].
- At start the wall is built from the cache of the last finished scan and can be used at once; the scan runs behind it. Community and the GSX folder are read for it. "Scanning…" with its counter fills the page only when there is no wall to show [R #80, R 2026-12-31].
- While a scan runs the wall stays, with its search, filters, tab, scroll position and open dialog, and cards can be switched and edited; a failed scan leaves the wall and says so in the banner [R #80, R 2026-12-31].
- Watching: the app waits until nothing has changed for 2 seconds and then scans only the Package folders that changed; a folder that gives no Package, or changes that Windows lost, give a whole scan. The GSX folder is not watched while "Show GSX profiles" is off [R #80, R 2026-12-31].
- Refreshing one card (2.5) is a scan of the card's own Package folders and the GSX folder alone, the same that the watch makes: it waits for a scan in progress and shows as one does (the spinner, the locked settings), also while MSFS runs. A Package that is Not found is looked for where it last was. New Packages are found only by a whole scan or the watch [R #47, R 2026-12-28].
- A scan walks every Library recursively. A folder with `manifest.json` is a Package and is not walked further. A folder that is, holds or lies inside the sim's Community or Official folder is skipped [rule 16, simpler].
- A per-Package cache makes a rescan read only Packages that are new or changed [R 2026-12-08, rule 15]. There is one pass; there are no provisional cards [rules 11, 15].
- A Package that cannot be read is skipped until the next scan and keeps what the cache has from the last scan [R 2026-12-08, rules 7, 13, 18; K ok, audit 2026-12-08].
- A Package's menu section is computed from its content whenever it is read: manifest `content_type` `SCENERY` gives Scenery, `AIRCRAFT`, `LIVERY` and `INSTRUMENTS` give Aircraft, everything else gives Other; a GSX profile is Scenery [R 2026-10-28, rule 12 simpler].
- `TT:` names are resolved via `en-US.locPak` [R rule 22].
- No card is made from anything less than a finished scan, the one that runs or the last one, kept in the cache; a first scan that is interrupted keeps nothing [R rule 17, #80].

### 3.3 Duplicate copies

The same Package name more than once across the Libraries.

- All copies are on one card, which shows "⚠ Duplicates" (2.4). Only one copy can be on: the copy in use [R 2026-12-08].
- The copy in use is the one Community already links to; else the one with the highest version; else the first by path [R 2026-12-08].
- "Use this copy" in the dialog makes that copy the one in use. If the card is on, the link is pointed to it [R 2026-12-08].

### 3.4 The Packages root

Read from `UserCfg.opt` (`InstalledPackagesPath`); when that fails, picked by the user and saved (2.1).

### 3.5 Packages that replace an airport

A Package replaces an airport when an airport record in its BGL files has both a delete record (`0x33`) and runways (`0xCE`); any other airport record only adds to the airport. Measured on 11 add-ons for 8 built-in airports: 8 replace and 3 add. That `0x33` deletes the airport below is known from the FSX format, not verified for MSFS. Only Packages that are on count [R 2026-12-30].

## 4. Cards

- A card is a stored entity; a Package has a reference to its card [R rule 46]. Scenery, Aircraft and Other cards are different kinds; only Scenery cards have ICAO codes [R rule 47].
- The automatic grouping never changes a card that exists; it only places new Packages [rules 25, 26, simpler].
- A card's name is computed until the user types one [rules 27, 28, simpler]. Its image is automatic until the user picks one. The picked image is copied to `images` beside `userdata.db`, so the original may be moved or deleted (a picked image that still lies elsewhere is copied at start-up); a picked image that cannot be loaded gives way to the automatic one [R 2026-12-30].
- A card's tab is computed from its codes, or in Aircraft from whether it has an aircraft, not stored (2.4) [rule 29, simpler].
- A card with no Packages left is deleted [K ok, audit 2026-12-08].

### 4.1 Scenery

- A Package's ICAO codes come from an airport record in its BGL files, from the code as a separate token in its name or title, or from the user, also on a card of built-in parts only [R 2026-10-28, CLAUDE.md, R rule 23].
- One rule for every new Package [rule 32, simpler]: a Package goes to the card with exactly its codes; else to the oldest card that has all its codes [R rule 49]; else, when it has several codes, to a new "(several)" card named from the manifest title, whose GSX pill follows the first code [K ok rule 31, R rule 95]; else to a new card of its own.
- A code another card already has is refused in the code field [derived, rule 45].
- A removed code is just removed; nothing remembers it [rule 24, simpler].
- A card moved out of Scenery keeps its codes; they are used only in Scenery [rule 30, simpler]. A card moved to Scenery gets codes as a new card would [R rule 55].
- Built-in parts: built-in airports are attached to Scenery cards with the same code, which exist when the user has an add-on or a GSX profile for that airport [R rule 52, K ok rule 37]. Every other built-in airport has a computed card, as a built-in aircraft does (4.2), with the same choice of name, image and tags; the wall shows these only while the switch "Show built-in" on the Airports tab is on. It is off at first and saved [R #76, R 2026-12-31]. A click on the World Map opens such a card also while the wall hides it. A card dropped on one takes its ICAO code. A built-in part is never switched.

### 4.2 Aircraft

- One card per aircraft [R rule 51, rule 36 simpler]. A Package with several Containers goes by its first Container by name [K ok, audit 2026-12-08]. A Package with `content_type` `INSTRUMENTS` is an Aircraft Package and gets a card of its own.
- What belongs to another aircraft goes to that aircraft's card: a livery (its `base_container` names the aircraft's Container), files added to the aircraft's folder (a Package without any `aircraft.cfg`), and a mod of a built-in aircraft (every Container it provides is that aircraft's). The aircraft can be built-in or an add-on [R #74, R 2026-12-30].
- A card of a built-in aircraft holds everything that belongs to it and the built-in part. It takes its title, creator and version from the built-in aircraft, and its image from the built-in when a mod is on it, else from a livery, else from the built-in; its switch turns all its Packages on or off [R 2026-12-08, R rule 52, R #74].
- A card of an add-on aircraft takes its name, credit and image from the aircraft before what extends it.
- A Package that shows up to belong to an aircraft is moved to that aircraft's card when it is alone on a card without a name, image or built-in aircraft of the user's, and its tags go along; once only, so a card split off later stays [R #74].
- The user can drop any Aircraft card on a built-in aircraft's card; the card is then shown as that aircraft until unlinked. Later liveries and mods of that aircraft join it, and a merge onto another card does not take the link along. A name, image or tag of the user's on a linked card belongs to the aircraft: unlinking leaves it there, and what is not the aircraft's own gets a card of its own [R #76, R 2026-12-31]. A card moved out of Scenery loses its link to a built-in airport. The link is a setting in `userdata.db`, so the database version is unchanged and an older build drops it [R #74].
- Every other built-in aircraft installed in Official, Marketplace purchases included, gets a card of its own with its type designator, name, creator, version, image and the MARKETPLACE pill. Which ones there are follows from the edition, since only what is installed counts. Built-in liveries, air traffic, Packages of another `content_type` than `AIRCRAFT` and the shared parts named "…-common" get none. The card is computed, with no switch, and cannot be moved [R #71, R 2026-12-30]. Its name, image and tags can be changed; they are stored as a card without Packages that is linked to the aircraft, which a later livery or mod of it joins. An older build drops them [R #76].
- The image of a Package without a thumbnail in `ContentInfo` is the `thumbnail.jpg` of its paint, `texture` before `texture.<name>` [R #71, R 2026-12-30].
- Every other Aircraft Package gets a card of its own, which the user can drag onto an aircraft [rule 36, simpler].
- `icao_type_designator` is read from `aircraft.cfg` and shown muted before the card's name, the first when the card has several [R rule 51, R 2026-12-08].

### 4.3 Other

One card per Package.

### 4.4 Packages on a card

- Packages are listed by folder name [rule 42, simpler].
- Merge only by drag and drop, with a question; a move never asks; Split takes a Package off to a card of its own [R rules 48, 53, 54, R 2026-10-28].
- Not found: a Package whose folder is gone stays on its card with its data until the user removes it [R rule 50]. Its last known facts are kept for the dialog [derived, rule 44].

### 4.5 Tags

- A card has the names of the folders between the Library and each of its Packages as tags, except `Community` [R #50]. They are computed, not stored.
- The user adds and removes tags on any card; what was added and removed is stored per card, so a removed folder tag stays away [R #50, R 2026-12-28]. Upper and lower case are the same tag.
- Merged cards keep the added and removed tags of both; a tag added on one wins over its removal on the other. A Package split off starts with its folder tags only.

## 5. Community and links

- Community is read at every scan. A Package is on when a link in Community points to it, whichever tool made the link [R rules 71, 74, rule 63 simpler]. Nothing about Community is stored, and there is no self-check at startup [rules 63, 64, simpler]. Community always wins [R rule 71].
- Three cases [rule 59, simpler]:
  1. A link to a Package in a Library. The card's switch controls it.
  2. Anything else: real folders, other tools' links, symlinks. Left alone. A link that points outside every Library shows its folder under "Linked from other folders" (FSDT's folder never); the add-on is not shown otherwise [R #26, R rule 73].
  3. A broken link. If a Package with that name is in a Library (it was moved), the link is pointed to it without a question [R rule 72, rule 65 simpler]; otherwise it is left alone.
- Switch on creates a directory junction in Community named after the Package folder; off removes it. The user's folders are never moved or deleted [R, CLAUDE.md].
- A name already taken in Community by something else: no link is made, the error goes to the banner, and the Package shows as off [rules 61, 62, simpler].
- Every link change goes the same way: change the link, then save [rule 70, simpler].
- The card state [rule 39, derived]: a Package counts when it can be switched (a Library Package, not Not found, not a GSX profile, not built in [rule 90]); the switch is on when any counting Package is on, and absent when none counts [R rules 118–120]. Of duplicate copies (3.3) only the copy in use counts and is switched; the other copies are neither on nor off [K ok, audit 2026-12-08].

## 6. GSX

- Only `%APPDATA%\Virtuali\GSX\MSFS\*.ini` and `*.off` are read; `.off` is a profile that is turned off. No profiles inside scenery folders, no `.py` [R 2026-12-08, R #53, rules 81, 83, 82].
- A profile's code is the leading 3–4 letters or digits of its file name, followed by `-`, `_`, `.` or the end of the name, case-insensitive [R CLAUDE.md].
- A profile is a Package and goes to the card of its airport, creating one when needed [R rule 91]. A profile whose code is no known airport (in no scanned or built-in Package) gives no card [rule 89, simpler]. Profiles do not count for the card's switch [derived, rule 90]. A profile that is off stays a Package on its card, but does not count for the pill, and a ring on the map is dashed when no profile there is on [R #53, R 2026-12-28].
- In the `[general]` section, `creator`, `version` and `scenario` are read; keys case-insensitive, values trimmed; a missing or blank key is not shown. `notes` is not read [R 2026-12-08, K ok].
- The app may write in the GSX folder, for drag and drop of a profile (#49) and for turning a single profile on and off (#53) [R 2026-12-26].
- A profile's switch renames `<name>.ini` to `<name>.off` and back [R #53, R 2026-12-28]. It never overwrites: when the other file exists, nothing is renamed and the banner says why. `.py` files are not touched.
- Dropped files [R #49, R 2026-12-28]: a profile is an `.ini` with a `[general]` section and parking positions; it is copied together with the `.py` files dropped with it, or beside it in the same folder of the .zip. A file with the same name is always overwritten, without a question, and a dropped profile removes its turned-off `.off` so the new one replaces it [R #53]. The dropped files are left where they are.
- Nothing is copied, and the banner says why, when there is no profile among the files, two have the same name, a name does not start with an ICAO code, a file cannot be read or is over 20 MB, the drop unpacks to more than 100 MB or 200 files, GSX is turned off, or there is no GSX folder. Other loose files dropped with a profile are left out and named in the banner.
- No GSX folder: no GSX pills; nothing else changes [rule 85, simpler].
- The pill: see 2.4. The dialog: see 2.5.

## 7. While MSFS runs

- The sim is recognised by one process name [R rule 80].
- While it runs every change is refused: switches, Use this copy, Remove, Add and Remove of a Library, and adding a GSX profile or switching one. The banner says "MSFS is running. Close it to change add-ons." and a switch snaps back [derived rule 79, K ok rule 78]. There is no Pending: nothing is queued for when the sim closes [R 5b, rule 75].
- What touches neither Community nor the GSX folder works also then: names, images, codes, tags, merge, move, split, Refresh and "Show GSX profiles", and getting a SimBrief flight and saving the SimBrief name; "Turn on" in the flight panel is refused [R #45, R 2026-12-28]. So do the filters and removing a tag everywhere; "Enable all" and "Disable all" are refused before they ask [R 2026-12-29].
- "Start MSFS" at the bottom of the flight panel starts the sim, from Steam or the Microsoft Store by where `UserCfg.opt` was found (the Official folder for a picked Packages root); a change under way finishes first; while it runs the banner says "MSFS is already running." The app stays open [R #68, R 2026-12-29].

## 8. Start, storage and the CLI

- One instance per signed-in user (`Local\` event). A second start brings the open window forward and exits [K ok, rule 102].
- One SQLite file for everything, `%LOCALAPPDATA%\ModernMsfsAddonManager\userdata.db`; `--data-dir <folder>` uses `<folder>\userdata.db` [R rule 110, K ok rule 105]. The window's place is in `window.json` beside it, since the window shows before the database is opened [R #65].
- One schema version. When the cache tables change they are dropped and rebuilt by the next scan; a migration of user tables is built when one is needed [rule 107, simpler]. Version 3 adds the table of tags (4.5) and keeps every row; an older build cannot open the file afterwards.
- A file that cannot be opened, or is locked, shows the error; the app does not wait, repair or fall back to memory [rules 108, 109, simpler]. For a file that is damaged or not ours the error page offers to delete it and start over, and deletes nothing without a Yes [R 2026-12-26].
- The rework starts over: an existing `userdata.db` from before the rework is replaced, with no migration [R 2026-12-08]. It is kept under the name `userdata.db.before-rework-<time>`.
- No formal performance targets [rule 103, simpler].
- The CLI keeps its commands (`status`, `scan`, `cards`, `export-content`) and uses the same Core rules as the app; it reads Community the way the app does, since nothing about Community is stored [rule 106, simpler; see Appendix A].

## 9. Open questions

None. The two questions found while writing this spec (where the type designator is shown, and built-in aircraft) were answered on 2026-12-08 with the Aircraft mockup (4.2).

## 10. What is removed

Every rule whose outcome in Appendix A is **no** is removed with its code, tests, storage and text. A rule marked **simpler** or **replaced** is changed to what this spec says. Section 11 orders the work.

## 11. Plans

Five plans, in this order; each leaves an app that builds, passes its tests and runs [R 2026-12-08]:

1. **Remove** (#37, done) every rule whose outcome in Appendix A is no (10), keeping the app working on what is left. Closes #34.
2. **Community, simpler** (#39): no Community snapshot and no self-check, three cases, taken names, broken links, one apply path, Library not found and unreadable Packages (5, 3.1, 3.2; rules 6, 7, 12, 59, 61–65, 70, 106).
3. **Libraries** (#40): one list, first run (2.1, 2.2), Settings (2.6), "Linked from other folders", Remove without a scan. Closes #32 and #26.
4. **Cards, wall and dialog** (#41): the simpler card model (4; rules 24–32, 36, 42), liveries of built-in aircraft, Duplicates (3.3), tabs, search, order, the GSX section and the profile line.
5. **Storage** (#42, implemented, manual check pending): one schema version, start over, the simpler error handling, the `Local\` instance (8).

Each plan ends with Rickard's manual check on the sim machine. Issue #29 (plan 5f) is closed by this spec. The map is its own issue after the rework, with its own mockups [R 2026-12-08]; rule 116 waits for it.

## 12. Testing

Tests of removed rules are deleted with the code. New and changed rules get tests the way the code has them today: Core rules in Core tests and the scenario tests on the re-exported fixture, view models in App tests [K ok].

## Appendix A. Rule ledger (issue #35)

Outcome: **keep** (decided by Rickard before, still holds), **yes** (approved 2026-12-08), **simpler** (the simpler alternative in #35, chosen 2026-12-08), **no** (removed), **replaced** (by another decision), **derived**, **later**.

| # | Rule (short) | Outcome | Origin |
|---|---|---|---|
| 1 | Card only if Library registered for section | replaced by #32 | R 2026-12-07 |
| 2 | `NotInRegisteredLibrary` | replaced by #32 | R 2026-12-07 |
| 3 | Not shown list | no | R 2026-12-08 (Settings mockup) |
| 4 | Copy ranked by Library order | replaced by 3.3 | R 2026-12-08 |
| 5 | Duplicate copy handling | replaced by 3.3 (one card, ⚠ Duplicates, In use) | R 2026-12-08 |
| 6 | Library not found state | simpler: Not found | R 2026-12-08 |
| 7 | Unreadable status | simpler: skipped | R 2026-12-08 |
| 8 | Watcher | yes (3.2) | replaced by #80, R 2026-12-31 |
| 9 | Switching during a scan | yes (3.2) | replaced by #80, R 2026-12-31 |
| 10 | Library-change gate | no | R 2026-11-26 (#34) |
| 11 | Provisional cards, "Grouping cards…" | no | R 2026-12-08 (card wall) |
| 12 | Section locked after first scan | simpler | R 2026-12-08 |
| 13 | Quiet period, pause on lock | no | R 2026-12-08 |
| 14 | Configurable threshold and lists | no | R 2026-12-08 (Settings) |
| 15 | Per-Package cache | yes (one pass) | R 2026-12-08 |
| 16 | Add refuses Community/Official folders | simpler: scan skips them | R 2026-12-08 (first run) |
| 17 | No cards from the quick scan | keep | R before #35 |
| 18 | Package being installed left alone | no (with 13) | R 2026-12-08 |
| 19 | Libraries belong to a section | replaced by #32 | R 2026-12-07 |
| 20 | Nested Libraries allowed, content decides | keep | R before #35 |
| 21 | FSDT's folder never suggested | keep | R before #35, confirmed 2026-12-08 |
| 22 | `TT:` names via `en-US.locPak` | keep | R before #35 |
| 23 | Manual Airport links for Sim-managed Packages | keep | R before #35 |
| 24 | Removed codes remembered | simpler | R 2026-12-08 |
| 25 | Touched cards | simpler | R 2026-12-08 |
| 26 | Two untouched cards with one code | simpler | R 2026-12-08 |
| 27 | Merge pins name and image | simpler | R 2026-12-08 |
| 28 | Code edit saves the name | simpler | R 2026-12-08 |
| 29 | Stored tab, code moves to Airports | simpler: tab computed | R 2026-12-08 |
| 30 | Move out of Scenery removes codes | simpler | R 2026-12-08 |
| 31 | "(several)" cards | yes | R 2026-12-08 |
| 32 | Same-scan grouping first | simpler | R 2026-12-08 |
| 33 | Three tabs per section | replaced: Airports, Landscapes / Other in Scenery; Aircraft, Instruments / Other in Aircraft (#78) | R 2026-12-08, R 2026-12-31 |
| 34 | Asset pack test | no | R 2026-12-08 |
| 35 | Tags from folder names | no in the rework; built after it (4.5, #50) | R 2026-12-08, R 2026-12-28 |
| 36 | Aircraft model | simpler: one card per Container; liveries follow `base_container` only to a built-in aircraft (52) | R 2026-12-08 |
| 37 | Built-in parts on cards | yes | R 2026-12-08 |
| 38 | Replaces built-in | no | R 2026-12-08 (dialog) |
| 39 | Card state | derived (5) | from 90, 118–120 |
| 40 | Remove asks first | no | R 2026-12-08 |
| 41 | Split needs two non-GSX Packages | yes | R 2026-12-08 |
| 42 | Stored Package order | simpler | R 2026-12-08 |
| 43 | Image menu | keep the menu; chosen file first: no | R 2026-10-28, R 2026-12-08 |
| 44 | `LastSeen` facts for Not found | derived | from 50 |
| 45 | A code another card has is refused | derived | from 48 |
| 46 | Card is a stored entity | keep | R before #35 |
| 47 | Card kinds; ICAO only in Scenery | keep | R before #35 |
| 48 | Merge only by drag and drop | keep | R before #35 |
| 49 | Oldest card with all codes | keep | R before #35 |
| 50 | Not found with Remove | keep | R before #35 |
| 51 | Aircraft by Container, designator read | keep; designator muted before the name | R 2026-10-29, R 2026-12-08 |
| 52 | Built-in shown when the user has an add-on | keep; Scenery by code, Aircraft always, one card per built-in aircraft, shared with its liveries (#71) | R before #35, R 2026-12-08, R 2026-12-30 |
| 53 | Merge asks first | keep | R before #35 |
| 54 | A move never asks | keep | R before #35 |
| 55 | Moved to Scenery gets codes | keep | R before #35 |
| 56 | Subtitle when titles collide | keep | R before #35 |
| 57 | Same-name rule in aircraft groups | no longer applies: Mods and locked bases are gone (36) | R 2026-10-27, R 2026-12-08 |
| 58 | ICAO suggestions | keep | R before #35 |
| 59 | Eight entry classes | simpler: three cases | R 2026-12-08 |
| 60 | External/Fixed locked cards | no | R 2026-12-08 (card wall), #26 |
| 61 | Taken name makes the copy inactive | simpler | R 2026-12-08 |
| 62 | Ignored/Stray holder | simpler | R 2026-12-08 |
| 63 | Community snapshot | simpler: none | R 2026-12-08 |
| 64 | Self-check at startup | simpler: none | R 2026-12-08 |
| 65 | Stale special cases | simpler | R 2026-12-08 |
| 66 | Link coverage | no | R 2026-12-08 (first run) |
| 67 | Duplicate package warning | no | R 2026-12-08 (dialog) |
| 68 | Livery without aircraft warning | no: in no approved mockup | 2026-12-08 |
| 69 | Broken/Stray banner, Community list | no | R 2026-12-08 (Settings, card wall) |
| 70 | One apply path | simpler | R 2026-12-08 |
| 71 | Community always wins | keep | R before #35 |
| 72 | Broken link to a moved add-on repaired | keep | R before #35 |
| 73 | Suggest the link's folder as a Library | keep | R #26 |
| 74 | A folder linked from two tools | keep | R before #35 |
| 75 | Pending | no | R 5b |
| 76 | Library Add/Remove while MSFS runs | simpler: refused | R 2026-12-08 |
| 77 | Failed save restores the list | simpler | R 2026-12-08 |
| 78 | Switch never disabled up front, snaps back | yes | R 2026-12-08 |
| 79 | Every change refused while MSFS runs | derived | CLAUDE.md, 5b |
| 80 | Sim recognised by one process name | keep | R before #35 |
| 81 | Shipped profiles | no | R 2026-12-08 |
| 82 | `.py` files | no; only copied with a dropped profile (6, #49) | R 5c, R 2026-12-28 |
| 83 | `.off` files | yes: a profile that is turned off | R #53, R 2026-12-28 |
| 84 | "GSX files not recognised" list | no: in no approved mockup | 2026-12-08 |
| 85 | "GSX folder missing" | simpler: no pills | R 2026-12-08 |
| 86 | "Two GSX profiles" line | no | R 2026-12-08 (dialog) |
| 87 | "No GSX profile for X." | yes, plain yellow text | R 2026-12-08 |
| 88 | Profile creator | yes, with version and scenario | R 2026-12-08 |
| 89 | Unknown code gives a card | simpler: no card | R 2026-12-08 |
| 90 | GSX profiles locked, not counted | derived: not counted for the card's switch; a profile has its own switch (6) | from 5c, R #53 |
| 91 | A GSX profile is a Package | keep | R before #35 |
| 92 | GSX pill green/amber/red | keep | R #25 |
| 93 | GSX pill text only | keep | R 2026-12-07 |
| 94 | Search button to flightsim.to | keep, as a magnifier | R #30, R 2026-12-08 |
| 95 | "(several)" pill follows the first code | keep | R before #35 |
| 96 | Libraries per section on first run | replaced by #32 | R 2026-12-07 |
| 97 | External explanation on first run | no | R 2026-12-08 (first run) |
| 98 | Packages root | simpler: only when MSFS is not found, saved | R 2026-12-08 |
| 99 | First run definition | simpler: no Libraries | R 2026-12-08 |
| 100 | Settings per the MVP | replaced by 2.6 | R 2026-12-08 |
| 101 | Search URL templates | no | R 2026-12-08 (Settings) |
| 102 | `Global\` single instance | simpler: `Local\`, bring forward | R 2026-12-08 |
| 103 | Performance targets | simpler: none | R 2026-12-08 |
| 104 | Update notice | no | R 2026-12-08 (Settings) |
| 105 | `--data-dir`, database path in Settings | yes | R 2026-12-08 |
| 106 | CLI follows Community in memory | simpler: no snapshot to follow; reads Community like the app | R 2026-12-08 |
| 107 | Two versions, migration, `.bak` | simpler | R 2026-12-08 |
| 108 | Corruption check and repair | simpler | R 2026-12-08 |
| 109 | Lock wait, in-memory fallback | simpler | R 2026-12-08 |
| 110 | One SQLite file | keep | R before #35 |
| 111 | Traffic light | no | R 2026-12-08 (card wall) |
| 112 | Many banner line types | simpler: errors and MSFS running | R 2026-12-08 |
| 113 | Summary line | no | R 2026-12-08 |
| 114 | Muted line, warnings line | no | R 2026-12-08 (card wall) |
| 115 | Dialog info part | no; path per Package row kept | R 2026-12-08 (dialog) |
| 116 | Map marker rules | replaced by the World Map spec ([`docs/superpowers/specs/2026-12-26-world-map-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/312094e07102723007424a26e1ebc398e5be3c56/docs/superpowers/specs/2026-12-26-world-map-design.md), #51) | R 2026-12-26 |
| 117 | Card order | yes: by code, then by name | R 2026-12-08 |
| 118 | Switch on the card | keep | R #25 |
| 119 | On when any Package is on; Mixed click turns all off | keep | R before #35 |
| 120 | No switch when nothing can be switched | keep | R 2026-12-07 |
| 121 | Creator and version separately | keep | R 2026-12-07 |
| 122 | MARKETPLACE pill | keep; since 2026-12-30 also on a card with own Packages | R 2026-12-07, R 2026-12-30 |
| 123 | BOB look | keep | R #25 |
| 124 | Code muted, then the name | keep | R before #35 |

