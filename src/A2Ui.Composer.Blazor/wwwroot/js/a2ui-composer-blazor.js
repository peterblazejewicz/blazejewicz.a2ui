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

export { postMessage, reportSurfaceResize, setTheme, detach };
