// Users map on the logs page (Components/Pages/Logs.razor). Leaflet + OpenStreetMap tiles, loaded on first use.
// Red marker = the user had an error in the selected period, green = no errors.
const LEAFLET = "https://unpkg.com/leaflet@1.9.4/dist/";
const RED = "#D92D20", GREEN = "#1B8354";
let leafletLoading;
const maps = new Map();

function loadLeaflet() {
    if (window.L) return Promise.resolve();
    leafletLoading ??= new Promise((resolve, reject) => {
        const css = document.createElement("link");
        css.rel = "stylesheet";
        css.href = LEAFLET + "leaflet.css";
        document.head.appendChild(css);
        const js = document.createElement("script");
        js.src = LEAFLET + "leaflet.js";
        js.onload = resolve;
        js.onerror = () => { leafletLoading = undefined; reject(new Error("Leaflet could not be loaded")); };
        document.head.appendChild(js);
    });
    return leafletLoading;
}

// Popup built with DOM nodes (textContent), never from HTML strings: names and messages come from the logs.
function popup(p, t) {
    const root = document.createElement("div");
    root.className = "logs-map-popup";
    const add = (tag, text, cls) => {
        if (text === null || text === undefined || text === "") return;
        const el = document.createElement(tag);
        el.textContent = text;
        if (cls) el.className = cls;
        root.appendChild(el);
    };
    add("strong", p.userName || ("#" + p.userId));
    add("div", p.email, "muted");
    add("div", `${t.lastSeen}: ${p.locatedLocal}`);
    add("div", [p.browser, p.os].filter(Boolean).join(" · "));
    add("div", p.ip ? `IP: ${p.ip}` : null);
    if (p.accuracy) add("div", `${t.accuracy}: ±${Math.round(p.accuracy)} ${t.meters}`);
    if (p.errorCount > 0) {
        add("div", `${t.errors}: ${p.errorCount}`, "err");
        add("div", p.lastError ? `${t.lastError} (${p.lastErrorLocal}): ${p.lastError}` : null, "err-msg");
    }
    const link = document.createElement("a");
    link.href = `https://www.google.com/maps?q=${p.lat},${p.lon}`;
    link.target = "_blank";
    link.rel = "noopener noreferrer";
    link.textContent = t.openMap;
    root.appendChild(link);
    return root;
}

export async function render(el, points, texts) {
    await loadLeaflet();
    let state = maps.get(el);
    if (!state) {
        const map = L.map(el, { zoomControl: true }).setView([24.7136, 46.6753], 5);   // Riyadh, Saudi Arabia
        L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
            maxZoom: 19,
            attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
        }).addTo(map);
        state = { map, layer: L.layerGroup().addTo(map), markers: new Map() };
        maps.set(el, state);
    }

    state.layer.clearLayers();
    state.markers.clear();
    const bounds = [];
    // Green first so red markers are drawn on top where they overlap.
    for (const p of [...points].sort((a, b) => (a.errorCount > 0) - (b.errorCount > 0))) {
        const color = p.errorCount > 0 ? RED : GREEN;
        if (p.accuracy && p.accuracy < 3000)
            L.circle([p.lat, p.lon], { radius: p.accuracy, color, weight: 1, fillColor: color, fillOpacity: 0.08 }).addTo(state.layer);
        const marker = L.circleMarker([p.lat, p.lon], {
            radius: 9, color: "#ffffff", weight: 2, fillColor: color, fillOpacity: 0.95
        }).addTo(state.layer);
        marker.bindTooltip(p.userName || ("#" + p.userId), { direction: "top", offset: [0, -8] });
        marker.bindPopup(() => popup(p, texts));
        state.markers.set(p.userId, marker);
        bounds.push([p.lat, p.lon]);
    }

    state.map.invalidateSize();
    if (bounds.length) state.map.fitBounds(bounds, { padding: [40, 40], maxZoom: 13 });
}

export function focusUser(el, userId) {
    const state = maps.get(el);
    const marker = state?.markers.get(userId);
    if (!marker) return;
    state.map.setView(marker.getLatLng(), Math.max(state.map.getZoom(), 13));
    marker.openPopup();
}

export function resize(el) {
    maps.get(el)?.map.invalidateSize();
}

export function dispose(el) {
    const state = maps.get(el);
    if (!state) return;
    state.map.remove();
    maps.delete(el);
}
