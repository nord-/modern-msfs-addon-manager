# Modern MSFS Addon Manager

The vocabulary for managing which content Microsoft Flight Simulator 2020 loads: where the packages live, how they get into the sim, and what they contain.

## Packages and cards

**Package**:
A folder with a `manifest.json`, or a GSX profile file. A folder Package is the smallest unit the sim loads, and the only thing that is itself on or off.
_Avoid_: Addon, Mod

**Card**:
The app's group of Packages that belong together, such as all Packages for one Airport or one aircraft. A Package belongs to at most one card. On the card wall it shows an image, the ICAO code and Airport name or the card's name, its creator and version, and a switch when anything on it can be switched; its Packages are listed in the card's dialog. Scenery, Aircraft and Other cards are different kinds: only Scenery cards have ICAO codes, and cards are merged only within one menu section. A Package can be split off a card onto a card of its own.
_Avoid_: Addon, bundle, group, product, tile

**Provisional card**:
The card of a Package that has no card yet, shown until a completed scan has read it. It offers on/off only and is never stored.

**Not found**:
A Package with a card whose folder is gone, whose Library folder is not there, or whose Library folder cannot be read. It keeps its card and all its user data, and shows Remove, until the user removes it.

**Built-in part**:
A part of a card that comes from the sim itself: a built-in Airport, or a Sim-managed aircraft base, livery or attached part of the card's aircraft. It is computed on every analysis, never stored, shown dimmed after the Packages in the dialog and not counted towards the card's state.

**Uses**:
A relation from one card to another it needs but doesn't contain. Not in the MVP.
_Avoid_: Contains, includes

**Mixed**:
The displayed state of a card when some of its Packages are on and others are off.
_Avoid_: Partial

## Where Packages live

**Library**:
A folder on disk the user registers for a menu section (Scenery, Aircraft or Other) as a home for Packages. Packages can sit at any depth inside it. The same folder may be registered for several menu sections; whether a Package gets a card automatically depends on whether a Library registered for its menu section holds it.
_Avoid_: Addon folder, repository, store, Library type

**Two profiles**:
The GSX status of an Airport that has two or more `.ini` profiles in the GSX folder for its ICAO code. The card's GSX pill is amber.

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
A Scenery card whose Packages belong to an Airport.

**Landscape**:
A Scenery card that belongs to no Airport, such as mesh, landmarks, regions or photo scenery.
_Avoid_: Scenery (as a type), area, regional scenery

**Container**:
The identity of an aircraft in the sim: the folder name under `SimObjects\Airplanes` that holds its `aircraft.cfg`. Aircraft cards are grouped by Container.

**Type designator**:
The aircraft's ICAO type from `icao_type_designator` in its `aircraft.cfg`, such as `C152`. It never decides grouping.

**Livery**:
An Aircraft Package that repaints an aircraft provided by another Package.

**Mod**:
A Library Package that provides a Container that a Sim-managed package, a real folder or another tool's link in Community also provides.

**Duplicate copy**:
The same Package name present more than once across the Libraries, where at most one copy can be linked into Community.
