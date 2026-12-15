// Activity logging (see Logging/ActivityTracking.cs).
// - Once per browser session, after sign-in: asks the browser for its location (the user sees a permission
//   prompt) and sends it with the screen size and time zone. A refusal is recorded as "Denied".
// - On every page load while signed in: if location is refused, covers the app with a message (#location-gate)
//   until the user allows it. With Location:Required = false in the AppSettings table the element is not rendered,
//   so nothing is blocked.
// - Reports page changes inside the interactive app, which do not reach the server as page requests.
(() => {
    const KEY = "carlab.activity.location";
    const url = path => new URL(path, document.baseURI).toString();
    const post = (path, data) =>
        fetch(url(path), {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(data),
            credentials: "same-origin",
            keepalive: true
        }).catch(() => { /* logging must never break the page */ });

    // Signed out (login page): forget the session's location so the next sign-in asks again.
    if (document.body.dataset.signedIn !== "1") {
        sessionStorage.removeItem(KEY);
        return;
    }

    // Location gate: a signed-in user has no access to the app until they allow location.
    // The message (#location-gate in App.razor) stays up while permission is refused, and goes away as soon as it is
    // granted (Try again, or the browser's own site settings, which the Permissions API reports back).
    const gate = document.getElementById("location-gate");
    const showGate = on => { if (gate) gate.hidden = !on; };
    const extra = () => ({
        screen: `${screen.width}x${screen.height}`,
        timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone,
        path: location.pathname + location.search
    });
    // Logged once per browser session (and again after a refusal turns into a grant).
    const log = data => {
        const prev = sessionStorage.getItem(KEY);
        if (prev === data.status) return;
        if (prev && data.status !== "Granted") return;
        sessionStorage.setItem(KEY, data.status);
        post("activity/location", { ...extra(), ...data });
    };
    // "granted" | "denied" | "prompt" (not answered yet), or null where the Permissions API is missing.
    const permState = () => navigator.permissions
        ? navigator.permissions.query({ name: "geolocation" }).then(s => s.state, () => null)
        : Promise.resolve(null);
    const ask = async () => {
        if (!("geolocation" in navigator)) {
            log({ status: "Unsupported" });
            showGate(true);
            return;
        }
        // Not answered yet: block now, so ignoring the browser's prompt does not get the user in.
        if (await permState() === "prompt") showGate(true);
        navigator.geolocation.getCurrentPosition(
            p => {
                showGate(false);
                log({
                    status: "Granted",
                    latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy
                });
            },
            async e => {
                // A refusal blocks, and so does a prompt left unanswered until the timeout. A timeout or no fix
                // after the user allowed (no GPS/Wi-Fi) is not the user's choice, so it does not block.
                showGate(e.code === 1 || await permState() !== "granted");
                log({ status: e.code === 1 ? "Denied" : e.code === 3 ? "Timeout" : "Unavailable" });
            },
            { enableHighAccuracy: false, timeout: 15000, maximumAge: 300000 });
    };
    ask();
    document.getElementById("location-gate-retry")?.addEventListener("click", ask);
    navigator.permissions?.query({ name: "geolocation" }).then(status => {
        status.onchange = () => {
            if (status.state === "denied") showGate(true);
            else ask();
        };
    }).catch(() => { });

    // Interactive navigation changes the address with history.pushState (and back/forward with popstate).
    let last = location.pathname + location.search;
    const track = () => {
        const now = location.pathname + location.search;
        if (now === last) return;
        last = now;
        post("activity/page", { path: now });
    };
    const pushState = history.pushState;
    history.pushState = function (...args) {
        const result = pushState.apply(this, args);
        track();
        return result;
    };
    addEventListener("popstate", track);
})();
