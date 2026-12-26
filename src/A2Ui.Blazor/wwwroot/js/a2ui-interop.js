// Standalone CSP-safe ES module for Blazor A2UI interop (no globals, no eval).

export function showModal(dialog) {
    if (dialog && !dialog.open && typeof dialog.showModal === "function") {
        dialog.showModal();
    }
}

export function closeModal(dialog) {
    if (dialog && dialog.open && typeof dialog.close === "function") {
        dialog.close();
    }
}

export function openUrl(url) {
    if (typeof url === "string" && url.length > 0) {
        window.open(url, "_blank", "noopener,noreferrer");
    }
}
