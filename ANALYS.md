# Egen addon-hanterare för MSFS – analys

Sparad 2026-10-25. Underlag för att plocka upp bollen senare.

## Bakgrund

Rickard använder idag **MSFS Addons Linker** (bad2000, gratis, flightsim.to/addon/1572) och har tittat på **BOB Dispatcher** (bobdispatcher.com, kommersiell).

**Det Rickard gillar i Addons Linker**
- Slå av/på addons snabbt.
- Karta över installerade flygplatser **plus** MSFS inbyggda flygplatser.

**Det som saknas / stör**
- Gränssnittet är fult och krångligt.
- Ingen koppling till GSX-profiler.
- Ingen sökning efter scenery-addons man *inte* har installerat.

## Jämförelse: Addons Linker vs BOB

| | Addons Linker | BOB Dispatcher |
|---|---|---|
| Pris | Gratis (donation) | Engångsköp (SimMarket / flightsim.to) |
| MSFS 2020 | Ja (egen exe) | Ja – väljs i setup (enl. utvecklaren, se nedan) |
| MSFS 2024 | Ja (egen exe) | Ja – primärt fokus |
| Var filerna ligger | I en mapp *du* väljer och organiserar | Flyttas in i BOB:s eget bibliotek vid import |
| Av/på | Länk i Community | Länk i Community |
| Karta | Ja, inkl. teleport via SimConnect | Ja (World Map), med METAR, GSX-status, "Fly from/to here" |
| GSX-profiler | Valfri kolumn (senaste versionen) | Egen vy: With Profile / Missing / Two profiles |
| Per-flygning-aktivering | Nej (manuella presets) | Ja – SimBrief/rutt → aktiverar rätt scenery + flygplan |
| Starta sidoprogram | Nej | Ja (Launch Flow) |
| Mognad | Lång historik, ~576K nedladdningar, betyg 4,9 | Nyare |

**Lärdom från BOB-kommentar (Mingo01, okt 2026):** BOB *flyttar* addons till sitt bibliotek. Avinstallerade man BOB pekade länkarna i Community på ingenting och det såg ut som att filer var förstörda. Sedan 1.4.10 finns "Move Everything Back" (Settings → General, och erbjuds vid avinstallation). Utvecklaren bekräftar också MSFS 2020-stöd och att 1.5.7 fixade Marketplace-flygplatser för 2020.

→ **Designprincip för vår app:** flytta aldrig användarens filer implicit. Avinstallation/byte av verktyg ska aldrig kunna lämna Community trasig.

## Nuläge på Rickards maskin (inventerat 2026-10-25)

- Community: `C:\Users\ricka\AppData\Roaming\Microsoft Flight Simulator\Packages\Community` (Steam-installation av MSFS 2020).
- Addon-lager: `C:\Sim\Addons\<kategorimappar>`.

Innehåll i Community (118 poster):

| Typ | Antal | Kommentar |
|---|---|---|
| **Junction** | 95 | Addons Linker använder junctions. Flertalet pekar in i `C:\Sim\Addons\…` |
| Junction utanför `C:\Sim\Addons` | 19 av de 95 | Orbx Library (`C:\Sim\Orbx Library\msfs\…\Community\…`), FSDT Addon Manager (GSX), Neofly |
| **SymbolicLink** | 3 | SayIntentions (skapade av SayIntentions egen installer). En är **trasig**: `SayIntentions-VR-Toolbar-Plugin` |
| Riktiga mappar | 19 | Navigraph, FlyByWire installer, FSUIPC/MobiFlight-moduler, Carenado m.fl. – installerade direkt av respektive installer |
| Fil | 1 | `UNINSTALL_CARENADO_PA28R_181_MSFS2020.exe` (skräp i Community) |

Observationer:
- **Svaret på frågan: det är junctions**, inte symlinks (förutom SayIntentions tre).
- Neofly-paket och `bagolu-c152-neoflybannertow` finns **dubbelt**: både i `C:\Sim\Addons\{Tools,Aircraft}` och i `C:\Sim\Neofly\addons`, och Community pekar på Neofly-kopian.
- Appen måste alltså hantera en blandning: egna junctions, junctions skapade av andra verktyg (Orbx, FSDT), symlinks, riktiga mappar och trasiga länkar. Jämför BOB:s färgkodning: *Made outside Bob / Broken link / Bob's link / Always on / Plain folder*.
- GSX Pro-profiler: `%APPDATA%\Virtuali\GSX\MSFS\*.ini` – 33 st, namngivna `<icao>-<författare>.ini` (t.ex. `eddf-virtualFRA_GSX_VDGS.ini`, `EFHK-Epixeri.ini`). ICAO = prefix före första `-`, skiftlägesokänsligt.

## Inspiration: BOB:s gränssnitt

Skärmdumpar: `C:\Users\ricka\OneDrive\Bilder\bob\` (5 st, .webp).

1. **Flight Preparation** – rutt på mörk karta, kort per avgång/ankomst/flygplan med status (Found / Turns on / "Two copies load" / "GSX not found – Find a profile").
2. **My Content (grid)** – kort med bild, ICAO + namn, skapare, region/land, toggle. Filterflikar per typ (Airports, Scenery, Aircraft, Liveries, Utilities, Model Libraries), grupper/taggar, Enabled/Disabled, Creator/Region/Country, sök, Bulk Editor.
3. **My Content (delad vy)** – vänster: bibliotek som träd med kryssrutor; höger: faktiskt innehåll i Community med typ, version och statusfärg.
4. **World Map** – mörk karta (Mapbox), installerade flygplatser markerade, sidopanel med bild, METAR, GSX-status, toggle, "Fly From/To Here". Filter: All / On / Off / Streamed by MSFS / Not in Bob.
5. **GSX Profiles** – tabell ICAO, namn, land, skapare, parking, installerad, status (Installed / Off / Two profiles / Two sceneries / Missing) + åtgärder (sök profil).

Det som gör BOB tilltalande: mörkt, lugnt tema, generöst luftigt, tydlig statusfärg, ett vänstermenyträd, kort *eller* tabell efter behov.

### GSX-inspiration: Dave's GSX Profile Manager

flightsim.to/addon/105454 (DaveGaming, v1.0.4, gratis, källkod på GitHub, betyg 4,8). Fristående verktyg som jämför installerad flygplats-scenery med GSX Pro-profiler.

**Värt att låna**
- Hitta sim-installationen via `InstalledPackagesPath` i `UserCfg.opt`, och klara Steam-, Store-, Official-, OneStore- och StreamedPackages-layouterna.
- Läsa ICAO för Asobos inbyggda flygplatser ur paketnamnet.
- Tolka **både `.ini` och `.py`** i profilerna (stands, pushback, fordons- och passagerarvägar). Positioner som finns i båda listas en gång.
- En flygplats i flera mappar blir **en rad med "+N"**, vilket ger dubblettvarning på köpet.
- **"Profile only"-rader**, alltså profiler utan matchande scenery.
- **Dra och släpp** en profilfil för att installera den, med fråga innan något skrivs över.
- Status Installed / Missing / Ignored med filter för kontinent, land och typ, plus sök.
- Djuplänk till flightsim.to med ICAO förifylld under GSX Profiles. Det bekräftar att det **inte finns något API för nedladdning**.
- En profil-analysator på kartan som visar stands och pushback-vägar. Det är nice to have.
- Kortkommandon: F5 för att skanna om, `/` för att söka och Esc för att rensa.

**Fallgropar att undvika** (från kommentarerna)
- Scenery som inte är flygplatser (trädborttagning, statiska objekt) klassas som flygplatser. Klassa i stället utifrån **airport-poster i BGL**, inte namnet.
- Flygplatser försvinner mellan versionerna. Det kräver robust skanning och tester mot en riktig Community-mapp.
- Profiler som följer med i en scenery-mapp skannas inte. Vi ska skanna dem.
- Dolda flygplatser går inte att återställa i gränssnittet. En "Visa dolda" behövs.
- En karta som kräver en API-nyckel för att visa något. Välj kart-tiles som fungerar utan nyckel.

**Källkod och licens:** https://github.com/DaveGaming01/davesgsxprofilemanagersource. Licensen är **GPL-3.0**. Koden är skriven i TypeScript med Electron, Vite och Tailwind, plus en `worker`-del.
- Idéer, filformat och sökvägar är inte upphovsrättsskyddade och får användas fritt.
- Att kopiera eller **översätta** kod till C# räknas som ett härlett verk. Om appen sedan distribueras måste den då också vara GPL-3.0, med öppen källkod.
- Två vägar: (a) läs koden som referens och skriv egen kod, så att vi kan välja licens fritt, eller (b) licensiera vår app som GPL-3.0 och låna fritt. **Beslutat 2026-10-25: MIT, väg (a).** Daves kod används bara som referens.
- Särskilt intressant att läsa: tolkningen av GSX-profilernas `.ini` och `.py`, skanningen av `UserCfg.opt` och mapplayouterna, och regeln för ICAO i Asobos paketnamn.

## Krav (beslutade)

- **Plattform:** .NET 11 (Rickard, 2026-12-28, #54; tidigare .NET 10).
- **Repo:** https://github.com/nord-/modern-msfs-addon-manager (publikt, MIT).
- **MSFS 2020: must have.**
- **Snabb start är ett fokus.** All skanning av kataloger och BGL-filer sker på en bakgrundstråd. Gränssnittet ska gå att använda direkt.
- **Prioritering av addon-typer:** 1) **Scenery** (huvudfokus: flygplatser, karta, GSX), 2) **Aircraft**, 3) allt annat samlas under **"Övrigt"** (bibliotek, verktyg, moduler, AI-trafik osv.), med enkel av/på men ingen specialbehandling.
- **MSFS 2024: nice to have, out of scope för MVP.** (Designa så att sim-specifika delar kan bytas – sökvägar, content-format, inbyggda flygplatser.)
- **Begränsning:** MSFS 2020 läser in Community-paketen en gång vid uppstart, så av/på slår igenom först vid nästa start. Varken BOB eller Addons Linker kommer runt det. Appen bör upptäcka att simmen körs och visa "slår igenom vid nästa start" (som BOB gör). Den ska också undvika att ta bort länkar under körning, eftersom simmen kan ha filer öppna.

## Designbeslut (grilling 2026-10-25)

Termerna definieras i [GLOSSARY.md](GLOSSARY.md).

**Reviderad modell (2026-10-25, efter andra Fable-granskningen och förtydligande av Rickard):**
- **Package** är det sim:en laddar och det enda som har ett eget av/på-läge (användarens val, sparat).
- **Addon** är ett eller flera paket som hör ihop, t.ex. "EHAM Schiphol" med tre paket. Varje paket tillhör **exakt en** Addon. Addon är lövet i trädet, och paketen är egenskaper på Addonen, inte noder.
- **Catalog** är användarens egen gruppering i appen, t.ex. "Europe", och kan ligga i flera nivåer. Vid första starten speglar den Library-mapparna, men sedan är den fri från disken. Mappar med flera paket (t.ex. `SKIATHOS V1.2`) blir Catalogs.
- Av/på går på alla nivåer: Catalog (allt under), Addon (alla dess paket) och enskilt paket. Addons och Catalogs visar På, Av eller **Mixed**, uträknat från paketen. Begreppen "egen Addon", "grupperad Addon" och Partial är strukna.
- Från början blir paket som hör till samma flygplats **en Addon per flygplats**. Flygplan blir en Addon per flygplan, och allt annat ett paket per Addon. Användaren kan sedan slå ihop, dela upp och flytta fritt.
- **Uses:** en Addon kan använda en annan utan att innehålla den, t.ex. en flygplats som använder `library1v14-cbj`. Det används visas nedtonat och går inte att slå av eller på därifrån. Relationen hittas via `dependencies` eller sätts manuellt. Appen varnar när en Addon är på men något den använder är av.
- **Struktur:** Scenery (flikarna Airports, Landscapes och Other för Asset packs), Aircraft och Other. Varje flik har sitt eget katalogträd. Vyerna "Mappar/Flygplatser" är ersatta av detta.
- **Managed elsewhere** är en flagga per paket (kan sättas för ett helt Library) och skyddar länken mot alla ändringar. Vid första starten föreslås FSDT-, Orbx- och Neofly-Libraries, men inte förvalt.
- Vad ett klick gör var bestäms när gränssnittet designas, inte i specen.
- **Tröskel**: ett paket med airport-poster för fler än 10 flygplatser räknas inte som Airport scenery som standard (t.ex. World of Jetways med 897 och Nordics POI med 87), plus en undantagslista (2026-10-25).
- **Undersökningspunkt:** läser GSX Pro profiler som följer med scenery-paket? Tills vidare visas de som "medföljer scenery, ej installerad", och bara GSX-mappen räknas för Two profiles.
- Category härleds från `content_type` i manifestet och kan åsidosättas manuellt: **Scenery**, **Aircraft** eller **Other**.
- Scenery delas i flikarna **Airports**, **Landscapes** och **Other** (Asset packs), se ovan.
- Ett Package hör till en Airport om (1) en BGL-fil innehåller en airport-post för koden, (2) namnet eller titeln innehåller koden som ett eget ord, eller (3) användaren har kopplat det manuellt. Automatiska kopplingar kan tas bort. Ett paket kan höra till flera Airports. Geografisk närhet kan komma senare.
  - Exempel: `brickbybrickdesign-airport-eham-amsterdam`, `duijffmedia-airport-eham-amsterdam` och `duijffmedia-schiphol-amsterdam-mega-enhancement-lighting` hamnar alla under EHAM. Det är tre lager som kompletterar varandra, inte konkurrerar.
- Flygplats-Addonen innehåller alla paket som hör till flygplatsen (t.ex. EHAM:s tre lager).
- En Airport identifieras med sin ICAO-kod, eller med sin lokala ident när ICAO saknas (`OG20`, `U60`, `MA33`).
- **Aircraft:** en Addon per flygplan. Flygplanspaketet, dess liveries och mods ingår, och de kan slås av och på ett och ett i Addonens egenskaper. Appen varnar när en livery är på men flygplanet (ett Library-paket) är av.

**Libraries och Community**
- Ett **Library** är en rotmapp som användaren registrerar. Den skannas rekursivt, appen flyttar aldrig filer och mappstrukturen påverkar inte logiken.
- Varje post i Community klassas som Managed, External, Fixed, Ignored, Broken eller Stray.
- Sim-managed packages (i `Official`) läses men ändras aldrig. **Rättelse 2026-10-25:** mapparna direkt i Packages-roten är inga paket utan simmens WASM-cache (bara `work` och kompilerade filer, inget `manifest.json`), och de ignoreras. Från Sim-managed packages visas scenery. Flygplan därifrån går aldrig att slå av eller på, men visas som låst bas för liveries och mods.
- Av/på görs med directory junctions, som inte kräver admin.
- **Första starten:** appen hittar Community via `InstalledPackagesPath` i `UserCfg.opt` (både Steam och Store), analyserar vart befintliga junctions pekar och föreslår Libraries utifrån det. Användaren bekräftar och kan lägga till fler efter den första skanningen.
- **Duplicate copy**: samma Package i flera Libraries. Appen varnar och låter användaren välja vilken kopia som länkas. Förvalt är den som Community redan pekar på.

**State och avstämning**
- Hybridmodell: appen har eget state men stämmer av mot Community vid start. Vid avvikelse visas en synk-dialog där riktningen väljs per rad, och det finns knappar för att välja samma riktning för alla. "Behåll Community" är förvalt. (Ersatt 2026-11-09: Community vinner alltid och tas in utan dialog, se "Efter Rickards kontroll av 5b".)
- Användardata (Libraries, Addons, kopplingar, dolda objekt, åsidosatta kategorier) sparas som JSON i `%APPDATA%`. Skanningscachen (paket, flygplatser, thumbnails) sparas i SQLite i `%LOCALAPPDATA%`.

**Varningar**
- Bara **Duplicate package** varnas, alltså samma paket både i Community och i `Official`. (ESGG/ESSA i Packages-roten var ett felaktigt exempel, se rättelsen ovan.) Plus Duplicate copy och livery utan flygplan, enligt ovan.
- Flera paket som hör till samma Airport visas neutralt ("3 paket"). Ett paket som ersätter eller patchar officiell scenery visas som "ersätter inbyggd", utan varning. Det känns igen på `dependencies` eller på filöverlapp i `layout.json`.

**Prestanda och bakgrundsarbete**
- Senast sparat läge visas direkt vid start. Avstämningen mot Community körs först i bakgrunden, därefter BGL-skanningen. Gränssnittet uppdateras efter hand.
- Skanningen är inkrementell och bygger på sökväg och tidsstämpel eller storlek på `manifest.json` och `layout.json`. Full omskanning görs med F5.
- Första skanningen sker i ordningen Community → Libraries → Sim-managed packages, med förloppsindikator.
- Av/på fungerar alltid, även under skanning.
- Community och alla Libraries bevakas, och berörda paket skannas om i bakgrunden.
- Medan MSFS körs köas alla ändringar och visas som "väntar". De verkställs automatiskt när sim:en stängs.

**Karta, GSX och sök**
- Kartan visar som standard flygplatser med riktig scenery, alltså Addons plus Asobos handgjorda. "Visa alla flygplatser" tar fram de generiska, med klustring.
- GSX: status per Airport (Installed / Missing / Two profiles) plus Profile only. Profiler läses från `%APPDATA%\Virtuali\GSX\MSFS` och från scenery-mappar med egna profiler. Profiler installeras med dra och släpp, och det finns en djuplänk till flightsim.to för profiler som saknas. Status visas bara för Airports med riktig scenery.
- Sök efter scenery som inte är installerad: djuplänkar till flightsim.to och SimMarket som konfigurerbara URL-mallar.
- Thumbnails tas från paketets egna filer, med platshållare per typ som reserv.

**Teknik och leverans**
- C# / .NET 11, WPF + WPF-UI, karta med WebView2 + Leaflet och tiles utan API-nyckel.
- Gränssnittet är **bara på engelska**, utan stöd för flera språk.
- **Bara mörkt tema.**
- Distribueras som **framework-dependent single-file exe** via GitHub Releases. .NET 11 Desktop Runtime följer inte med. Saknas den visar .NET:s egen startfil en dialog med länk till nedladdning från Microsoft. Appen visar en notis när det finns en ny release, men uppdaterar sig inte automatiskt.

**Utanför MVP:n**
- MSFS 2024 (men sim-specifika delar ska gå att byta).
- Presets.
- Aktivering per flygning (à la BOB och SimBrief).
- Installation från zip-arkiv.
- Daves profilanalysator på kartan.
- Geografisk koppling av scenery till Airport.
- Sök med fler butiker än flightsim.to och SimMarket.

## Beslut för plan 2, Content scan (grilling 2026-10-26)

- **SQLite:** `Microsoft.Data.Sqlite` med rå SQL, utan EF Core eller Dapper. Schemat har ett versionsnummer. Stämmer det inte raderas cachen och allt skannas om. Single-file-verifieringen hör till plan 6.
- **BGL-fixtures:** syntetiska BGL-filer som byggs i kod (`BglBuilder`), med **riktiga filer som förlaga** (Rickard). Ett CLI-kommando `bgl-dump` skriver ut strukturen hos riktiga filer som JSON, utan råa bytes. Dumparna checkas in, och ett test kontrollerar att byggaren ger samma struktur. Förlagor: en BGL ur `fs-base-genericairports`, `brickbybrickdesign-airport-eham-amsterdam`, sltcreations `YALR1`, en läsbar `asobo-airport-*` och `asobo-airport-lfcs-saucats`. Riktiga filer testas dessutom i ett opt-in-integrationstest.
- **Asset pack-testet** bestäms i plan 3, eftersom det hänger på Uses. Plan 2 sparar vilka BGL-sektionstyper varje Package har.
- **Collision report:** en ren lista med generic Airport codes exporteras från Rickards installation och checkas in. Koder är fakta, inga sim-filer, så testet kan köras i CI.
- **Fixture-utökning:** fakta per Package (airport records, om BGL finns, containers, `base_container`, `isAirTraffic`, `SimObjects`-sökvägar ur `layout.json`) för Library, Community och Sim-managed packages. Exporten görs med CLI-kommandot `export-content`, som använder plan 2:s egna läsare.
- **Två manuella steg i planen**, eftersom simmen inte finns på utvecklingsdatorn: tidigt `bgl-dump`, sent `export-content` plus listan med generic codes.
- **Category:** discovery sätter en preliminär Category från `content_type` (BGL-förekomst läses ur `layout.json`). Content-passet ger den slutliga, med `isAirTraffic`.
- **Användardata:** plan 2 äger det som rör enskilda Packages: manuella och borttagna Airport-länkar, opt-in-paket, tröskel, exclusion list och stop-list. Category-override per Addon hör till plan 3.
- **Thumbnails:** plan 2 sparar bara sökvägen. GSX-profiler läses i plan 4.
- **Glossary:** nya termer **Airport code**, **Generic airport** och **Mod**.
- **Prestanda:** en inkrementell skanning utan ändringar ska ta under 2 sekunder på Rickards maskin, mätt i opt-in-testet. Första fullskanningen har inget mål, bara synlig progress.
- **Antaganden i plan 2 (godkända 2026-10-26):**
  - Härledda resultat (länkar, Airports, aircraft-grupper, antal records) räknas om från cachade fakta och cachas inte (C6); spec 11 uppdateras i Task 14.
  - Regel 2 (token i namn/titel) gäller bara Packages som inte är Sim-managed. Sim-managed Packages utan records använder package-name-regeln (Task 10).
  - `layout.json`-överlappet som signal för Replaces built-in utgår. Dependency-signalen behålls (Task 11).
  - De generiska koderna från beslutet "Collision report" ligger i content-fixturen (en kompakt `codes`-array per exkluderat Package), inte i en separat fil (Task 19).
  - Records från Packages som exkluderas av ett mönster (voloport, neofly, points of interest) ignoreras överallt: inga Airports på kartan och inga kända koder för token-regeln. Records som bara exkluderas av tröskeln ger fortfarande koder, namn och positioner (C4).
  - `OptedIn`, manuella länkar och borttagna länkar gäller även Sim-managed Packages (C5, spec 6.5). Rickard beslutade 2026-10-26: ett Marketplace-flygplats vars BGL:er är krypterade och vars namn saknar `-airport-<kod>` kan länkas för hand, så kartan visar den som inbyggd och ett Library-Package på samma Airport flaggas Replaces built-in.
  - Inaktiva Duplicate-kopior analyseras som aktiva. Plan 3 visar bara den aktiva kopian (C8).
  - Ett krypterat flygplan (`.fsarchive`, ingen `aircraft.cfg`) ger sin container i alla källor, inte bara Sim-managed (Task 12, spec 6.6).
  - Exclusion list och stop-list lagras som användarens tillägg och borttagningar ovanpå inbyggda standardvärden, så nya standardvärden i en senare release når befintliga användare (Task 9).
  - En anropares avbrott stoppar bara dess egen väntan. En delad skanning avbryts först när tjänsten avvecklas (Task 17).
  - Ett Library på en onåbar disk behåller sitt cachade innehåll, så Airport-länkarna försvinner inte medan det är offline (Task 15).
  - En låst cache (andra instansen) gör att cache-instansen kör i minnet resten av sessionen i stället för att misslyckas (Task 14).
  - `isAirTraffic=1` gör ett Package till Other oavsett `content_type` (spec 6.4, Task 2).
  - En External-post skannas under postens namn, det namn simmen laddar den under. En som pekar in i en registrerad Library-kopia skannas en gång, som den Library-kopian (Task 16).
  - `ContentWatcher` får en separat `CommunityChanged`-signal nu. Att reagera på den (spec 7.4 körtidsändringar, egna ändringar undertryckta enligt spec 12) hör till plan 5 (Task 18).
  - Ett Library som saknas när watchern startar bevakas inte förrän plan 5 återskapar watchern efter nästa skanning (Task 18).
  - Package-name-regeln för krypterade officiella flygplatser länkar bara kända koder, så ett Sim-managed namn skapar aldrig en Airport utan namn (Task 10).
  - Real scenery räknar länkar från Packages som inte är exkluderade, plus manuella länkar (Task 11, spec 6.5).
  - Airport-namn som är lokaliseringsnycklar (`TT:…`) räknas som inget namn, så ett vanligt namn från en annan record vinner och en Airport med bara nyckel visar sin kod. Rickard beslutade 2026-10-26 (alternativ C): visar Task 4:s dumpar `TT:`-namn läggs en extra task till som löser dem via `en-US.locPak` före Task 6 (Task 4 och 11).
  - **Lokaliseringsnycklar löses (Task 6a, Rickard 2026-10-26, alternativ C, issue #8):** `TT:`-namn löses via `<Official>\fs-base-genericairports\en-US.locPak` (exakt nyckel, annars koden i nyckeln); en olöst nyckel räknas som inget namn. Fakta från Rickards maskin: `TT:`-namn finns bara i Official Asobo/fs-paket (42 av 106 flygplatspaket), aldrig i Microsoft-paket eller Library; nyckeln skrivs utan `TT:` i locPak-filen; alla 42 observerade nycklar finns i filen (41 exakt, `TT:AIRPORT.CYTZ.name` saknar regiondel och löses via koden mot `AIRPORT0D.CYTZ.name` = `Toronto/City Centre`); filen är 5,7 MB, UTF-8 utan BOM, JSON `{ "LocalisationPackage": { "Language", "Strings": { nyckel: värde } } }` med `\/`-escapes och råa icke-ASCII-tecken; nycklarna har formen `AIRPORT<rr>.<KOD>.<fält>` (`rr` = `0D`, `EK`, `LR`, `SZ`; fält = `name`, `city`, `state`), 43 387 flygplatser, ingen kod under två regioner, inga tomma namn, en nyckel med gemener (`WIEb`). Bara `.name` läses; filen läses lazy en gång per instans.
  - Cachade resultat vid start kommer från själva skanningen (`ScanCallbacks.OnCached`, före discovery), så cachen läses en gång per körning och av en anropare (Task 17).
  - `scan` listar Sim-managed Scenery-Packages utan länk som saknar BGL eller har en oläsbar (krypterade flygplatser som package-name-regeln missade). Task 21 noterar dem i PR:en så de kan länkas för hand när plan 5 har UI:t.
  - Liveries vars flygplan inte är installerat får ändå en grupp, så plan 3 kan varna "Livery without aircraft" (Task 12).
  - Ett Package som ger flera containers ligger i varje grupp. Plan 3 väljer den alfabetiskt första (spec 6.6).
  - Plan 3 äger Asset pack-testet. Plan 2 tillhandahåller `BglSectionTypes` (beslutet "Asset pack-testet").
  - **FSDT:s mapp föreslås aldrig som Library (Rickard 2026-10-27, issue #9):** `…\FSDT Addon Manager\MSFS` innehåller ett backup-träd med 15 000 mappar utan `manifest.json` (`fsdreamteam-gsx-world-of-jetways-2020_backup`) som gjorde varje skanning 2+ s, och FSDT:s Addon Manager skapar och äger sina egna Community-junctions. En junction vars mål ligger under den mappen ger därför inget Library-förslag alls (varken verktygsrot eller steg 2); posterna förblir External. Orbx och Neofly är fortsatt verktygsrötter. `LibraryScanner.Walk` är oförändrad.
  - **Fast storlek för airport-records: bara `0x44` (Rickard 2026-10-27, PR #10):** `BglFile.FindAirportFixedSize` provar inte längre `0x38`, `0x3C`, `0x48` och `0x4C`. Mätt på sim-maskinen över 10 551 BGL-filer (4 oläsbara) och 81 521 airport-records: alla har en ren väg från `0x44` (80 491 bara `0x44`, resten även en eller flera av de andra storlekarna), och barnet vid `0x44` är alltid en riktig record (`0x19` i 80 361 fall, `0x33` i 1 160). De andra storlekarna går bara rent av en slump (1 030 records; "första barnet" där är skräp). "Välj den minsta" hade valt `0x38`/`0x3C` för 1 009 records och tappat deras namn, bland annat `asobo-airport-vnlk-lukla` och `asobo-airport-lflj-courchevel`. En hypotetisk fil med annan storlek ger nu ingen record-layout i stället för ett felaktigt val; `AirportRecordReader.ReadName` ger då inget namn, men kod och position påverkas inte.
  - **Samma-namn-regeln i aircraft-grupper gäller bara Community-kopior (Rickard 2026-10-27, PR #10):** en Community-kopia (External-junction) med samma namn som en Library-leverantör är samma Package och ingen låst bas (10481a6, Neofly). En Sim-managed leverantör är alltid en låst bas, även när ett Library-Package har samma namn; Library-kopian visas då som Mod av den, och hur det visas överlåts till plan 3. På Rickards maskin delar inget Library- eller Community-Package namn med ett Sim-managed (mätt i `rickard-content.json`), så fallet är hypotetiskt här; Neofly-dubbletterna i `C:\Spel\Addons` är borttagna.

## Beslut för gränssnitt och Addons (designsession 2026-10-28)

Rickard stoppade skrivandet av plan 3: gränssnittet styr modellen, och specen hade skjutit interaktionsdesignen till plan 5. Besluten nedan ersätter Catalog-modellen och Library-förslaget. Specen är uppdaterad (6.1, 6.3–6.7, 7.1, 8, 10, 11, 17).

- **Princip:** automatiken föreslår, användaren bestämmer. Allt automatiskt går att överstyra på kortet, och överstyrningen gäller alltid.
- **Navigation:** vänstermeny Scenery, Aircraft och Other, med Settings fäst längst ner. Flikar: Scenery → Airports | Landscapes | Assets; Aircraft → Aircraft | Instruments | Other; Other har inga flikar. Menyval i kategorinamn, flikar i plural ("Aircraft" är redan plural på engelska).
- **Kort:** en Addon visas som ett stort kort med bilden överst, kod och namn (flygplatser) eller Addonens namn. Ingen switch på väggen; ett trafikljus i högra hörnet (rött av, gult blandat, grönt på, grått med lås när inget går att slå om). Väntande ändringar visar "Next sim start". Klick öppnar en dialog (Esc, ✕ eller klick utanför stänger) med en knapp för allt och en switch per paket. Möjlighet att växla kortlayout hamnar under Later. Ersatt av plan 5e: kortet har en switch, se "Beslut för plan 5e".
- **Catalogs utgår.** Mapparna mellan Library-roten och paketet blir **taggar** (en mapp med ett enda paket och verktygslayouter som `…\<produkt>\Community\` ger ingen tagg). Filter, sök och redigering av taggar hamnar under Later.
- **Library-typer:** ett Library har en eller flera typer (Scenery, Aircraft, Other). Appen skannar alltid allt; innehållet avgör menyvalet och Library-typen avgör om paketet visas där. Rickard: "Typen av addon styr alltid om den syns eller inte." Paket vars Library saknar typen listas under Settings → Not shown med en genväg för att lägga till typen.
- **Första start:** användaren lägger till Libraries själv med typ; inga förslag. Junction-analysen visar bara täckningen ("87 of 95 links covered"). Rickard organiserar själv per typ (`C:\Sim\Addons\Scenery`, `C:\Sim\Addons\Aircraft`), men förslag fungerar dåligt för den som har allt i en mapp.
- **Inbyggt visas som kort bara när användaren har ett tillägg för det:** ett paket som ersätter flygplatsen, en livery eller mod, eller en GSX-profil ("En GSX-profil är också en sorts addon"). Annars syns inbyggda flygplatser bara på kartan.
- **Kort per flygplats** (EHAM med tre paket = ett kort). Ett paket med flera flygplatskoder går till den kod som står som eget ord i namnet; annars eget kort med "(several)". Exempel: `sltcreations-airport-yq05-mount-mulligan` har YQ05 och YMUZ (Mount Mulligan Lodge) och blir YQ05; `asf-mission-demo` (FEFA, FEGK) blir "(several)". `tag21-airport-ybas-alice-springs` har två YBAS-poster men bara en kod.
- **Landscapes och Assets:** ett kort per paket; manuell sammanslagning.
- **Aircraft:** ett kort per flygplan med liveries och mods inuti. `content_type: INSTRUMENTS` → fliken Instruments (`pms50-instrument-gtn750-pro`, `sky4sim-os`); Navigraph-avioniken är `MISC` och innehåller navdata, inte instrument, så den hamnar under Other. Aircraft-paket utan flygplan stannar under Aircraft → Other.
- **Asset pack-testet:** inga BGL-sektioner med placerade objekt (`0x25`) eller terräng (`0x65`). Ger fem paket på Rickards maskin; `human-library-animated` flyttas för hand till Assets.
- **`isAirTraffic=1` → Other**, även `apronlife-jetway-helper` (jetbryggor placeras som trafik i MSFS). Rickard: hjälparen passar bäst under Other.
- **Dra och släpp:** kort på kort slår ihop (målet vinner: namn, bild, kod, flik); kort på flik eller menyval flyttar; "Move out" i dialogen delar upp. Alla kort kan slås ihop, även två flygplatskort och inbyggda kort.
- **Redigerbart i dialogen, med direktsparning:** namn, bild (ett pakets thumbnail eller en egen fil; bara sökvägen sparas) och ICAO. Alla koder med giltigt format accepteras; en okänd kod ger ingen kartmarkör (position hamnar under Later). ~~En kod som redan har ett kort slår ihop korten.~~ Ersatt 2026-10-29: att skriva en ICAO-kod slår aldrig ihop kort (se kortmodellen nedan).
- **Kartan** är en vyväxling `Cards | Map` på Scenery → Airports.
- **GSX** visas på kort och i dialogen; GSX-tabellen utgår. Installation med dra och släpp och av/på för profiler hamnar under Later.
- **Community-vyn** ligger under Settings; trasiga länkar och lösa filer visas i en banner.
- **Uses**, inklusive varningen "Used Addon off", hamnar under Later. Hide/Show hidden och Delete from disk likaså.
- **Lagring (ersatt 2026-10-29 av en SQLite-fil, se kortmodellen nedan):** användardatan stannar i JSON (`userdata.json`), skild från SQLite-cachen. Rickard utmanade beslutet; argumenten: sökningen körs ändå i minnet mot härledda data (C6), datamängden är liten, JSON går att läsa och rädda för hand, och cachen raderas vid formatbyte. Den enda verkliga vinsten med SQLite, låsning mellan två instanser, löses med en mutex: appen tillåter en instans åt gången.
- **Managed elsewhere utgår ur MVP:n** (spec-granskning runda 3). Rickard: "jag lägger aldrig till ett lib hos oss som är 'Managed elsewhere'? Vad skulle syftet vara för mig att lägga till `C:\Sim\Addons\Neofly` om jag inte har för avsikt att hantera de Addons:en i den här appen?" Allt i en registrerad Library går att slå av och på, även `C:\Sim\Orbx` där Orbx Central laddar ner och skapar egna junctions. Rickard: "Vill jag stänga av en flygplats från `C:\Sim\Orbx`, t.ex. 'ESGG', så kan jag göra det från antingen vår app eller från OrbX." Orbx ändringar fångas av avstämningen mot Community. Mappar som inte registreras (FSDT, Neofly) är External och visas låsta. Ersätter flaggan i designbesluten 2026-10-25.
- **Nästlade Libraries är tillåtna:** innehållet avgör menyn och typen bara synligheten, så ett paket får typerna från alla Libraries det ligger i.
- **Ny färdplan:** plan 3 = Addons (kort, Library-typer och synlighet, flikar, taggar, dina ändringar, trafikljus, varningar, mutex, CLI `addons` med ett ready-for-human-issue); plan 4 = GSX (läsa, status, profil-kort); plan 5 = WPF-appen enligt denna design; plan 6 = karta och release.

## Beslut för plan 3 (2026-10-28)

Val som gjordes när plan 3 (Addons) skrevs och implementerades. Specen är uppdaterad där valen ändrar den (avsnitt 6.1, 6.4, 7.1, 7.4 och 16).

- **Library-typer (ersatt 2026-10-29 av en SQLite-fil och sektioner per Library, se kortmodellen nedan)** lagras på `LibraryRoot` som en lista av `Category`. En gammal `userdata.json` laddas med alla tre typerna och Managed elsewhere-medlemmarna ignoreras, så ingen migrering och ingen schemaändring behövs. Det är säkert eftersom inget släppt hittills skriver `userdata.json` (CLI:t sparar aldrig och appen finns inte än).
- **En sammanslagning fäster målets utseende men är inte en flytt:** synligheten följer fortfarande Libraries typer om inte användaren flyttat kortet (`Overrides.Moved`, som sätts av Move, flytten från Not shown och när en kod skrivs in).
- **Ett Package med någon oläsbar BGL** faller på Asset pack-testet och startar i Landscapes (krypterad scenery kan placera objekt).
- **Ett Library-Package som länkas till en annan kopia** än den lagrade aktiva kopian ger en `LinkRetargeted`-rad i synkdialogen vid registrering, i stället för att tyst behålla eller skriva över.
- **Namn som hålls av en Fixed- eller External-post** förblir `RejectReason.NameTaken` i `LinkPlanner`; kortet kallar det låst. `RejectReason.Locked` är borttagen.
- **En Library-länk som ett annat verktyg ändrar** i ett registrerat Library ger nu en vanlig synkrad (Managed elsewhere följde den tyst förut).
- **`LinkCoverage`** räknar FSDT:s junctions som "inte räknade" tillsammans med symlänkar och trasiga länkar. På Rickards maskin: 87 av 91 täckta med `C:\Sim\Addons` och `C:\Sim\Orbx Library\msfs`, 7 inte räknade.
- **`RegisterLibrary`** adopterar via "har en kopia under Librarys sökväg" och hoppar över väntande Packages; `UnregisterLibrary` ändrar bara listan. (Ersatt av 5d, 2026-12-06: `RegisterLibrary` ändrar bara listan; adoptionen sker vid nästa körnings `Start`.)
- **Synkdialogens självkontroll** hoppar över ett Package vars namn en Fixed- eller External-post håller (det är låst och räknas som av), så avregistrering av ett Library vars Package har en kopia någon annanstans ger ingen rad.
- **Att skriva eller rensa en kod** markerar kortet `CodeEdited`, vilket räknas som rört, så en omskanning förankrar aldrig ett kort vars kod användaren redigerat. En bildöverstyrning ensam rör inte kortet (spec 11 listar flyttat, sammanslaget, omdöpt, fått kod).
- **Två orörda kort som skulle få samma kod** får ingen av dem; användaren slår ihop dem.
- **Ett Package vars lagrade kopia är offline** visas som Offline även när en annan kopia är nåbar, i linje med apply-vägen.
- **Ett försvunnet Fixed- eller External-Package** blir kvar som Missing i sin Addons dialog; ett som inte låg i någon Addon försvinner.
- **En länk in i ett onåbart Library** vars Package ingen slutförd skanning har sett (disken försvann under första skanningen) får inget kort. Settings → Community listar den som Offline, och den får sitt kort när disken är tillbaka och en skanning slutförts (Rickard, 2026-10-28).
- **"Grouping cards…"** räknar provisoriska kort bara tills en skanning slutförts; Packages som en slutförd skanning inte kunde läsa nämns i bannern i stället och förblir provisoriska.
- **En synkrad för ett namn som en Fixed- eller External-post nu håller** erbjuder bara Keep Community.
- **Aktiv kopia kan inte ändras** medan en Fixed- eller External-post håller Packagets namn (apply-vägen avvisar det som NameTaken).
- **Minnet av ett Packages senaste fakta** (`UserState.LastSeen`) skrivs efter varje slutförd skanning, för varje hittat Package, även Community-Packages.
- **Aircraft-gruppering:** Providers, Mods och låsta baser går samman via delade containrar. En Livery eller ett Attached Package vars container hålls av en Provider-, Mod- eller låst-bas-grupp går med i gruppen för den första sådana containern (efter namn) och bidrar inte med egna containrar; först när ingen av dess containrar hålls bildar de en egen grupp. Ett liverypaket som täcker två flygplan slår alltså aldrig ihop dem, och en livery vars container ingen levererar förankras inte förrän en leverantör dyker upp. En grupps anchor är alla dess containrar sorterade efter namn.
- **Minnet av ett Packages senaste fakta** sparar också namnen på dess flygplatskoder, så ett kort vars Airport-Package är Missing behåller sitt namn ("EHAM Schiphol").
- **Ett nytt Package som går med i en befintlig Addon** läggs sist bland dess Packages; den lagrade ordningen ordnas aldrig om.
- **"(several)" och länkade koder** beräknas, de lagras inte.
- **Ett kort vars Airport är okänd** får namn efter sitt första Package, inte efter sin kod.
- **Ett provisoriskt kort** är kortet för ett Package som ligger i ingen Addon, inte ett eget begrepp i lagringen. Det följer samma synlighetsregel som lagrade kort (det kan vara Not shown) och visar länkade koder och "(several)" som andra kort.
- **Inbyggda flygplatsdelar** fäster bara vid ett befintligt kort; beräknade (GSX) kort hör till plan 4.
- **`addons` (heter `cards` sedan 2026-10-30, se plan 3b nedan)** adopterar Community i minnet när ingen snapshot finns, så det visar på/av på en maskin där appen aldrig körts, och sparar ingenting.
- **Inget CLI-testprojekt:** `--library`-parsern bor i Infrastructure (`LibraryArgument`) och enhetstestas där; Task 20 kör den också med typer.
- **Brädets analys** byggs om med de aktuella länkinställningarna efter en kodändring (`BoardInput.Reanalyze`) i stället för att vänta på nästa skanning.
- **Spec 6.4 kallar `navigraph-navdata` och `navigraph-navdata-base` External-poster;** på Rickards maskin är de riktiga mappar i Community (Fixed). Båda är låsta på samma sätt, så kortväggen påverkas inte.
- **Implementationen körs på branchen `feat/addons`** (avgrenad från planbranchen), så plancommitsen följer med i implementations-PR:en.
- **Kort med samma titel (2026-10-29, sim-körningen i #15):** två synliga kort kan få samma namn (två "My Company Aerial", två "Windy Things Library") och skiljs då bara åt av taggar. Rickard valde att plan 5 löser det i kortväggen: när titlar krockar visar kortet även paketnamnet (t.ex. som undertitel). Core ändras inte i plan 3.

## Beslut för kortmodellen (2026-10-29)

Granskningen av PR #16 visade att sammanslagning byggde på ankarlistor som växer och matchar värden (en ICAO-kod som skrevs in slog ihop korten). Rickard: "vi kan inte bygga ett stabilt hus på en skakig grund." Modellen byggs om i samma PR. Specen är uppdaterad (6.1–6.7, 7.1, 8, 10, 11, 13, 16, 17) och GLOSSARY.md likaså.

- **Card och Package:** Card är gruppen och lagras med id, sektion, flik, ICAO-koder (bara Scenery) och användarens namn och bild. Package är mappen (eller en GSX-profil) och har en FK till sitt kort. Termen Addon utgår. Rickard: "Varför inte ha en Card-entitet som har en typ … Varje paket … måste ha en Card-entitet som förälder för att synas."
- **Scenery-, Aircraft- och Other-kort är olika sorter.** Bara Scenery-kort har ICAO-kod. Rickard: "Other-kort har inte samma metadata som Scenery-kort eller Aircraft-kort har, så ICAO ska inte gå att sätta på varken ett Other- eller Aircraft-kort."
- **Sammanslagning sker bara med dra och släpp,** inom samma sektion och flik. Målet behåller namn, bild och flik; det dragna kortets paket flyttas och det tomma kortet tas bort. En ICAO-kod som ett annat kort redan har avvisas i ICAO-kod-fältet, den slår aldrig ihop. ~~Efter att EHRD slagits ihop med EHAM får ett senare EHRD-paket ett eget kort.~~ Ersatt i spec-granskning runda 2: målet får även det dragna kortets ICAO-koder, så ett senare EHRD-paket går till det sammanslagna kortet. Rickard: "beslutet från avsnitt 1 togs innan vi bestämde att ett kort kan ha flera koder." Ersätter "En kod som redan har ett kort slår ihop korten" i designbesluten 2026-10-28.
- **Flytt till en annan sektion** gör kortet till den sektionens sort, och det hamnar på fliken som reglerna ger där. Ett kort som lämnar Scenery förlorar sina ICAO-koder. Paketen behåller sin egen sektion.
- **Ett pakets sektion låses** när en fullständig skanning har läst det. Kort skapas aldrig från den snabba skanningen. Rickard: "Vi ska aldrig lägga till nya paket baserat på den snabba skanningen."
- **Libraries hör till en sektion,** inte tvärtom. Rickard: "ett Library kan aldrig ha en typ, det är åt fel håll. Scenery t.ex. kan ha flera Libraries (rot-sökvägar)." En sektions Libraries avgör bara om ett paket får ett kort automatiskt; övriga listas under Not shown. Ett befintligt kort syns alltid. En varning när ett Library tas bort från en sektion hamnar under Later.
- **Scenery:** paket med samma enda ICAO-kod delar kort. Ett paket med flera ICAO-koder får alltid ett "(several)"-kort som listar alla, och namnet tas från manifestets titel (`sltcreations-airport-yq05-mount-mulligan` → "YQ05 Mount Mulligan" med YQ05 och YMUZ). Token-regeln som valde en ICAO-kod och linked codes utgår. Ett nytt paket går till kortet med exakt samma ICAO-koder.
- **Aircraft grupperas på Container.** `icao_type_designator` läses ur `aircraft.cfg` och visas som tagg på kortet. Rickard: "vi ska fortfarande läsa ur icao_type_designator, men flygplanen grupperas på container." Liveries följer `base_container`.
- **Other** grupperas aldrig automatiskt.
- **En GSX-profil är ett paket.** Rickard: "GSX-profil är som vilket annat paket som helst … På samma sätt ska vi göra för GSX, och skapa ett Airport-kort." Beräknade kort utgår.
- **Kartan** tar markörerna från paketens flygplatsposter, oavsett vilken sektion kortet ligger i. Rickard: "är det en flygplats enligt paketets data så ska den visas upp på kartan."
- **Not found (alternativ B):** användaren avgör vad som tas bort. Ett paket vars Library svarar men vars mapp är borta stannar på kortet med all sin data och får varningen Not found; knappen Remove glömmer det. Rickard: "I fallet med 'EHAM 1.3' -> 'EHAM 1.5' skulle jag tappa all customization för EHAM med A. Med B ligger kortet kvar och skanningen upptäcker 'EHAM 1.5' … Avinstallerar jag 'EHAM 1.3' så får jag ett kort med ett paket som har en sökväg som inte finns längre --> varning." Massborttagning hamnar under Later.
- **Library not found:** svarar inte roten alls ändras ingenting, och bannern säger det. Ett läsfel under skanningen ger ett oläsbart paket, aldrig Not found. Offline- och Missing-maskineriet per paket från plan 3 (som Kjell lade till på eget initiativ i spec-granskningen) ersätts av detta.
- **Lagring i en SQLite-fil:** `%LOCALAPPDATA%\ModernMsfsAddonManager\userdata.db` med användartabeller och cachetabeller, var för sig versionerade. Rickard: "Nu börjar vi bygga relationer mellan entiteter, med FK:s i databasen" och "Allt i samma db-fil." En ny cacheversion bygger bara om cachetabellerna. Ersätter lagringsbeslutet i designbesluten 2026-10-28 och spec 11:s "User data never lives in the cache file". Ingen flytt från `userdata.json` behövs, eftersom ingen sådan fil finns.
- **CLI:t är inte en del av produkten,** utan ett utvecklarverktyg för fixturexport och kontroll mot den riktiga maskinen.
- **Ett paket utan exakt träff** går till det äldsta kortet vars ICAO-koder innehåller alla paketets ICAO-koder (spec-granskning runda 1 för en ICAO-kod, utvidgat i runda 2 till flera; Rickard valde A båda gångerna). En uppdatering med en ICAO-kod som inget kort har får ett nytt kort, och dubbletten försvinner för gott när användaren drar ihop den eftersom sammanslagningen tar med ICAO-koderna. Annars skulle "OrbX EHAM 1.5" få ett nytt kort så fort användaren lagt till EHRD på EHAM-kortet. Följd: ett paket med bara YQ05 går till "(several)"-kortet när inget YQ05-kort finns.
- **Ett paket som håller på att installeras lämnas i fred** (spec-granskning runda 1, Rickard valde A): kort skapas, och sektionen låses, först när paketets mapp varit orörd några sekunder efter den senaste ändringen bevakarna såg. En uppackning kan skriva `manifest.json` före BGL-filerna, och en skanning däremellan skulle låsa ett Scenery-paket som Other.

## Beslut för plan 3b (2026-10-30)

Plan 3b bygger kortmodellen. Besluten nedan ska Rickard kontrollera.

- **Tystnadstid:** 10 sekunder (`ContentScanner.QuietPeriod`). Ett paket som skrevs medan mappen inte var orörd cachas inte och får varken sektion eller kort förrän en senare körning läser det i lugn och ro.
- **Låst fil under en skanning** gör att körningen misslyckas med `UserDataLockedException`. Nästa bevakarhändelse, schemalagda omskanning eller F5 återupptar inkrementellt, och det är så skanningen "pausar".
- **Migreringskopior** heter `userdata.v<från>-<yyyyMMddHHmmss>.db.bak`, så en omförsökt migrering skriver aldrig över en tidigare kopia.
- **`SqliteUserStateStore.Save`** skriver om alla användarrader i en transaktion (några hundra rader), utan diffning per rad.
- **Utvecklar-CLI:t:** kommandot `addons` heter nu `cards` och skriver ut kortväggen. Det öppnar databasen med `CacheOnly`, sparar ingenting och lagrar aldrig sektioner, så paket utan lagrad sektion läses om vid varje körning av `scan` och `cards`.
- **GSX-profiler** placeras och lagras som paket här, från en `GsxProfile`-lista som läsaren i plan 4 levererar. Nya profiler i en skanning grupperas med nya mappaket från samma skanning på mängden ICAO-koder (ett nytt EHAM-scenery och en ny `eham.ini` ger ett kort).
- **Provisoriska kort** listas efter flikens lagrade kort, sorterade på paketnamn.
- **Ett paket under en mapp som upptäckten inte kunde läsa** visas som Unreadable på sitt kort (reglaget avstängt, går inte att ta bort, nämns i bannern), aldrig som Not found.
- **"Kort som har ICAO-koderna först, kort som täcker dem genom borttagningar sedan"** (spec 6.5, Rickard 2026-10-29) gäller även exakt träff, inte bara inklusionsmatchningen: ett EHAM-paket går till kortet som har EHAM före ett äldre kort där användaren tagit bort EHAM.
- **Aircraft-kort:** ett paket går först till det äldsta kortet där ett paket tillhandahåller eller är låst bas för en delad Container, och först därefter till ett kort som bara målar om eller kopplas till den. Spec 6.6: en livery för flera flygplan slår aldrig ihop kort.
- **Inbyggda flygplansdelar** visas på kort vars paket tillhandahåller, målar om eller kopplas till Containern (spec 6.4).
- **Behörighet för en menysektion** är unionen av alla kopiors Libraries.
- **En GSX-profil som redan ligger på ett kort** förblir ett paket även när dess ICAO-kod på tre tecken inte längre är känd.
- **Memo-enum lagras som namn.** Ett okänt namn eller ett tal räknas som skada.
- **Plan 4 måste sätta `GsxFolderFound` till true** när GSX inte är installerat, annars visas bannern "GSX folder missing" för evigt. (Ersatt 2026-10-30 av D3 nedan.)

## Beslut för plan 4, GSX (2026-10-30)

Plan 4 matar GSX-profiler in i kortmodellen. Besluten D1–D10 står i [`docs/superpowers/plans/2026-10-30-04-gsx.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/6ec07a8fd68ef6feb773b43d6e34490c6c29c04b/docs/superpowers/plans/2026-10-30-04-gsx.md); de som ändrar spec eller en tidigare anteckning:

- **D2:** GSX-mappen cachas inte. Den läses vid varje skanningskörning och vid start (cirka 40 småfiler). Medföljande profiler cachas som ett faktum om sitt paket (`PackageContent.GsxFiles`, cacheversion 4). Varje board, även startboardet i `ScanCallbacks.OnCached`, måste få `WithGsx(...)`, annars visas alla lagrade profiler som Not found tills första körningen är klar (plan 5 kopplar det).
- **D3:** Bannern "GSX folder missing" visas bara när mappen saknas och en profil är lagrad på ett kort. Ersätter anteckningen att plan 4 ska sätta `GsxFolderFound` till true.
- **D4:** Medföljande profiler listas bara under kortets egna ICAO-koder, så ett flygplanspakets `A320.ini` eller en lös `test.ini` visas aldrig.
- **D5:** Kopiering skriver aldrig över; den vägras om `<namn>.ini` eller `<namn>.off` finns och frågar innan Two profiles uppstår.
- **D6:** Söklänken är `https://flightsim.to/others/gsx-pro/search/{kod}` med små bokstäver. **Obekräftad:** en hämtning av `/search/essa` gav en ofiltrerad lista över alla 2 720 profiler (filtret kan ligga i sidans JavaScript). Rickard kontrollerar länken i en webbläsare.
- **D10:** En Two profiles-varning per Airport på kortet, även när profilerna ligger på ett annat kort med samma ICAO-kod.
- **Tillägg efter granskning (2026-10-30):** när GSX-mappen inte kan läsas visar korten ingen GSX-markering, inga söklänkar och ingen Two profiles-varning (spec 8: "ändrar ingenting"); bannern säger varför.
- **Fynd på den riktiga maskinen:** flygplanspaket levererar `.ini`-filer som `cold_and_dark.ini` och `apu_running.ini`, vars namn ger ICAO-liknande koder (COLD, APU). De lagras som medföljande filer men visas aldrig, eftersom flygplanskort saknar ICAO-koder. ESSA, ESGG, EDDF och EPKK levererar alla en profil. Orbx listar EDDF:s (`GSX-PROFILE\EDDF-7g8nwm.ini`) och EPKK:s (`GSX-Profile-EPKK\epkk-papadelta.ini` och `.py`) inte i `layout.json`, så medföljande GSX-filer hämtas både från `layout.json` och från en genomgång av disken (kontrollerat på maskinen 2026-10-30).

## Beslut för plan 5a (2026-11-02)

Plan 5a bygger appens skal: huvudfönstret med kortväggen, första start, bannern och en enda instans. Besluten D1–D14 står i [`docs/superpowers/plans/2026-11-02-05a-app-shell.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/4f1aab9a68310bdaf3922721771e70f9cedc95c3/docs/superpowers/plans/2026-11-02-05a-app-shell.md). De är Kjells val och ska kontrolleras av Rickard.

- **D1 Att följa Community är ett anrop i Core.** `CommunityFollower.Follow` kör `Reconciler.Adopt` på hela indexet och ersätter ögonblicksbilden med den aktuella Community, i minnet. Anroparen sparar. Anropet rör ingen länk, så appen behöver varken `ChangeApplier.AcceptSnapshot` eller någon `ILinkFileSystem`. Det körs i upptäcktssteget för varje skanningskörning (start, bevakare, F5), vilket ger "varje start och varje ändring i Community" med en enda kodväg.
- **D2 CLI:t följer Community också.** `cards` anropar `CommunityFollower.Follow` i minnet i stället för "adoptera när det inte finns någon ögonblicksbild". Då ger Rickards kontrollsteg 2 (appen, sedan `cards --packages` mot samma `userdata.db`) samma lampor. CLI:t sparar fortfarande ingenting.
- **D3 När kortväggen visas.** I upptäcktssteget byggs väggen från de cachade innehållen bara när en fullständig skanning tidigare har slutförts (`UserState.ContentPassCompleted`) och cachen inte är tom. Annars står "Scanning…" kvar tills körningen är klar. Första körningen väntar alltså på sin skanning även när CLI:t har fyllt cachen på datorn.
- **D4 En instans över sessioner.** Mutexen flyttas till `Global\`, medan aktiveringshändelsen stannar i `Local\`. En andra start i samma session signalerar händelsen och avslutar sig. En andra start som hittar mutexen tagen men ingen händelse i sin egen session (en annan Windows-session, efter ett nytt försök 250 ms senare) visar "Modern MSFS Addon Manager is already running in another Windows session." och avslutar sig. Ingen låsfil används.
- **D5 Packages-roten.** När `UserCfg.opt` inte hittas vid första start väljer användaren Packages-roten. Den måste innehålla en mapp som heter `Community`. Roten lagras i `UserState.PackagesRoot` tillsammans med Libraries, och en lagrad rot väger tyngre än detektering vid senare starter (spec 10: "detekterad, går att åsidosätta"). Kommentaren på `UserState.PackagesRoot` rättas till den betydelsen.
- **D6 Libraries vid första start.** Samma mapp tillagd för flera sektioner blir en `LibraryRoot` med dessa sektioner, i ordningen Scenery, Aircraft, Other. Libraries behåller den ordning som mappen först lades till i. En mapp som är, ligger inuti eller innehåller Community-mappen eller `<Packages-rot>\Official` vägras med en orsak. Upptäckten hoppar bara över reparsepunkter, så en genomgång av en sådan mapp skulle lista Communitys riktiga (Fixed) mappar och varje Sim-hanterat paket som Library-paket. Alternativet, att lära upptäckten hoppa över de två mapparna, skulle tillåta `C:\Sim` när MSFS ligger under den. Att vägra är den mindre ändringen. På startskärmen vid första start kan en mapp tas bort igen. Efter Start ändrar ingenting dem (designmål 4). (Ersatt av 5d, 2026-12-06: Settings lägger till och tar bort Libraries.)
- **D7 Korttexter.** På en flik får kort med samma ICAO-koder och samma namn (utan hänsyn till versaler) namnet på sitt första paket som underrubrik (`ANALYS.md` 2026-10-29). Det är en Core-regel eftersom den avgör vad användaren ser.
- **D8 Bevakaren.** Den skapas om efter varje avslutad körning med de nåbara Libraries, med en tystnadstid på 2 sekunder, plus `ScheduleRescan(SettleAt)` när ett paket fortfarande skrivs. En signal från bevakaren och F5 anropar båda `ScanService.RunAsync`, som redan slår ihop skurar av händelser till en enda köad körning.
- **D9 Sparande.** `IUserStateStore.BeginChange` öppnas *före* att `Follow` eller `Settlement.Apply` körs. En låst fil stoppar då steget innan `State` ändras, och nästa körning gör om det. Användarrader sparas inom det omfånget bara när steget ändrade något. En låst eller otillgänglig fil under en körning visas på bannerns första rad med filen namngiven. Väggen behåller den senaste bilden, och nästa körning försöker igen. Vid start stoppar varje `UserDataException` appen med sitt meddelande (spec 11).
- **D10 Utvecklingsmapp.** Appen tar `--data-dir <mapp>` och använder då `<mapp>\userdata.db`. Så kan Kjell köra appen på utvecklingsdatorn utan att röra den riktiga filen i `%LOCALAPPDATA%`. Flaggan visas inte i gränssnittet. Det avviker från designens "det finns ingen databassökvägsöverstyrning", som gäller CLI:t. CLI:t har fortfarande ingen sådan, så Task 11 kör appen utan `--data-dir`.
- **D11 Inställningar i 5a** visar Libraries per sektion skrivskyddat, Packages-roten i bruk och databassökvägen, samt texten "More settings come in a later version." (5b). (Ersatt av 5d, 2026-12-06: Settings redigerar Libraries; Packages-roten och databasfilen visas fortfarande skrivskyddat.)
- **D12 Text på kortväggen.** GSX-märket (bara på fliken Airports): Installed "GSX", Missing "GSX missing", TwoProfiles "GSX ×2". Varningar: "Duplicate Package", "Duplicate copy", "Livery without aircraft", "Not found", "Two GSX profiles". Varje varning följs av ": " och paketnamnet, eller av ICAO-koden för Two GSX profiles. Etiketter: "Built-in" när ett kort har inbyggda delar, och "Next sim start" när ett paket är Pending. Antal paket: "1 package" respektive "N packages". Ersatt av plan 5e (GSX-pillret, MARKETPLACE och raden med antal paket), se "Beslut för plan 5e".
- **D13 Första start** avgörs som i spec 11: inga Libraries är registrerade och ingen ögonblicksbild finns. Ett tillstånd med ögonblicksbild men utan Libraries (bara möjligt genom att redigera filen för hand) startar som vanligt och visar bara korten för Community-poster och GSX-profiler. Både den här regeln och D3:s är Core-predikat (`StartupRules`, Task 2).
- **D14 CLI:t använder en vald Packages-rot.** Varje CLI-kommando som hittar installationen använder den lagrade `PackagesRoot` via `InstallLocator.FromPackagesRoot` när den är satt. Då fungerar kontrollsteg 2 också på en dator där roten valts.

## Beslut för plan 5b (2026-11-03)

Rickard delade issue #22 i tre delar: 5b (slå kort av och på, Remove, sim-detektering, sync-dialogen; lagning av länkar till flyttade addons lades till 2026-11-06), 5c (redigera kort, drag och släpp, GSX-delen) och 5d (Settings och målet om ett fönster på ungefär 1 sekund). Designen för 5b står i [`docs/superpowers/specs/2026-11-03-plan-5b-switches-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/465353881d9a5986ea2f06088c2f12b39b4527d4/docs/superpowers/specs/2026-11-03-plan-5b-switches-design.md). Ledstjärnan är Rickards, 2026-11-03: bygg bara det som används nu. Appen är oftast öppen en kort stund, och Rickard slutar med Addons Linker när 5b fungerar.

- **En switch per kort.** Dialogen har en enda switch, för kortet. Paketraderna har ingen egen. Rickard, 2026-11-03: "Kortets switch är det enda du ska bygga nu i 5b. Inga globala switchar för alla kort på brädan, inga paket-switchar och ingen 'Switch all' för alla paket på ett kort." Switchens läge räknas bara på de paket som går att ändra: på när alla de är på, annars av, och ett klick slår då på dem. Ett kort som är Mixed bara på grund av ett paket som inte går att ändra (Not found, en urkopplad disk) visar alltså på och kan slås av. Avviker från spec 6.3 och 10. Ersatt av plan 5e: switchen är på när något av paketen är på, se "Beslut för plan 5e".
- **Inget antal överhoppade paket.** Varje rad som inte går att ändra säger själv varför, hela tiden. Avviker från spec 6.3.
- **Inget val av aktiv kopia.** Standardregeln i spec 6.1 väljer alltid. Dialogen visar bara vilken kopia som är aktiv.
- **Ingen Pending.** Medan simmen kör är switchen och Remove avstängda ("Close MSFS to change add-ons"), och `ChangeApplier` vägrar varje länkändring i stället för att skjuta upp den. Appen bevakar inte när simmen avslutas. Avviker från spec 6.8.
- **En sync-dialog, en kodväg** (ersatt 2026-11-09: Community vinner alltid och dialogen är borttagen, se nedan). Varje upptäckt (start, bevakare, F5) kör `SyncCoordinator.Start` i stället för 5a:s `CommunityFollower.Follow`. Det finns inget särskilt meddelande för ändringar under körning och inget "don't ask again". Appens egna ändringar ger inga rader, eftersom `ChangeApplier` uppdaterar snapshoten i samma skrivning. Dialogen stängs bara med Apply. Medan simmen kör visas ingen dialog, bara en bannerrad. Avviker från spec 7.4.
- **Sync-dialogen stängs bara med Apply** (ersatt 2026-11-09, dialogen finns inte längre). Förvalet är säkert: Keep Community behåller det som gäller. Bara ett aktivt val ändrar en länk ("Restore app state").
- **Länkar till flyttade addons lagas utan fråga (2026-11-06).** En Stale-länk (länken pekar in i ett Library men målet är borta, och ett paket med samma namn finns på en ny plats) lagas vid varje upptäckt när paketet är på i appen, utan sync-rad. Vid första körningen och när ett Library registreras senare räknas en länkad Package som på, så även dess Stale-länk lagas. Medan simmen kör väntar lagningen med bannerraden "Community needs review…". En Package som är av i appen men har en Stale-länk får en "Off in the app, but linked"-rad. Rickard, 2026-11-06: "Om du hittar en trasig länk i Community, som härör till en flytt av en katalog och id:t för länken stämmer överens, så ska länken lagas - förutsatt att Addon:et är påslaget i appen." och "Första körningen är ju en synk som vilken som helst." Moved-raderna i spec 7.1 steg 5 och 7.4 försvinner. Skäl: appen ersätter MSFS Addons Linker, den ska inte arbeta sida vid sida med den ("Det vi bygger är en ersättare, inte ett komplement."). Ett tredje fall från samma diskussion (en länk till en addon som inget Library håller: föreslå sökvägen som Library, annars dölj addonen) är issue #26.
- **Medan simmen kör** (ersatt 2026-11-09, se nedan) visas ingen sync-dialog, bara bannerraden "Community needs review. Close MSFS, then press F5." Efter att simmen stängts och före nästa upptäckt får ett kort slås av och på, och kortets switch avgör då paketens väntande rader. Det accepteras eftersom det kräver att ett annat verktyg ändrar Community medan både appen och simmen kör.
- **CLI:t ändras inte.** `cards` följer fortfarande Community i minnet (5a D2), så lamporna stämmer med appens när inga sync-rader är öppna.
- **Processnamn.** `SimProcessMonitor` behåller ett enda namn, `FlightSimulator` (Steam-utgåvan, `FlightSimulator.exe`). Rickard, 2026-11-03: ett namn, inte en lista. **Öppen fråga:** vad MS Store-utgåvans process heter. En forumtråd nämner bara startprogrammet `gamelaunchhelper.exe`.
- **Målet om ett fönster på ungefär 1 sekund** (spec 7.2) flyttas från 5b till 5d.
- **Ingen kontroll på simmaskinen** utöver `Get-Process FlightSimulator` medan MSFS kör. Rickard, 2026-11-03: "Du behöver ingen msfs för att testa att skapa en junction ifrån test-data." Resten kontrolleras med en kort körning på utvecklingsdatorn mot en genererad testmapp och `--data-dir`.

### Efter Rickards kontroll av 5b (2026-11-09)

Kontrollen gjordes på simmaskinen 2026-11-08 och på utvecklingsdatorn 2026-11-09. Den gav tre fynd.

- **Community vinner alltid, och sync-dialogen är borttagen.** Varje upptäckt (start, bevakare, F5) och varje registrering av ett Library tar in Community i appens state utan att fråga. En borttagen länk slår av paketet. En tillagd länk slår på det, och den länkade kopian blir aktiv kopia. En Package som är av men har en Stale-länk slås på, och länken lagas på samma väg som D10-lagningarna. Det som bara ändrar appens state sker även medan simmen kör, eftersom det inte rör Community. Länkändringar väntar tills simmen är stängd, och under tiden visar bannern "Some links wait for MSFS to close. Close MSFS, then press F5." En Package som är Not shown och av, eller Not found, och har en Stale-länk ändrar ingenting (en Not shown som är på lagas som vanligt), så den återkommande raden från slutgranskningen (Important 3) försvinner. Felraden visar bara fel från lagningar, och varje upptäckt räknar om den. Rickard, 2026-11-09: "Tar jag bort en katalog/junction i Community behöver jag inte få en fråga om jag vill synka, den ska bara avaktiveras i appen --> Community vinner alltid." och "Jag vet inte vad jag ska ha synk-dialogen till?" Avviker från spec 7.4 och 12. CLI:t `status` skriver ut "Changes to adopt from Community: N".
- **Kortdialogen har bara krysset i hörnet.** Close-knappen längst ner är borttagen. Esc och ett klick utanför dialogen stänger den fortfarande.
- **Testmappen för kontrollen** innehåller `SCENERY`-paket utan BGL-filer, och appen klassar dem som Other. Skriptet `tools/dev-check/New-TestPackages.ps1` skriver nu ut att Library ska läggas till under Other.

## Beslut för plan 5c (2026-11-09)

Designen står i [`docs/superpowers/specs/2026-11-09-plan-5c-editing-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/171f979a35d58da2f25ea05626256731f6dd1e4c/docs/superpowers/specs/2026-11-09-plan-5c-editing-design.md) (issue #23). Alla fyra delarna är med: redigering av kortets huvud, Split och drag och släpp, dialogens övriga info och GSX-delen.

- **"Move out" heter "Split"**, som motsats till "Merge", i gränssnittet, i spec och i koden (`CardEditor.Split`). Knappen har Fluent-ikonen `ArrowSplit20` framför texten. Appen använder WPF-UI:s ikoner (microsoft/fluentui-system-icons), inte MDI.
- **Huvudet är alltid redigerbart**, utan redigeringsläge. Namnet sparas på Enter eller när fokus lämnar rutan; bilden väljs i en meny (paketens thumbnails, "Choose file…", "Automatic"); ICAO-koderna visas som chips med × och förslag medan man skriver.
- **Merge kräver bekräftelse** ("Merge EHRD Rotterdam into EHAM Schiphol?"). Split ångrar inte en merge helt: ICAO-koderna, de borttagna koderna och namnet och bilden som mergen gav målkortet ligger kvar och rättas för hand. Rickard valde bekräftelsen 2026-11-09 efter spec-granskningens runda 1. Av samma skäl frågade en flytt ut ur Scenery av ett kort med ICAO-koder först (ersatt 2026-11-15: ingen flytt frågar, se "Efter Rickards kontroll av 5c"). Flikar öppnas inte när man hovrar över dem under ett drag.
- **GSX-delen är bara visning i 5c.** Ingen kopiering av medföljande profiler och ingen on/off; Rickard, 2026-11-09: det finns bara on/off för en profil, och on/off ingår inte i 5c. En rad per profil med bara namnet, inga `.py`-filer. Två aktiva profiler för samma ICAO-kod ger en gul varningsikon vid varje profils namn. Fel visas aldrig som dialog; varningsikonen tänds och tooltipen säger felet. Söklänken till flightsim.to är bara en ikon (`Search20`). Avviker från spec 8 och issue #23.
- **GSX-profiler visas bara i GSX-delen**, inte bland paketraderna som i 5b. GSX-delen visas så fort kortet har en profil, och aktiva profiler för kortets koder som ligger på ett annat kort får en rad med en klickbar länk till det kortet.
- **Split kräver minst två paket som inte är GSX-profiler**; Core ändras på samma sätt (MVP 6.5 "Move out" räknade alla paket).
- **ICAO-förslagen matchar även flygplatsnamn**, med Cores befintliga `AirportSuggestions.Find` (högst 10) Första förslaget är förvalt och Enter lägger till det; Esc stänger listan, och Enter lägger sedan till exakt den skrivna texten (Rickard, 2026-11-09).
- **Medföljande profiler** märks "shipped with scenery" och döljs när den installerade profilen redan har en rad i dialogen.
- **Medföljande profiler är inte aktiva (spec 15 stängd).** GSX Pro med SU10 Navdata API läser egna flygplatsprofiler bara från `%APPDATA%\Virtuali\GSX\MSFS`. Virtuali i FSDT:s forum, med citat ur GSX-manualen sida 83: "Custom profiles which were previously distributed by a scenery developer in the scenery package itself won't be used anymore" och "you need to be sure you have only ONE .INI for a given ICAO". Dave's GSX Profile Manager läser också bara GSX-mappen och installerar genom att kopiera dit.

### Plan 5c är implementerad (2026-11-10)

Alla fyra delarna av designen är byggda. Kortets namn kan ändras, bilden väljs (paketets thumbnail, en vald fil eller Automatic) och ICAO-koderna redigeras med förslag. Ett paket kan delas av från ett kort (Split), kort slås ihop med drag och släpp efter en bekräftelse, och ett kort flyttas till en annan flik eller menysektion med drag och släpp (en flytt ut ur Scenery av ett kort med ICAO-koder frågade först; borttaget 2026-11-15, se nedan). Dialogen visar inbyggda delar, flygplatser med namn, Replaces built-in, andra kort på samma flygplats, taggar och en GSX-del som bara visar (installerade, medföljande och saknade profiler, varningen för två profiler och söklänken till flightsim.to). Det som återstår är 5d (Settings), spårat i issue #24. Den manuella kontrollen av 5c på simmaskinen görs av Rickard och är inte gjord än.

### Efter Rickards kontroll av 5c (2026-11-15)

Kontrollen gjordes på simmaskinen 2026-11-15 (PR #28) och gav sju fynd, som alla är åtgärdade på samma PR.

- **Kortets namnrad visar koden dämpad följd av namnet, på en rad.** Den tidigare stora koden på egen rad är borttagen, och namnet visas utan koden när det börjar med den: "EPWA Chopin Airport" visas som "EPWA" (dämpad) och "Chopin Airport". Rickard: "ICAO-koden är upprepad i namnet." Avviker från spec 10 (kortväggen).
- **En bild som valts med "Choose file…" står först i bildmenyn**, med filnamnet som rubrik, så att den syns bland kortets bilder.
- **En vald bild sparas inte när man väljer "Automatic".** Den försvinner då ur bildmenyn och väljs igen med "Choose file…". En lista med tidigare valda bilder skulle kräva en ny lista per kort i `userdata.db`, ett kryss för att rensa den och regler för vad som händer vid merge och split. Det byggs inte nu (Rickard, 2026-11-15).
- **Ingen flytt frågar, bara merge.** En flytt till en flik frågade aldrig, men en flytt ut ur Scenery av ett kort med ICAO-koder frågade. Rickard, 2026-11-15: "för användaren syns ingen skillnad på 'går att ångra' och 'går inte att ångra', bara att i ena läget kommer en fråga och i andra ingen alls." Koderna kommer också tillbaka från paketen när kortet dras tillbaka till Scenery. Bara koder som lagts till för hand går förlorade. Ersätter beslutet om flytt ut ur Scenery under "Beslut för plan 5c".
- **Ja/nej-frågor visas i appens egen dialog** (WPF-UI `ContentDialog` över fönstret), inte i Windows `MessageBox`. Det gäller merge och Remove.
- **Kortet följer pekaren under ett drag**, som en halvgenomskinlig bild, och dess plats på väggen tonas ned tills släppet.
- **Släppramen går runt hela fliken eller menyraden**, inte bara runt texten.
- **ICAO-raden i dialogen** har etiketten, chipsen och textrutan på samma mittlinje.
- Punkterna om provisional cards kan inte testas för hand, eftersom korten bara finns medan skanningen pågår. De täcks av enhetstesterna.

## Beslut för plan 5d (2026-11-15)

Designen står i [`docs/superpowers/specs/2026-11-15-plan-5d-libraries-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/559031946329b97254cce06049f4890836b329fc/docs/superpowers/specs/2026-11-15-plan-5d-libraries-design.md) (issue #24). Rickard valde 2026-11-15 att 5d bara gör Libraries: "Bara Libraries i 5d". Not shown, Community-listan, Packages-roten, innehållsinställningarna och målet om ett fönster på ungefär 1 sekund flyttas till issue #29 (plan 5f); Core har redan det mesta av logiken för dem och saknar bara vyn.

- **Varje Add och Remove sparar listan och startar en vanlig inkrementell körning**, som bevakarens (F5 kör en full skanning). Add ändrar bara listan; `RegisterLibrary` förlorar sin adoption. Körningens upptäckt går igenom de nya Libraries, `SyncCoordinator.Start` tar in Community, och körningens slut fördelar korten, låser paket som inget Library håller och bygger om bevakaren. Skäl (granskningen 2026-11-15): sessionen har ingen färdig analys medan en körning pågår, och ett index från förra körningen klassar en borttagen mapps länkar som Managed. Avviker från spec 6.1 ("Registering a Library later"): ett Not shown-paket som är av behåller sin Stale-länk.
- **Remove frågar inget.** Det ångras genom att mappen läggs till igen (Kjell, i linje med 5c).
- **Add och Remove fungerar medan simmen kör och medan en körning pågår.** Lagning av Stale-länkar väntar som i 5b.
- **Sista Library får tas bort**; då gäller 5a D13.
- **Ett misslyckat sparande återställer listan i minnet**, som `CompleteFirstRunAsync`, till skillnad från kortredigeringarna.
- **Länktäckningen visas också i Settings**, räknad från senaste upptäckts Community.
- **En kopia rangordnas efter det först registrerade Library som håller den**, inte efter det innersta. Det följer spec 6.1 ("the order its folder was first registered"), och då ändrar en nästlad Add aldrig förvald aktiv kopia (för Remove finns ett undantag, nedan). Library som visas i dialogen och taggarna kommer fortfarande från det innersta.
- **Mellan sparandet och nästa upptäckt** vägras alla kortändringar ("Libraries are being updated. Wait for the scan to finish, or press F5."), och väggen publiceras inte om. Annars kan en switch skapa en junction in i en mapp som just tagits bort, och en annan ändring publicerar en vägg som blandar den nya listan med det gamla indexet (granskning 2 och 3, 2026-11-15). Spärren öppnas först när en upptäckt med exakt den sparade listan har kört `Start` utan fel och publicerat väggen.
- **En upptäckt från en inaktuell lista kastas.** En körning som redan pågår behåller listan den startade med (`ScanService` byter bara listan för den köade). Upptäckten jämförs med den sparade listan (sökvägar, ordning och sektioner); skiljer den sig körs ingen `Start` och ingen `Settlement`, och inget publiceras (granskning 3, 2026-11-15).
- **Två accepterade följder av Remove:** tas ett Library bort som inte hittas, och ett annat registrerat Library har en kopia, lagas länken mot den kopian (5b D10). Tas en inre mapp bort när ett tredje Library ligger mellan den inre och den yttre i ordningen, kan förvald aktiv kopia ändras. En vald aktiv kopia ändras aldrig.
- **Add vägrar en mapp som inte finns eller inte går att läsa**, både i Settings och på första-startsskärmen; kontrollen görs i sessionen.
- **Ersätter 5a D6 ("Efter Start ändrar ingenting dem") och D11 (Settings skrivskyddat).**

### Plan 5d är implementerad (2026-12-06)

Settings visar Libraries per menysektion (Scenery, Aircraft, Other) med "Add Library…" och Remove per mapp, länktäckningen ("N of M links covered", Not covered, Not counted) samt Packages-roten och databasfilen, skrivskyddat. Varje Add och Remove sparas direkt och följs av en vanlig inkrementell körning som för väggen i takt med listan. Add vägrar Community och Official (som vid första start) och mappar som inte finns eller inte går att läsa ("The folder can't be read: <sökväg>"), också på första-startsskärmen. Texten "In this version Libraries can't be changed after you press Start." är borttagen. Tills en upptäckt från exakt den sparade listan är publicerad vägras varje kortändring med spärrtexten, och en upptäckt från en inaktuell lista kastas. En kopia rangordnas efter det först registrerade Library som håller den (spec 6.1). Det som återstår är Rickards manuella kontroll på utvecklingsdatorn (spec, Testing), som inte är gjord än, och plan 5f (issue #29: Not shown-listan, Community-listan, Packages-roten, innehållsinställningarna och målet om ett fönster på ungefär 1 sekund).

## Beslut för plan 5e, det nya utseendet (2026-12-06 och 2026-12-07)

Designen står i [`docs/superpowers/specs/2026-12-06-plan-5e-gui-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/12a65df52eae459de87c601b07d9a78449496cb3/docs/superpowers/specs/2026-12-06-plan-5e-gui-design.md) (issue #25 och #30), framtagen med Rickard 2026-12-06 med skisser i brainstormingens följeslagare. Den förra plan 5e (resten av Settings, #29) blir plan 5f, och om den görs alls avgörs senare. Planen ersätter 5a D12 (GSX-märkets texter och etiketterna "Built-in" och "Next sim start"), plan 5b:s switchregel ("på när alla de är på") och "Ingen switch på väggen" i gränssnittsbesluten 2026-10-28. Settings, första start och felsidan ritas inte om utöver att de hamnar i det nya skalet.

- **Menyn har samma bakgrund som innehållet (2026-12-26).** Rickard. Ersätter menyfärgen `#1B1B1B` nedan.
- **BOB-utseendet.** Mörkt, lugnt, luftigt och rundat, inte Material. WPF-UI:s mörka tema ligger kvar, och en uppsättning resurser ovanpå håller färgerna och formerna: meny `#1B1B1B`, innehåll `#1F1F1F`, kort `#2A2A2A`, radie 7 px för menyrader och flikar och 14 px för kort och kortdialogen, pillfärgerna grön, bärnsten, röd, blå och grå samt stilarna för menyrad, flik, pill och kortets switch. Ingen färg eller radie upprepas i en vy som skrivs om. Värden som specen inte anger (bildhöjd, pillernas stil, gråtonerna i meny och flikar) väljs i planen och ligger i temat.
- **Sidrubriken.** Skalets stora rubrik ersätter Settings egen rubrik "Settings". Scenery, Aircraft och Other får rubrik, en ikonknapp för Rescan (tooltip "Rescan (F5)") och en sammanfattningsrad ("214 add-ons in 4 libraries, 131 on"); ett kort utan switch räknas aldrig som på.
- **En switch på varje kort.** Den är på när något av de paket som går att slå om är på (förut: alla). Ett klick på ett kort som är Mixed slår av allt, så Mixed till allt på tar två klick eller dialogen (Rickard, 2026-12-06 och 2026-12-07). Ett kort där inget går att slå om har ingen switch, eftersom MSFS kan läsa in det och en switch som visar "Off" vore fel; trafikljuset och dialogen visar varför (Rickard, 2026-12-07). Regeln är exakt `!CardSwitch.HasSwitchable`.
- **Väggens switch stängs aldrig av i förväg.** Vägrar sessionen ett klick ("Close MSFS to change add-ons", spärren under en körning, en länk som inte gick att ändra, ett misslyckat sparande) går texten till bannern som en notis och switchen snäpper tillbaka, som vid ett vägrat kortsläpp.
- **Skapare och version, två steg som visas var för sig** (Rickard, 2026-12-07). Kortet visar skaparen som vanlig text och versionen dämpad på en rad med antalet paket (utan GSX-profiler), flygplanstyperna och ICAO-koderna. En skapare utan version och en version utan skapare visas båda ensamma. Paketet som väljs är det första efter mappnamn som inte är en GSX-profil, annars den första inbyggda delen; en GSX-profils skapare visas inte på kortet. Versionen visas med ett inledande "v", men inte två.
- **MARKETPLACE täcker både grundinnehåll och Marketplace-köp,** som inte är värda att skilja åt (Rickard, 2026-12-07): MSFS 2020 lägger båda i mappen `Official` utan känt märke, och GSX Profile Manager kallar båda Marketplace. Pillret visas bara på ett kort med minst en inbyggd del där alla Packages är GSX-profiler, och ersätter etiketten "Built-in". Ett kort med ett tillägg från ett Library eller Community får ingen källpill.
- **GSX-pillret** (bara texten "GSX", ingen ikon; Rickard, 2026-12-07) visas på fliken Airports: grönt för Installed, bärnsten för Two profiles och rött för Missing. Märket None (GSX-mappen saknas eller kortet saknar ICAO-kod) ger inget pill. Texterna "GSX", "GSX missing" och "GSX ×2" på kortet är borttagna.
- **Profilens skapare** läses av `GsxFolderReader` ur `creator` i `[general]` i varje profilfil (`.ini` och `.off`) vid varje skanning och följer med GSX-mappens innehåll till brädan. Den är bara till visning, ändrar ingen status och sparas inte i `userdata.db`. Dialogen visar den som "by LukSid" efter profilens namn; medföljande profiler får ingen.
- **En GSX-sökknapp och den nya länken (#30).** Rubriken "GSX" i dialogen har en sökknapp (ikonen `Search`) till höger på samma rad, för kortets första ICAO-kod, alltid med eller utan profil. Sökraderna per kod och deras felhantering är borttagna (Rickard, 2026-12-06: överkurs); knappen fångar felet och gör ingenting. Mallen blir `https://flightsim.to/miscellaneous/gsx-pro?q={code}`. En kod utan aktiv profil får raden "No GSX profile for ENSB." först bland sina rader, och GSX-avsnittet visas på varje kort med en ICAO-kod eller egna profilrader.
- **"N packages" utan GSX-profiler.** Antalet visas bara när kortet har fler än en Package-rad i dialogen; GSX-profiler räknas inte, eftersom dialogen listar dem i GSX-avsnittet.

## Omtag 2026-12-08 (#35)

I designsessionen 2026-12-08 (issue #35) gick Rickard och Kjell igenom alla 124 regler i appen och godkände skisser för första start, kortväggen, kortdialogen, Settings, dubbletter och Aircraft. Resultatet står i `docs/design/rework.md`, som ersätter MVP-specen (`2026-10-25-mvp-design.md`) och plan-specarna före den som källa till sanning. Specens Appendix A ger varje regel sitt utfall (keep, yes, simpler, no, replaced, derived, later) och dess ursprung. Det specen inte säger gör appen inte: tystnad betyder det enklaste beteendet, och allt annat är en fråga till Rickard. Omtaget ersätter plan 5f, och issue #29 stängs av specen.

Fem planer, i den här ordningen, där var och en lämnar en app som bygger, klarar sina tester och går att köra, och slutar med Rickards manuella kontroll på sim-datorn:

1. **Ta bort** varje regel med utfallet no. Stänger #34.
2. **Community, enklare:** ingen Community-snapshot och ingen självkontroll vid start, tre fall (länk till ett Library-paket, allt annat lämnas i fred, bruten länk), upptagna namn, ett enda sätt att ändra länkar, Library not found och oläsbara paket.
3. **Libraries:** en enda lista utan menysektioner (#32), första start och Settings enligt skisserna, "Linked from other folders" (#26) och Remove utan skanning.
4. **Kort, vägg och dialog:** den enklare kortmodellen, liveries till inbyggda flygplan, dubbletter, flikar, sökning, ordning, GSX-avsnittet och profilraden.
5. **Lagring:** en schemaversion, omstart med en ny fil, enklare felhantering och en `Local\`-instans.

De viktigaste besluten:

- **Skanning bara vid start, på F5 och efter en ändring av Libraries** (#34; Remove skannar fortfarande tills plan 3). Ingen filbevakning, ingen tyst period och inget arbete i bakgrunden; "Scanning…" visas tills skanningen är klar, och inga kort görs av något mindre än en färdig skanning.
- **Ingen Pending.** Medan MSFS körs vägras varje ändring, och ingenting köas till när simmet stängs.
- **Bort helt:** omslag under en skanning, spärren medan Libraries ändras, External-förklaringen vid första start, Not shown-listan, External- och Fixed-kort, varningarna Duplicate package och Livery without aircraft, Broken/Stray i bannern och Community-listan, mapptaggar, Replaces built-in, asset pack-testet, innehållsinställningarna och sök-URL-mallarna, medföljande profiler, `.py`- och `.off`-filer, listan över GSX-filer som inte känns igen, raden "Two GSX profiles", trafikljuset, sammanfattningsraden, kortets dämpade rad och varningsrad, dialogens infodel, frågan före Remove, regeln om vald fil först i bildmenyn, länktäckningen och uppdateringsnotisen.
- **En Library-lista** (#32): ett pakets menysektion kommer från dess innehåll, aldrig från dess Library.
- **Omstart:** en befintlig `userdata.db` från före omtaget ersätts, utan migrering.
- **Kartan** blir en egen issue efter omtaget, med egna skisser.

### Plan 1 är klar (2026-12-13)

Plan 1 (PR #37, kontrollerad på sim-datorn) har tagit bort det som fanns av reglerna med utfallet no, med deras kod, tester och texter. Appen skannar nu bara vid start, på F5 och efter en ändring av Libraries, och visar "Scanning…" tills skanningen är klar; en F5 som misslyckas behåller den förra väggen med felet, och felsidan säger "Press F5 to try again.". GSX-mappen läses bara som `.ini`-profiler, och pillret är fortfarande grönt, bärnsten eller rött. Kvar är Rickards manuella kontroll på sim-datorn. Mellanlägen som planerna 2–5 tar hand om, och som inte är fel: External- och Fixed-poster i Community och paket i en sektion som inte är registrerad för sitt Library visas ingenstans förrän plan 3, och deras länkar lämnas som de är; Remove av ett Library skannar fortfarande tills plan 3; flygplanstyper visas ingenstans förrän plan 4; och en gammal `userdata.db` kan stanna på felet om en skadad fil (ett kort på den borttagna fliken Assets), eftersom omtaget börjar om med en ny fil.

### Plan 2 är klar (2026-12-20)

Plan 2 (#39) har gjort Community enklare. Community läses vid varje skanning och vinner alltid; ingenting om Community sparas, och på/av lagras inte, så en omkoppling tar inte databaslåset. En post är ett av tre fall: länkad (en junction till en kopia i ett Library), annat (allt som inte är en junction till en kopia, som aldrig rörs) eller bruten (en junction vars mål är borta). Symlänkar räknas som annat och rörs aldrig (Rickard, 2026-12-14: "symlänkar ska i stället räknas som 'annat' och aldrig röras"). Ett upptaget namn ger felet i bannern och paketet är av. En bruten länk pekas om vid skanningen när ett paket med namnet finns, också när dess Library är urkopplat (Rickard, 2026-12-14: ett urkopplat Library är "ett randfall"). Ett Library som inte hittas ger paketen läget Not found, och ett paket i en Librarymapp som inte kan läsas är Not found med Remove (Rickards val "2a"). Ett paket vars innehåll inte kan läsas behåller sitt cachade läge; ett paket med oläsliga BGL-filer läses om vid varje skanning (Rickards val "3b"). Sektionen räknas från manifestets `content_type` vid varje läsning, så reglerna om saknade BGL-filer och flygtrafik avgör den inte längre. Inget kopieval lagras.

Bannerraderna "Some links wait for MSFS to close…", "Library not found: …" och "Unreadable: …" är borta (Rickard, 2026-12-14: "Ta bort alla tre"). Remove av ett Not found-paket tar bort en bruten Community-länk med paketets namn (Rickard, 2026-12-14: "Ja, ta bort länken"). GSX-profilen minns ingenting: "Finns det ingen GSX-fil, oavsett anledning, så har paketet ingen GSX-profil. Krångla inte till det." (Rickard, 2026-12-14). Kolumnerna `is_on`, `section` och `active_copy` och tabellen `snapshot_entry` står kvar till plan 5. Rickards manuella kontroll på sim-datorn är gjord (2026-12-20).

### Plan 3 är klar (2026-12-26)

Plan 3 (#40, stänger även #32 och #26) har gjort Libraries till en enda lista: menysektionen kommer från paketets innehåll, aldrig från dess Library. Add sparar listan och skannar; Remove sparar listan och bygger om väggen från den senaste skanningen, utan ny skanning, och båda vägras medan MSFS körs. Första start och Settings visar samma lista och avsnittet "Linked from other folders"; Settings visar inte längre Packages-roten utan har About med version och databasfil.

Rickards beslut 2026-12-20: en rad under "Linked from other folders" är länkmålets **överordnade mapp**; Remove **glömmer** det borttagna Libraryts paket och de kort de lämnar tomma; ett Library som **är, rymmer eller ligger i** Community eller Official **hoppas över helt** av skanningen. Bara junctions räknas i listan, inte symlänkar (Rickard, 2026-12-21: "Bara junctions"). På sim-datorn finns fyra symlänkar i Community (tre från SayIntentions och en från FSDT).

En mapp som rymmer eller ligger i Community eller Official föreslås inte heller i listan, eftersom skanningen ändå hoppar över den (2026-12-21, från slutgranskningen).

Kolumnen `library.sections` står kvar till plan 5 och skrivs tom. Rickards manuella kontroll på sim-datorn är gjord (2026-12-26).

### Plan 4 är implementerad (2026-12-26)

Plan 4 (#41, kort, vägg och dialog) är implementerad, och Rickards manuella kontroll på sim-datorn är gjord (2026-12-26). Väggen har sökning, Scenery har flikarna Airports och Landscapes / Other, Aircraft har ett kort per Container och per inbyggt flygplan, dubbletter använder högsta versionen och kan bytas med "Use this copy", och dialogen visar GSX-profilernas skapare, version och scenario. Alla vägran går till bannern.

Rickards svar 2026-12-26: "Use this copy" visas **bara när paketet är på**, eftersom inget val sparas. Ett draget kort som hålls över en flik **byter till den fliken**, annars kan ett kort utan kod inte slås ihop med ett flygplatskort.

Följer av specen: nya paket placeras ett i taget (mappaket före GSX-profiler, färre koder först); ett kort som flyttas till Scenery slås ihop med kortet som har dess koder, utan fråga; ett delat (Split) kort har inga koder; ett flygplanskort med ett add-on-flygplan får dess namn även om en livery till ett inbyggt flygplan dragits dit; ett kort där alla paket är Not found men som har en GSX-profil behåller pillen och får ingen Remove på väggen; söktexten ligger kvar vid byte av flik och sektion.

Efter slutgranskningen: ett draget kort måste hållas **500 ms** över en flik innan den byts (Rickard 2026-12-26). Inbyggda rader i dialogen har varken hänglås eller nedtoning, bara MARKETPLACE-pillen. En GSX-profil vars kod kortet saknar listas sist under GSX, så att den aldrig göms. Vägran på en ICAO-kod visas fortfarande under kodfältet.

Databasschemat är oförändrat (plan 5 byter det), men en version från före plan 4 kan inte läsa en `userdata.db` som sparats efteråt.

### Appen får skriva i GSX-mappen (2026-12-26)

Rickard, 2026-12-26: "ja, den får skriva i GSX-mappen". Det gäller två kommande funktioner: kopiera in en GSX-profil med dra och släpp (#49) och slå på och av en enskild profil (#53). Hur en profil stängs av, vad som händer vid namnkrock och hur det ser ut är inte beslutat; frågorna står i #53. Tills funktionerna är byggda läser appen bara mappen.

### Plan 5 är implementerad (2026-12-26)

Plan 5 (#42, lagring) är implementerad; Rickards manuella kontroll på sim-datorn återstår. `userdata.db` har ett enda versionsnummer (`PRAGMA user_version`) och bara de kolumner som läses. Kontroll, reparation, säkerhetskopior och migrering är borttagna. En fil som är låst, nyare eller oåtkomlig ger bara ett fel. En instans körs per inloggad användare (`Local\`), och en andra start väcker den första.

Rickards beslut 2026-12-26: för en fil som är **skadad eller inte vår** får felsidan knappen "Delete the app's database and start over". Den frågar först med hela sökvägen, och inget raderas utan ett Yes.

Följer av planen: en fil från före reworken döps om till `userdata.db.before-rework-<tid>`, inte raderas, så Libraries, kortnamn, bilder och sammanslagningar får göras om. CLI:n ersätter aldrig en fil utan ber om att appen körs en gång.

## Beslut för kartan (2026-12-26, #51)

Spec: [`docs/superpowers/specs/2026-12-26-world-map-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/312094e07102723007424a26e1ebc398e5be3c56/docs/superpowers/specs/2026-12-26-world-map-design.md). ADR 0004.

- **World Map är en egen menypunkt.** Ersätter vyväxlingen `Cards | Map` från 2026-10-28.
- **Inbyggd och Marketplace är samma sak** (Rickard: "Inbyggd är väl samma sak som Marketplace?"). Ringen är blå för Marketplace, grön för ett tillägg som är på och grå för ett som är av, och streckad när GSX-profil saknas.
- **Finns flygplatsen i Marketplace medan ett tillägg är på blir ringen gul.** Rickard: "Några scenery är utökningar av Marketplace, så det borde vara en varning, inte ett fel" och "Ingen varningstriangel men gör ringen gul". Kortväggen och dialogen får ingen ny varning.
- **Generiska flygplatser visas inte,** utom när de har en GSX-profil; då räknas de som Marketplace. Ingen "Visa alla flygplatser" och ingen klustring (ersätter beslutet 2026-10-25). Innehållsfixturen ger 288 ringar, alla med position.
- **Sökrutan hittar, den filtrerar inte:** på ICAO och flygplatsens namn, och kartan centreras vid val eller när bara en matchar.
- **MapLibre + OpenFreeMap i stället för Leaflet.** Ingen betaltjänst; OpenFreeMap behöver dessutom ingen nyckel.

## World Map är implementerad (2026-12-26)

Menypunkten World Map (#51) är byggd enligt [`docs/superpowers/specs/2026-12-26-world-map-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/312094e07102723007424a26e1ebc398e5be3c56/docs/superpowers/specs/2026-12-26-world-map-design.md): en ring per flygplats, klick öppnar kortdialogen (eller en skrivskyddad dialog för en Marketplace-flygplats utan kort), sökning på kod och namn, och en text i stället för kartan när WebView2 saknas. Den manuella kontrollen på simmaskinen återstår.

Skillnader mot specen och planen:

- **Vägar och järnvägar visas inte.** Rickard 2026-12-26: det var väldigt mycket vägar på kartan.
- Den skrivskyddade dialogen visar raden "No GSX profile" bara när ringen är streckad, så utan GSX-mapp påstår den inget, precis som kortdialogen.
- En söktext som är en exakt ICAO-kod centrerar kartan men låter listan stå öppen när fler flygplatser matchar, så att "Biarritz" går att välja efter "biar".

## Fem små issues (2026-12-28)

#36, #47, #49, #50 och #54 är byggda i en gemensam PR. Reglerna står i `docs/design/rework.md` (2.3–2.6, 3.2, 4.5, 6–8). Rickards beslut 2026-12-28:

- **.NET 11** (#54). Ersätter ".NET 10 som lägst".
- **GSX kan stängas av** (#36) med "Show GSX profiles" i Settings, på från början. Av betyder inga piller, inga GSX-delar i dialogerna, inga streckade ringar, och att mappen inte läses.
- **Uppdatera ett kort** (#47): knappen ⟳ i dialogen läser om allt på kortet, och när ett kort öppnas läses ändrade tillägg om i bakgrunden. Nya tillägg hittas bara med F5. Ändrar "inget körs i bakgrunden" från 2026-12-08, men bara för det öppnade kortet.
- **Släpp GSX-profiler på fönstret** (#49): en eller flera filer, eller själva zip-filen. En fil med samma namn skrivs alltid över utan fråga. `.py`-filerna som hör till profilen följer med.
- **Taggar** (#50) kommer från mapparna mellan Library och Package, utom `Community`, och kan läggas till och tas bort per kort. Dialogen har en kolumn till höger (variant A), och sökrutan hittar även taggar.

Databasen har nu version 3. Inget går förlorat vid uppgraderingen, men en äldre version av appen kan inte öppna filen efteråt.

Följer av bygget: filer som dras direkt ur Utforskarens zip-vy går inte att släppa, bara zip-filen själv eller uppackade filer.

## Release (2026-12-28, #48)

Rickards beslut:

- **Automatisk release vid merge till `master`.** Versionen räknas från commit-meddelandena sedan senaste taggen (`feat` höjer minor, `fix`, `perf` och revert patch, brytande ändring major, före 1.0 minor). Första releasen är 0.1.0. Versionen står bara i taggen, inget committas.
- **Ingen skrivbordsgenväg** och inget installationsprogram: en lös single-file exe (`win-x64`, framework-dependent).
- **Ikonen är en landningsbana** i perspektiv, ritad av `tools/draw-icon.ps1`.

## GSX-profiler på och av (2026-12-28, #53)

Rickard godkände regler och skiss:

- **Av = filen byter namn** från `<namn>.ini` till `<namn>.off`, på = tillbaka. Inget skrivs någonsin över: finns den andra filen redan vägrar appen och säger varför i bannern.
- **Vägras medan MSFS körs**, som alla ändringar.
- **`.py`-filer lämnas orörda.** Att GSX bara läser dem tillsammans med sin `.ini` är inte verifierat.
- **En droppad profil som finns avstängd** ersätter den: `.off`-filen tas bort.
- **UI:** en switch per profilrad i kortdialogen, avstängd rad nedtonad. Pillret räknar bara profiler som är på. "No GSX profile is on for X." när alla är av. Streckad ring på kartan när ingen profil är på.

## SimBrief-flygning (2026-12-28, #45)

Spec: [`docs/superpowers/specs/2026-12-28-simbrief-flight-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/2977cf7e2a4c6034c102b4163c1ac795e55077b5/docs/superpowers/specs/2026-12-28-simbrief-flight-design.md). Rickards beslut:

- **Aktivering per flygning ingår nu.** Ersätter att den låg utanför MVP:n. En knapp slår på det som saknas för flygningen, men bara när valet är självklart, och stänger aldrig av något.
- **Flygningen visas på World Map**, inte på en egen sida som i BOB: en panel till vänster, rutten som storcirkel och de andra ringarna nedtonade.
- **Ett avstängt tillägg slås inte på när flygplatsen finns i Marketplace.** Inbyggd scenery räcker.
- **Söklänken för scenery** är `https://flightsim.to/airports?q={kod}`; Rickard har kontrollerat den i en webbläsare.

Följer av SimBriefs villkor: planen hämtas bara när användaren trycker på knappen. Hur svaret läses bygger på Rickards eget repo MsfsOfpLog.

Implementerat 2026-12-28 enligt specen; den manuella kontrollen med ett riktigt konto återstår.

## Fönster, filter, alla av/på, starta MSFS och taggar (2026-12-29, #65–#69)

Byggda i en gemensam PR; den manuella kontrollen återstår. Rickards beslut:

- **Fönstrets storlek och läge** (#65) sparas när appen stängs, i `window.json` bredvid databasen.
- **Filter** (#66): Enter i sökrutan sparar texten som ett piller. Varje sektion har sina egna filter, och ett kort måste matcha alla.
- **"Enable all" och "Disable all"** (#67) gäller korten som visas, efter filter, och frågar först.
- **"Start MSFS"** (#68) ligger i flygpanelen. Microsoft Store-varianten är inte provad, eftersom Rickards MSFS kommer från Steam.
- **Taggar i Settings** (#69): × tar bort taggen från alla kort. Ett nytt tillägg i en mapp med det namnet får den igen.
- **Nästa release är 1.0.** En commit med raden `Release-As: 1.0.0` bestämmer versionen (`tools/next-version.ps1`), eftersom commit-typerna aldrig höjer major före 1.0.

## Inbyggda flygplan och länk till mappen (2026-12-30, #71, #72)

Byggda i en gemensam PR. Rickards beslut:

- **Inbyggda flygplan får egna kort** (#71) med MARKETPLACE och utan switch. Ersätter att de bara syntes via liveries. Finns redan ett kort med liveries för flygplanet används det.
- **Listan kommer från `Official`**, inte från en lista på webben, så den stämmer med den installerade utgåvan. Köp på Marketplace kommer med.
- **Korten sparas inte.** De kan inte döpas om, taggas, slås ihop eller flyttas, och databasens version är oförändrad.
- **Ett flygplan räknas som AI-trafik bara när ingen variant går att flyga.** Tidigare räckte en AI-variant, så TBM 930 och C172 G1000 saknades, även i kontrollen av SimBrief-flygningen.
- **Bilderna** ligger för de flesta av Asobos flygplan i `texture`-mappen. Skanningens cache töms inte av uppdateringen, så bilderna, TBM 930 och C172 G1000 syns först efter en F5.
- **Sökvägen i dialogen** (#72) är en länk som öppnar mappen i Utforskaren.

## Liveries, tillägg och moddar hör till sitt flygplan (2026-12-30, #74)

Rickards beslut:

- **Det som hör till ett flygplan visas på dess kort**, vare sig flygplanet är inbyggt eller ligger i Community: liveries, rena filtillägg (utan `aircraft.cfg`) och moddar av inbyggda flygplan. Ersätter beslutet 2026-12-08 att bara liveries till inbyggda grupperades.
- **Manuell parning ska gå** när automatiken inte räcker: dra ett kort till ett inbyggt flygplans kort, och koppla loss i dialogen.
- **Bilden i `texture`-mappen** används för alla flygplan utan bild i `ContentInfo`, inte bara de inbyggda.

- **En switch per paket i dialogen** (utöver kortets), så att till exempel en ground fix kan stängas av utan att kortet delas. Den sköts upp i plan 5b och föll sedan bort.

Utformning:

- Redan sparade kort flyttas en gång, bara om paketet ligger ensamt på ett kort utan eget namn eller bild. Taggarna följer med.
- Kopplingen sparas som en inställning, så databasens version är oförändrad.
- Skanningens cache har en läsarversion, så uppdateringen läser om paketen utan F5.

## Kortens utseende (2026-12-30)

Rickards val av tre förslag: B med suddig, tonad bakgrund ("B2"). Kortet är 320×240 i stället för 320×320, så att mindre yta blir tom. Bilden fyller övre delen och texten ligger i en panel längst ned, över en suddig och mörkad kopia av bilden, med en smal toning i överkanten. Panelen växer uppåt när taggarna radbryts (högst tre rader), så alla kort är lika höga. Texten "On"/"Off" vid switcharna är borttagen eftersom den inte säger något utöver själva switchen.

## Egna kortbilder kopieras (2026-12-30)

En bild som användaren väljer till ett kort kopieras till `images` bredvid `userdata.db`, även när den kommer från ett pakets thumbnail. Originalet kan då flyttas eller raderas. Bilder som valdes innan kopieringen fanns kopieras vid uppstart. Biblioteken rörs inte. Går bilden ändå inte att läsa visas den automatiska bilden i stället. Kopior som inget kort längre använder städas inte bort.

## MARKETPLACE även på kort med egna tillägg (2026-12-30)

Rickard: finns både ett eget tillägg och en inbyggd del är det antingen en dubblett eller ett tillägg till den inbyggda, och i båda fallen ska det synas på kortet. Pillret visas därför på varje kort med minst en inbyggd del. Ersätter villkoret från 2026-12-07 att alla andra Packages skulle vara GSX-profiler.

## Tillägg som ersätter eller kompletterar en flygplats (2026-12-30)

Rickard vill se på kortet om ett tillägg krockar med den inbyggda flygplatsen eller bara förbättrar den. Skillnaden syns i flygplatsposten i BGL-filen: ett tillägg som ersätter har både `0x33` (tar bort flygplatsen, enligt FSX-formatet; inte bekräftat för MSFS) och egna banor (`0xCE`). Mätt på 11 tillägg till 8 inbyggda flygplatser: 8 ersätter (även LFPG från Xavios, som saknar egna byggnader) och 3 kompletterar (KSFO, två till EHAM).

- MARKETPLACE är blått när påslagna tillägg bara kompletterar och gult när ett påslaget ersätter.
- "⚠ Conflict" visas när två eller fler egna, påslagna tillägg ersätter samma flygplats, även på olika kort. På Rickards maskin gäller det EDDF.
- Kartans ring är oförändrad: gul för varje påslaget tillägg till en inbyggd flygplats.

## Eget namn, bild och taggar på inbyggda flygplan och flygplatser (2026-12-31)

Issue #76: kortet för ett inbyggt flygplan (även Marketplace-köp) öppnar den vanliga kortdialogen, där namn, bild och taggar kan ändras. Ändringarna sparas som ett kort utan Packages som är länkat till flygplanet, så databasens version är oförändrad, men en äldre version av appen tar bort dem. En livery eller mod som kommer senare hamnar på samma kort och behåller namn, bild och taggar.

Namn, bild och taggar på ett kort som är länkat till ett flygplan tillhör flygplanet. Vid Unlink stannar de där, och tillägg som inte hör till flygplanet får ett eget kort. Det gäller även ett namn som satts före länkningen, eftersom det inte sparas vem som valde det.

Rickard: även de inbyggda flygplatserna utan eget tillägg eller GSX-profil ska vara med, men bakom en filterswitch som är avstängd från början. De har därför beräknade kort på fliken Airports, som visas när "Show built-in" är på. Valet sparas. Inbyggda flygplan visas alltid. Den skrivskyddade dialogen från kartan är borttagen; ett klick på ringen öppnar flygplatsens kort även när väggen döljer det.

## Fliken "Instruments / Other" under Aircraft (2026-12-31)

Issue #78, Rickard: tillägg i Aircraft som inte direkt hör till ett flygplan ska ligga på en egen flik. Fliken Aircraft visar kort som har ett flygplan (inbyggt, eller ett paket som är, målar om, kompletterar eller ändrar ett), den andra resten: instrument, AI-trafik, en livery vars flygplan inte är installerat och det användaren själv flyttat dit. Fliken räknas ut och sparas inte. Den heter "Instruments / Other" för att inte förväxlas med menysektionen Other. Ersätter beslutet från 2026-12-08 att bara Scenery har flikar.

FSLTL har `content_type` `AIRCRAFT` och hamnar där av sig självt. AIG har `MISC` och hamnar i menysektionen Other tills användaren flyttar det. Ingen regel för AI-trafik, eftersom den även skulle flytta till exempel `apronlife-jetway-helper`.

## Snabbare start och filbevakning (2026-12-31)

Issue #80, spec [`2026-12-31-start-faster-design.md`](https://github.com/nord-/modern-msfs-addon-manager/blob/703c22829096530b84827e4105eddc3c517957d5/docs/superpowers/specs/2026-12-31-start-faster-design.md). Det här ersätter #34:s beslut att inte bevaka några mappar och att inte visa något förrän skanningen är klar. Skälet till #34 var att väggen annars byggdes av halva resultat och att bevakningen blev en andra sorts skanning med egna regler. Nu väntar väggen inte längre på något halvt (den byggs av den senaste färdiga skanningen i cachen), och det finns bara en skanning, som kan få en lista med paketmappar. Bevakningen och Refresh på ett kort använder samma väg.

- Bara korten i och nära vyn skapas (`VirtualizingWrapPanel`).
- Väggen visas från cachen direkt vid start och går att använda; skanningen går bakom den. En tom cache fylls helt eller inte alls.
- Kort kan slås om och ändras under en skanning; Library-listan och "Show GSX profiles" är låsta så länge.
- En uppdateringsknapp vid sidrubriken gör samma sak som F5 och är en snurra medan en skanning går.
- Analysen görs bara när ett paket är nytt, borta eller ändrat, eller när kopplingarna ändrats.
- Libraries (med undermappar) och GSX-mappen bevakas, med 2 sekunders tystnad före skanningen. **Community bevakas fortfarande inte.**

## Komponenter och bedömd svårighet

| Del | Svårighet | Anteckning |
|---|---|---|
| Libraries + Addons + av/på | Medel | Läsa `manifest.json`, junctions, Addons med delade Packages och Partial-läge. Ta över befintliga junctions från Addons Linker. |
| Community-inventering och avstämning | Medel | Klassa poster, jämföra med sparat state, ta in Community i appens state. |
| Bakgrundsskanning och cache | Medel | Inkrementell skanning, SQLite-cache, filbevakning, prioritetsordning. |
| BGL-tolkning (flygplatser) | Medel–hög | Airport-poster ur Community-, Library- och Official-paket. Formatet är kartlagt (bl.a. Little Navmap, open source). |
| Hierarki: Airport → Addons, flygplan → liveries | Medel | Kopplingsregler, manuella kopplingar. |
| Karta | Medel | WebView2 + MapLibre, cirka 300 ringar utan klustring. |
| GSX-profiler | Låg–medel | `.ini` och `.py`, profiler i scenery-mappar, dra och släpp. |
| Djuplänkar för sök | Låg | URL-mallar. |
| Snyggt gränssnitt | Medel | Tar mest tid i praktiken. |

**Tidsbedömning:** Med Addons, delade Packages och avstämning i första versionen blir MVP:n snarare 5–8 veckors fokuserat kvällsarbete än de 3–6 som först bedömdes.

## Nästa steg

1. ADR:er för de beslut som är svåra att ändra (se nedan).
2. Spec och plan, sedan kod på en egen branch.
