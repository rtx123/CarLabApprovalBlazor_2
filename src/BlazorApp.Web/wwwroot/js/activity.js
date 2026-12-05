// Activity logging (see Logging/ActivityTracking.cs).
// - Once per browser session, after sign-in: asks the browser for its location (the user sees a permission
//   prompt) and sends it with the screen size and time zone. A refusal is recorded as "Denied".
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

    if (!sessionStorage.getItem(KEY)) {
        sessionStorage.setItem(KEY, "1");
        const extra = {
            screen: `${screen.width}x${screen.height}`,
            timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone,
            path: location.pathname + location.search
        };
        if (!("geolocation" in navigator)) {
            post("activity/location", { ...extra, status: "Unsupported" });
        } else {
            navigator.geolocation.getCurrentPosition(
                p => post("activity/location", {
                    ...extra, status: "Granted",
                    latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy
                }),
                e => post("activity/location", {
                    ...extra, status: e.code === 1 ? "Denied" : e.code === 3 ? "Timeout" : "Unavailable"
                }),
                { enableHighAccuracy: false, timeout: 15000, maximumAge: 300000 });
        }
    }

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
