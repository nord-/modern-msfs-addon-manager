// Draws what the app sends and holds no rules; see the World Map design.
import * as maplibregl from "./lib/maplibre-gl.mjs";

const STYLE = "https://tiles.openfreemap.org/styles/dark";

const send = message => window.chrome.webview.postMessage(message);

// The keys of the window do not reach WPF while the focus is in the page.
addEventListener("keydown", event => {
    if (event.key === "F5" || event.key === "Escape")
        send({ type: "key", key: event.key });
});

// Without a network the rings, click, hover and search still work on a plain dark background.
const OFFLINE = {
    version: 8,
    glyphs: "https://tiles.openfreemap.org/fonts/{fontstack}/{range}.pbf",
    sources: {},
    layers: [{ id: "background", type: "background", paint: { "background-color": "#0c0c0c" } }],
};
const CREDIT = '<a href="https://openfreemap.org" target="_blank">OpenFreeMap</a> '
    + '<a href="https://www.openmaptiles.org/" target="_blank">© OpenMapTiles</a> '
    + 'Data from <a href="https://www.openstreetmap.org/copyright" target="_blank">OpenStreetMap</a>';

// Fetched here, not by MapLibre, so that a failure can be answered with a style of our own.
async function fetchStyle() {
    try {
        const response = await fetch(STYLE, { signal: AbortSignal.timeout(3000) });
        return response.ok ? await response.json() : null;
    } catch {
        return null;
    }
}
const style = await fetchStyle();
// Roads and railways crowd out the airports (Rickard, 2026-12-26).
if (style)
    style.layers = style.layers.filter(layer => !layer["source-layer"]?.startsWith("transportation"));

// The constructor throws without WebGL2; the host cannot see that, so it is told.
function createMap(options) {
    try {
        return new maplibregl.Map(options);
    } catch (error) {
        send({ type: "failed" });
        throw error;
    }
}

const map = createMap({
    container: "map",
    style: style ?? OFFLINE,
    center: [10, 50],
    zoom: 3,
    renderWorldCopies: false,
    dragRotate: false,
    pitchWithRotate: false,
    touchPitch: false,
    attributionControl: { compact: false, customAttribution: style ? undefined : CREDIT },
});
map.touchZoomRotate.disableRotation();
map.keyboard.disableRotation();
map.addControl(new maplibregl.NavigationControl({ showCompass: false }));

const COLORS = { blue: "#6CB4FF", green: "#30A46C", grey: "#9A9A9A", yellow: "#FFB000" };
// The legend's texts: a screen reader cannot see a border.
const STATUS = { blue: "Built in / Marketplace", green: "On", grey: "Off", yellow: "On, also in Marketplace" };

const markers = new Map();
const popup = new maplibregl.Popup({ closeButton: false, closeOnClick: false, focusAfterOpen: false, offset: 12 });
let fitted = false;

// Names come from downloaded Packages: they are set as text, never as HTML.
function describe(ring) {
    const box = document.createElement("div");
    const code = document.createElement("strong");
    code.textContent = ring.code;
    const name = document.createElement("div");
    name.textContent = ring.name ?? "";
    box.append(code, name);
    return box;
}

function createMarker(code) {
    const element = document.createElement("button");
    element.type = "button";
    element.className = "ring";
    const marker = new maplibregl.Marker({ element });
    const show = () => popup.setLngLat(marker.getLngLat()).setDOMContent(describe(marker.ring)).addTo(map);
    const hide = () => popup.remove();
    element.addEventListener("mouseenter", show);
    element.addEventListener("focus", show);
    element.addEventListener("mouseleave", hide);
    element.addEventListener("blur", hide);
    element.addEventListener("click", event => {
        event.stopPropagation();
        send({ type: "click", code });
    });
    return marker;
}

const labels = () => ({
    type: "FeatureCollection",
    features: [...markers.values()].map(({ ring }) => ({
        type: "Feature",
        geometry: { type: "Point", coordinates: [ring.lon, ring.lat] },
        properties: { code: ring.code },
    })),
});

// Changes the rings in place; the map moves only the first time there are any.
function draw(rings) {
    popup.remove();
    const gone = new Set(markers.keys());
    for (const ring of rings) {
        gone.delete(ring.code);
        let marker = markers.get(ring.code);
        const added = !marker;
        if (added) {
            marker = createMarker(ring.code);
            markers.set(ring.code, marker);
        }
        marker.ring = ring;
        marker.setLngLat([ring.lon, ring.lat]);
        const element = marker.getElement();
        element.style.borderColor = COLORS[ring.color];
        element.style.borderStyle = ring.dashed ? "dashed" : "solid";
        if (added)
            marker.addTo(map);
        // After addTo, which gives a marker its own label.
        const label = [`${ring.code} ${ring.name ?? ""}`.trim(), STATUS[ring.color], ring.dashed ? "No GSX profile" : null];
        element.setAttribute("aria-label", label.filter(Boolean).join(", "));
    }
    for (const code of gone) {
        markers.get(code).remove();
        markers.delete(code);
    }
    map.getSource("codes")?.setData(labels());

    if (!fitted && rings.length > 0) {
        fitted = true;
        const bounds = new maplibregl.LngLatBounds();
        for (const ring of rings)
            bounds.extend([ring.lon, ring.lat]);
        map.fitBounds(bounds, { padding: 60, maxZoom: 7, animate: false });
    }
}

function center(code) {
    const marker = markers.get(code);
    if (marker)
        map.easeTo({ center: marker.getLngLat(), zoom: Math.max(map.getZoom(), 7) });
}

// A layer, so that codes that would collide are hidden.
map.once("style.load", () => {
    map.addSource("codes", { type: "geojson", data: labels() });
    map.addLayer({
        id: "codes",
        type: "symbol",
        source: "codes",
        layout: {
            "text-field": ["get", "code"],
            "text-font": ["Noto Sans Regular"],
            "text-size": 12,
            "text-anchor": "top",
            "text-offset": [0, 0.9],
        },
        paint: { "text-color": "#ffffff", "text-halo-color": "#000000", "text-halo-width": 1.5 },
    });
});

window.chrome.webview.addEventListener("message", ({ data }) => {
    if (data.type === "rings")
        draw(data.rings);
    else if (data.type === "center")
        center(data.code);
});
send({ type: "ready" });
