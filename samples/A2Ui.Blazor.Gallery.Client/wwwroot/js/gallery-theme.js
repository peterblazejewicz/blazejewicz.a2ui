// Standalone CSP-safe ES module syncing gallery theme, preset overlay, payload hash, and clipboard copy.

export function setGalleryTheme(theme) {
    const normalized = theme === "dark" ? "dark" : "light";
    document.documentElement.setAttribute("data-a2ui-theme", normalized);
}

export function setGalleryPreset(preset) {
    const normalized = preset === "composer" ? "composer" : "fluent2";
    document.documentElement.setAttribute("data-a2ui-preset", normalized);

    const existing = document.querySelector('link[data-a2ui-preset-css="composer"]');
    if (normalized === "composer") {
        if (!existing) {
            const link = document.createElement("link");
            link.rel = "stylesheet";
            link.href = "_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css";
            link.setAttribute("data-a2ui-preset-css", "composer");
            const galleryCss = document.querySelector('link[href$="css/gallery.css"]');
            if (galleryCss && galleryCss.parentNode) {
                galleryCss.parentNode.insertBefore(link, galleryCss);
            } else {
                document.head.appendChild(link);
            }
        }
    } else if (existing) {
        existing.remove();
    }
}

export function getLocationInfo() {
    return {
        hash: window.location.hash || "",
        baseUrl: `${window.location.origin}${window.location.pathname}`
    };
}

export function setLocationHash(hash) {
    const target = `${window.location.pathname}${window.location.search}${hash || ""}`;
    window.history.replaceState(null, "", target);
}

export async function copyText(text) {
    if (navigator.clipboard && typeof navigator.clipboard.writeText === "function") {
        await navigator.clipboard.writeText(text);
        return true;
    }
    return false;
}

let hashChangeHandler = null;

export function subscribeHashChange(dotNetRef) {
    unsubscribeHashChange();
    hashChangeHandler = () => {
        dotNetRef.invokeMethodAsync("OnHashChangedAsync", window.location.hash || "");
    };
    window.addEventListener("hashchange", hashChangeHandler);
}

export function unsubscribeHashChange() {
    if (hashChangeHandler) {
        window.removeEventListener("hashchange", hashChangeHandler);
        hashChangeHandler = null;
    }
}
