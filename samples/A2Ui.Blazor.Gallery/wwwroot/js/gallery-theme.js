// Standalone CSP-safe ES module syncing the gallery root theme attribute.

export function setGalleryTheme(theme) {
    const normalized = theme === "dark" ? "dark" : "light";
    document.documentElement.setAttribute("data-a2ui-theme", normalized);
}
