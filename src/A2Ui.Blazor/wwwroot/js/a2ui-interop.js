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

const weightObservers = new WeakMap();

function applyWeight(el) {
    const raw = el.getAttribute("data-a2ui-weight");
    const value = raw === null ? NaN : Number(raw);
    if (Number.isFinite(value) && value > 0) {
        el.style.flexGrow = String(value);
    } else {
        el.style.removeProperty("flex-grow");
    }
}

export function observeWeights(root) {
    if (!(root instanceof HTMLElement) || weightObservers.has(root)) {
        return;
    }

    root.querySelectorAll("[data-a2ui-weight]").forEach(applyWeight);

    const observer = new MutationObserver((mutations) => {
        for (const mutation of mutations) {
            if (mutation.type === "attributes" && mutation.target instanceof HTMLElement) {
                applyWeight(mutation.target);
            } else if (mutation.type === "childList") {
                for (const node of mutation.addedNodes) {
                    if (node instanceof HTMLElement) {
                        if (node.hasAttribute("data-a2ui-weight")) {
                            applyWeight(node);
                        }

                        node.querySelectorAll("[data-a2ui-weight]").forEach(applyWeight);
                    }
                }
            }
        }
    });

    observer.observe(root, {
        subtree: true,
        childList: true,
        attributes: true,
        attributeFilter: ["data-a2ui-weight"],
    });
    weightObservers.set(root, observer);
}

export function unobserveWeights(root) {
    const observer = weightObservers.get(root);
    if (observer) {
        observer.disconnect();
        weightObservers.delete(root);
    }
}
