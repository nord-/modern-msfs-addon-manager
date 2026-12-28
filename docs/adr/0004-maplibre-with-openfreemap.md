# MapLibre with OpenFreeMap for the map, not Leaflet

The map is a MapLibre GL JS page in WebView2 with OpenFreeMap's dark style. It replaces the Leaflet part of ADR 0003; WPF, WPF-UI and WebView2 stand. The map must need no API key and no paid service, and OpenFreeMap is the dark map we found that gives that and allows use in apps. Its tiles are vector tiles, which MapLibre draws.

## Considered Options

- **Leaflet with the MapLibre plugin.** Rejected: three libraries for one map, and colliding ICAO codes would be ours to solve; MapLibre hides them by itself.
- **Leaflet with CARTO's dark raster tiles.** Rejected: CARTO now requires a key per customer, and a key in a public repo is open to everyone.
- **Mapbox**, which BOB Dispatcher uses. Rejected: it needs an account and a key.
- **OpenStreetMap's own tiles.** Rejected: no dark style.
- **Leaflet with bundled country borders.** Works offline, but has no towns and no detail when zoomed in.

## Consequences

OpenFreeMap is free without guarantees and may stop. The style address stands in one place, and MapLibre can draw another provider's vector style, such as CARTO's with a free key.
