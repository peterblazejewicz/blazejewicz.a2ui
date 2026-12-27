import {
  attach as coreAttach,
  postMessage,
  reportSurfaceResize,
  setTheme,
  detach
} from "./a2ui-composer-bridge.js";

export function attach(allowedOrigins, maxBytes, dotNetRef) {
  coreAttach(allowedOrigins, maxBytes, (json) =>
    dotNetRef.invokeMethodAsync("OnInboundMessageAsync", json)
  );
}

export function setHighlight(hostElement, surfaceId, componentId, label) {
  if (!hostElement || typeof hostElement.querySelectorAll !== "function") {
    return;
  }

  const previous = hostElement.querySelectorAll("[data-a2ui-highlighted]");
  for (const el of previous) {
    el.removeAttribute("data-a2ui-highlighted");
    el.removeAttribute("data-a2ui-highlight-label");
  }

  if (!surfaceId || !componentId) {
    return;
  }

  // Match using exact attribute equality so untrusted identifiers never enter CSS selectors.
  const surfaces = hostElement.querySelectorAll("[data-a2ui-surface-id]");
  let targetSurface = null;
  for (const surface of surfaces) {
    if (surface.getAttribute("data-a2ui-surface-id") === surfaceId) {
      targetSurface = surface;
      break;
    }
  }

  if (!targetSurface) {
    return;
  }

  const nodes = targetSurface.querySelectorAll("[data-a2ui-id]");
  for (const node of nodes) {
    if (node.getAttribute("data-a2ui-id") === componentId) {
      node.setAttribute("data-a2ui-highlighted", "true");
      if (typeof label === "string" && label.length > 0) {
        node.setAttribute("data-a2ui-highlight-label", label);
      }
      return;
    }
  }
}

export { postMessage, reportSurfaceResize, setTheme, detach };
