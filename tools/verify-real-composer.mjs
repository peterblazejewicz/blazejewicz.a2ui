import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { chromium } from "playwright";

const args = process.argv.slice(2);
const composerDist = args[0];
const blazorRoot = args[1];
const avaloniaRoot = args[2];

if (!composerDist || !blazorRoot || !avaloniaRoot) {
  console.error("Usage: node tools/verify-real-composer.mjs <composerDist> <blazorWwwroot> <avaloniaWwwroot>");
  process.exit(2);
}

const MIME_TYPES = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".mjs": "text/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".wasm": "application/wasm",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".woff2": "font/woff2",
  ".ttf": "font/ttf",
  ".dat": "application/octet-stream",
  ".blat": "application/octet-stream",
  ".webcil": "application/octet-stream",
  ".ico": "image/x-icon"
};

function startStaticServer(routes, { headersFn = null, spaFallback = false } = {}) {
  return new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      const url = new URL(req.url || "/", "http://127.0.0.1");
      const headers = headersFn ? headersFn(url.pathname) : {};
      for (const [k, v] of Object.entries(headers)) {
        res.setHeader(k, v);
      }

      if (url.pathname.endsWith("/composer-config.json")) {
        res.setHeader("Content-Type", "application/json; charset=utf-8");
        res.end(JSON.stringify({ allowedOrigins: [globalThis.__composerOrigin] }));
        return;
      }

      let target = null;
      for (const [prefix, dir] of routes) {
        if (url.pathname.startsWith(prefix)) {
          let rel = url.pathname.slice(prefix.length).replace(/^\/+/, "");
          if (!rel) rel = "index.html";
          const candidate = path.resolve(dir, rel);
          if (candidate.startsWith(path.resolve(dir))) {
            target = candidate;
            break;
          }
        }
      }

      if (!target || !fs.existsSync(target) || fs.statSync(target).isDirectory()) {
        if (spaFallback) {
          const fallback = path.join(routes[0][1], "index.html");
          if (fs.existsSync(fallback)) {
            res.setHeader("Content-Type", "text/html; charset=utf-8");
            fs.createReadStream(fallback).pipe(res);
            return;
          }
        }
        res.statusCode = 404;
        res.end("Not Found");
        return;
      }

      const ext = path.extname(target).toLowerCase();
      res.setHeader("Content-Type", MIME_TYPES[ext] || "application/octet-stream");
      const acceptEnc = String(req.headers["accept-encoding"] || "");
      const brTarget = target + ".br";
      if (acceptEnc.includes("br") && fs.existsSync(brTarget)) {
        res.setHeader("Content-Encoding", "br");
        res.setHeader("Vary", "Accept-Encoding");
        fs.createReadStream(brTarget).pipe(res);
        return;
      }

      fs.createReadStream(target).pipe(res);
    });

    server.listen(0, "127.0.0.1", () => {
      const addr = server.address();
      resolve({ server, origin: `http://127.0.0.1:${addr.port}` });
    });
  });
}

async function run() {
  const composer = await startStaticServer([["/", composerDist]], { spaFallback: true });
  globalThis.__composerOrigin = composer.origin;

  const renderers = await startStaticServer(
    [
      ["/a2ui/blazor/", blazorRoot],
      ["/a2ui/avalonia/", avaloniaRoot]
    ],
    {
      headersFn: () => ({
        "Content-Security-Policy": `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:; frame-ancestors 'self' ${composer.origin}`,
        "X-Content-Type-Options": "nosniff"
      })
    }
  );

  const browser = await chromium.launch({ headless: true });
  const results = [];
  try {
    for (const [name, rendererPath] of [
      ["blazor", "/a2ui/blazor/"],
      ["avalonia", "/a2ui/avalonia/"]
    ]) {
      const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
      const page = await context.newPage();
      const errors = [];
      page.on("pageerror", (e) => errors.push(String(e)));

      const targetUrl = `${composer.origin}/?rendererUrl=${encodeURIComponent(`${renderers.origin}${rendererPath}`)}`;
      console.log(`[Composer Nightly] Verifying ${name}: ${targetUrl}`);
      await page.goto(targetUrl, { waitUntil: "networkidle", timeout: 60000 });
      await page.waitForTimeout(5000);

      // Assert the Demos view and the previously failing "Interactive Button" demo card both render.
      const demosLink = page.getByRole("link", { name: /demos/i }).first();
      if (!(await demosLink.count())) {
        await page.screenshot({ path: `composer-nightly-${name}.png`, fullPage: true });
        throw new Error(`${name}: Demos link was not found in Composer UI.`);
      }
      await demosLink.click();
      await page.waitForTimeout(10000);
      const bodyText = await page.locator("body").innerText();
      const hasInteractiveButton = bodyText.includes("Interactive Button");
      console.log(`[Composer Nightly] ${name} Demos wall contains 'Interactive Button': ${hasInteractiveButton}`);
      if (!hasInteractiveButton) {
        await page.screenshot({ path: `composer-nightly-${name}.png`, fullPage: true });
        throw new Error(`${name}: 'Interactive Button' demo card did not render on the Demos wall.`);
      }

      if (errors.length > 0) {
        await page.screenshot({ path: `composer-nightly-${name}.png`, fullPage: true });
        throw new Error(`${name} page errors:\n${errors.join("\n")}`);
      }

      results.push({ name, ok: true });
      await context.close();
    }
  } finally {
    await browser.close();
    renderers.server.close();
    composer.server.close();
  }

  console.log("[Composer Nightly] Results:", JSON.stringify(results));
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
