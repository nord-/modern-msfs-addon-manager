# Modern MSFS Addon Manager

The vocabulary for managing which content Microsoft Flight Simulator 2020 loads: where the packages live, how they get into the sim, and what they contain.

## Packages and cards

**Package**:
A folder with a `manifest.json`, or a GSX profile file. A folder Package is the smallest unit the sim loads, and the only thing that is itself on or off.
_Avoid_: Addon, Mod

**Card**:
The app's group of Packages that belong together, such as all Packages for one Airport or one aircraft. A Package belongs to at most one card. On the card wall it shows an image, a title (the ICAO code or Type designator, muted, then the card's name), its creator and version, and a switch when anything on it can be switched; its Packages are listed in the card's dialog. Scenery, Aircraft and Other cards are different kinds: only Scenery cards have ICAO codes and tabs (Airports, and Landscapes / Other), and cards are merged only within one menu section. A Package can be split off a card onto a card of its own.
_Avoid_: Addon, bundle, group, product, tile

**Tag**:
A word on a card to sort and search by. It comes from the folders between a Library and the card's Packages, or from the user, who can also remove any tag. It never decides grouping or menu section.
_Avoid_: Label, category

**Not found**:
A Package with a card whose folder is gone, whose Library folder is not there, or whose Library folder cannot be read. It keeps its card and all its user data, and shows Remove, until the user removes it.

**Built-in part**:
A part of a card that comes from the sim itself: a built-in Airport, or a built-in aircraft. A built-in Airport or aircraft that no Package's card shows has a card of its own; only the name, image and tags the user gives it are stored. The part itself is computed on every analysis, never stored, listed after the Packages in the dialog and not counted towards the card's state.

**Uses**:
A relation from one card to another it needs but doesn't contain. Not in the MVP.
_Avoid_: Contains, includes

**Mixed**:
The displayed state of a card when some of its Packages are on and others are off.
_Avoid_: Partial

## Where Packages live

**Library**:
A folder on disk the user registers as a home for Packages. Packages can sit at any depth inside it; a Package's menu section comes from its content, never from its Library.
_Avoid_: Addon folder, repository, store, Library type

**Two profiles**:
The GSX status of an Airport that has two or more `.ini` profiles in the GSX folder for its ICAO code; a profile that is turned off (`.off`) is not one of them. The card's GSX pill is amber.

**Community**:
The sim's Community folder. A Package is loaded from here when an entry in Community points to it.

**Sim-managed package**:
A Package that the sim itself installs in its Official folder and always loads: the official content and Marketplace purchases. The app reads these but never changes them.
_Avoid_: Built-in package, official package (official is only one kind)

## Community entries

**Linked entry**:
A junction in Community to a copy in a Library, whichever tool made it and whatever its name. The app can create, re-point and remove it.

**Other entry**:
Anything else in Community: a real folder, a file, a symlink, or a junction that points outside every Library. It is shown as it is and never touched.

**Broken entry**:
A junction in Community whose target is gone. When a Library holds a Package with the entry's name, the next scan re-points it to that copy.

## Content

**Category**:
The menu section a Package belongs to by the `content_type` in its manifest: Scenery, Aircraft or Other. It is worked out at every read. A card's menu section is set when the card is made and changes only when the user moves it.

**Airport**:
A single airfield, identified by its ICAO code. Several Packages can relate to the same Airport at once, including Sim-managed packages.
_Avoid_: Airfield, ICAO (as a name for the airport itself)

**ICAO code**:
The 3–5 character code that identifies an Airport: its ICAO code, or its local ident when it has none (such as `OG20`). Always written in full.
_Avoid_: code (alone), Airport code, ident

**Generic airport**:
An Airport known only from the sim's generic airport or navigation data, with no Package providing scenery for it.

**Airport scenery**:
A Scenery card with an ICAO code, on the Airports tab.

**Landscape**:
A Scenery card with no ICAO code, such as mesh, landmarks, regions or photo scenery, on the Landscapes / Other tab.
_Avoid_: Scenery (as a type), area, regional scenery

**Flight**:
The user's latest SimBrief flight plan, shown on the World Map until it is closed. There is at most one, and it is never stored.
_Avoid_: Route, plan

**Filter**:
A search term the user keeps for a menu section. A card is shown only when it answers all of the section's Filters.

**Container**:
The identity of an aircraft in the sim: the folder name under `SimObjects\Airplanes` that holds its `aircraft.cfg`. There is one Aircraft card per Container; a Package with several goes by its first by name.

**Type designator**:
The aircraft's ICAO type from `icao_type_designator` in its `aircraft.cfg`, such as `C152`. It never decides grouping.

**Livery**:
An Aircraft Package that repaints an aircraft provided by something else. It is on that aircraft's card, as are files added to the aircraft's folder and mods of a built-in aircraft; one whose aircraft isn't installed gets a card of its own.

**Duplicate copy**:
The same Package name present more than once across the Libraries. All copies are one row each on one card, which shows "Duplicates", and only the copy in use can be on: the one Community links to, else the one with the highest version, else the first by path.
