function inferMimeType(uri) {
  const pathOnly = uri.split("?")[0].toLowerCase();
  if (pathOnly.endsWith(".wasm")) return "application/wasm";
  if (pathOnly.endsWith(".json")) return "application/json";
  if (pathOnly.endsWith(".js") || pathOnly.endsWith(".mjs")) return "text/javascript";
  return "application/octet-stream";
}

function isScriptOrConfig(type, uri) {
  if (type === "dotnetjs" || type === "configuration") {
    return true;
  }

  const pathOnly = uri.split("?")[0].toLowerCase();
  return pathOnly.endsWith(".js") || pathOnly.endsWith(".mjs") || pathOnly.endsWith("blazor.boot.json");
}

function toGzipUri(uri) {
  const q = uri.indexOf("?");
  return q >= 0 ? `${uri.slice(0, q)}.gz${uri.slice(q)}` : `${uri}.gz`;
}

async function serverEncodesFramework() {
  try {
    const res = await fetch("_framework/dotnet.js", { method: "HEAD" });
    const enc = (res.headers.get("content-encoding") || "").toLowerCase();
    return enc.includes("br") || enc.includes("gzip");
  } catch {
    return false;
  }
}

async function fetchDecompressedGzip(defaultUri) {
  try {
    const gzRes = await fetch(toGzipUri(defaultUri));
    const contentType = (gzRes.headers.get("content-type") || "").toLowerCase();
    if (gzRes.ok && gzRes.body && !contentType.startsWith("text/html")) {
      const headers = { "Content-Type": inferMimeType(defaultUri) };
      if (gzRes.headers.get("content-encoding")) {
        return new Response(gzRes.body, { headers });
      }

      const stream = gzRes.body.pipeThrough(new DecompressionStream("gzip"));
      return new Response(stream, { headers });
    }

    if (gzRes.body) {
      gzRes.body.cancel().catch(() => {});
    }
  } catch {
    // Fall back to the uncompressed asset when .gz is absent or cannot be streamed.
  }

  return fetch(defaultUri);
}

function showStandaloneNotice() {
  const notice = document.getElementById("a2ui-standalone-notice");
  // <base href="./"> would drop the query from a plain "#main" link and load the page again.
  notice.querySelector(".site-skip-link").href = `${globalThis.location.href.split("#")[0]}#main`;

  // Added here and not in the page, so that Composer does not download the styles and fonts.
  const styles = document.createElement("link");
  styles.rel = "stylesheet";
  styles.href = "css/host-page.css";
  styles.onload = styles.onerror = () => {
    notice.hidden = false;
  };
  document.head.append(styles);
}

async function boot() {
  if (globalThis.parent === globalThis) {
    document.documentElement.classList.add("a2ui-standalone");
    showStandaloneNotice();
    return;
  }

  const rawPreset = new URLSearchParams(globalThis.location.search).get("preset");
  const preset =
    typeof rawPreset === "string" && rawPreset.trim().toLowerCase() === "composer"
      ? "composer"
      : "fluent2";
  document.documentElement.setAttribute("data-a2ui-preset", preset);

  const canDecompress = typeof DecompressionStream === "function";
  const alreadyCompressed = canDecompress ? await serverEncodesFramework() : true;
  const { dotnet } = await import("./_framework/dotnet.js");

  let builder = dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery();

  if (canDecompress && !alreadyCompressed) {
    builder = builder.withResourceLoader((type, _name, defaultUri) => {
      if (isScriptOrConfig(type, defaultUri)) {
        return defaultUri;
      }

      return fetchDecompressedGzip(defaultUri);
    });
  }

  const { getConfig, runMain } = await builder.create();
  const config = getConfig();
  await runMain(config.mainAssemblyName, [globalThis.location.href]);
}

boot();
