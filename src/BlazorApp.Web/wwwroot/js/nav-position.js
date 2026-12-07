// Remembers where the user wants the menu ("top" or "side"). A cookie, so the server
// renders the right layout on the next page load. App.razor reads it.
export function save(position) {
    document.cookie = `nav-position=${position}; path=/; max-age=31536000; samesite=lax`;
}
