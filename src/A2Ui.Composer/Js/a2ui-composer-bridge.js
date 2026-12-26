// Origin-checked, CSP-safe ES module bridge between A2UI Composer and an embedded .NET renderer host.
// Zero wildcard postMessage targets, zero inline style attributes, and timer-based resize reporting
// so off-screen iframes still emit SURFACE_RESIZE reliably.

let listener = null;
let inboundHandler = null;
let allowedOriginSet = new Set();
let maxMessageBytes = 1024 * 1024;
let lockedParentOrigin = null;
let resizeTimerId = null;

const utf8Encoder = new TextEncoder();

function normalizeOrigin(raw) {
  if (typeof raw !== "string") {
    return null;
  }
  const trimmed = raw.trim();
  if (!trimmed || trimmed.toLowerCase() === "null" || trimmed.includes("*")) {
    return null;
  }
  try {
    const parsed = new URL(trimmed);
    if (parsed.protocol !== "http:" && parsed.protocol !== "https:") {
      return null;
    }
    if (parsed.username || parsed.password) {
      return null;
    }
    if ((parsed.pathname && parsed.pathname !== "/") || parsed.search || parsed.hash) {
      return null;
    }
    return parsed.origin.toLowerCase();
  } catch {
    return null;
  }
}

function resolveInitialTargetOrigins() {
  if (lockedParentOrigin) {
    return [lockedParentOrigin];
  }

  const targets = [];
  const addIfAllowed = (candidate) => {
    const normalized = normalizeOrigin(candidate);
    if (normalized && allowedOriginSet.has(normalized) && !targets.includes(normalized)) {
      targets.push(normalized);
    }
  };

  try {
    const params = new URLSearchParams(window.location.search);
    for (const value of params.getAll("origin")) {
      addIfAllowed(value);
    }
  } catch {
    // Ignore malformed query string.
  }

  if (document.referrer) {
    try {
      addIfAllowed(new URL(document.referrer).origin);
    } catch {
      // Ignore malformed referrer.
    }
  }

  if (targets.length === 0) {
    for (const origin of allowedOriginSet) {
      targets.push(origin);
    }
  }

  return targets;
}

function sendObject(message) {
  if (!window.parent || window.parent === window) {
    return;
  }
  const targets = resolveInitialTargetOrigins();
  for (const targetOrigin of targets) {
    window.parent.postMessage(message, targetOrigin);
  }
}

function measureContentSize(explicitHeight, explicitWidth) {
  const docEl = document.documentElement;
  const body = document.body;
  const viewportWidth = Math.max(0, Math.round(window.innerWidth || docEl?.clientWidth || 0));

  let height = 0;
  if (typeof explicitHeight === "number" && Number.isFinite(explicitHeight) && explicitHeight > 0) {
    height = Math.ceil(explicitHeight);
  } else {
    const bodyRectHeight = body ? Math.ceil(body.getBoundingClientRect().height) : 0;
    const bodyScrollHeight = body ? body.scrollHeight : 0;
    const bodyOffsetHeight = body ? body.offsetHeight : 0;
    const docOffsetHeight = docEl ? docEl.offsetHeight : 0;
    height = Math.max(bodyRectHeight, bodyScrollHeight, bodyOffsetHeight, docOffsetHeight);
  }

  let width = 0;
  if (typeof explicitWidth === "number" && Number.isFinite(explicitWidth) && explicitWidth > 0) {
    width = Math.ceil(explicitWidth);
  } else if (body) {
    width = Math.max(Math.ceil(body.getBoundingClientRect().width), body.scrollWidth, body.offsetWidth);
  }

  const payload = { height, viewportWidth };
  if (width > 0) {
    payload.width = width;
  }
  return payload;
}

export function attach(allowedOrigins, maxBytes, onInboundJson) {
  detach();

  allowedOriginSet = new Set();
  if (Array.isArray(allowedOrigins)) {
    for (const entry of allowedOrigins) {
      const normalized = normalizeOrigin(entry);
      if (normalized) {
        allowedOriginSet.add(normalized);
      }
    }
  }

  maxMessageBytes = typeof maxBytes === "number" && maxBytes > 0 ? maxBytes : 1024 * 1024;
  inboundHandler = typeof onInboundJson === "function" ? onInboundJson : null;
  lockedParentOrigin = null;

  listener = (event) => {
    if (!window.parent || window.parent === window || event.source !== window.parent) {
      return;
    }

    const origin = normalizeOrigin(event.origin);
    if (!origin || !allowedOriginSet.has(origin)) {
      return;
    }

    if (lockedParentOrigin && origin !== lockedParentOrigin) {
      return;
    }

    if (event.data === null || typeof event.data !== "object" || typeof event.data.type !== "string") {
      return;
    }

    let serialized;
    try {
      serialized = JSON.stringify(event.data);
    } catch {
      return;
    }

    if (utf8Encoder.encode(serialized).byteLength > maxMessageBytes) {
      return;
    }

    if (!lockedParentOrigin) {
      lockedParentOrigin = origin;
    }

    if (inboundHandler) {
      Promise.resolve(inboundHandler(serialized)).catch(() => {
        // Handler reports protocol errors over postMessage.
      });
    }
  };

  window.addEventListener("message", listener);
}

export function postMessage(messageJson) {
  if (typeof messageJson !== "string") {
    return;
  }
  let parsed;
  try {
    parsed = JSON.parse(messageJson);
  } catch {
    return;
  }
  sendObject(parsed);
}

export function reportSurfaceResize(contentReady, explicitHeight, explicitWidth) {
  if (resizeTimerId !== null) {
    window.clearTimeout(resizeTimerId);
    resizeTimerId = null;
  }

  resizeTimerId = window.setTimeout(() => {
    resizeTimerId = null;
    const size = measureContentSize(explicitHeight, explicitWidth);
    size.contentReady = Boolean(contentReady);
    sendObject({
      type: "SURFACE_RESIZE",
      payload: size
    });
  }, 0);
}

export function setTheme(theme) {
  const normalized = theme === "dark" ? "dark" : "light";
  const docEl = document.documentElement;
  if (docEl) {
    docEl.setAttribute("data-a2ui-theme", normalized);
    docEl.setAttribute("data-theme", normalized);
    docEl.classList.toggle("dark-theme", normalized === "dark");
    docEl.style.colorScheme = normalized;
  }
  if (document.body) {
    document.body.classList.toggle("dark-theme", normalized === "dark");
  }
}

export function detach() {
  if (resizeTimerId !== null) {
    window.clearTimeout(resizeTimerId);
    resizeTimerId = null;
  }
  if (listener !== null) {
    window.removeEventListener("message", listener);
    listener = null;
  }
  inboundHandler = null;
  lockedParentOrigin = null;
}
