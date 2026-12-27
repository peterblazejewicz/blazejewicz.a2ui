import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { chromium } from "playwright";

const args = process.argv.slice(2);
const composerDist = args[0];
const blazorRoot = args[1];
const avaloniaRoot = args[2];

if (!composerDist || !blazorRoot || !avaloniaRoot) {
  console.error("Usage: node tools/verify-real-composer.mjs <composerBrowserDist> <blazorWwwroot> <avaloniaWwwroot>");
  process.exit(2);
}

for (const [label, dir] of [
  ["composerBrowserDist", composerDist],
  ["blazorWwwroot", blazorRoot],
  ["avaloniaWwwroot", avaloniaRoot]
]) {
  const indexPath = path.join(dir, "index.html");
  if (!fs.existsSync(indexPath)) {
    console.error(`Missing required ${label} entry point: ${indexPath}`);
    process.exit(2);
  }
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
          const resolvedDir = path.resolve(dir);
          const candidate = path.resolve(resolvedDir, rel);
          if (candidate === resolvedDir || candidate.startsWith(resolvedDir + path.sep)) {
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
      const expectedRendererPrefix = `${renderers.origin}${rendererPath}`;
      const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
      const page = await context.newPage();
      const pageErrors = [];
      const consoleErrors = [];
      const badRendererResponses = [];

      page.on("pageerror", (e) => pageErrors.push(String(e)));
      page.on("console", (msg) => {
        if (msg.type() === "error") {
          consoleErrors.push(msg.text());
        }
      });
      page.on("response", (res) => {
        if (res.url().startsWith(renderers.origin) && res.status() >= 400) {
          badRendererResponses.push(`${res.status()} ${res.url()}`);
        }
      });

      const formatDiagnostics = () =>
        JSON.stringify({ pageErrors, consoleErrors, badRendererResponses }, null, 2);

      try {
        const targetUrl = `${composer.origin}/?renderer=${encodeURIComponent(expectedRendererPrefix)}`;
        console.log(`[Composer Nightly] Verifying ${name}: ${targetUrl}`);
        await page.goto(targetUrl, { waitUntil: "domcontentloaded", timeout: 60000 });

        // Defensively accept the external-origin confirmation dialog when shown.
        const allowOriginBtn = page.locator("#allow-origin-btn");
        try {
          await allowOriginBtn.waitFor({ state: "visible", timeout: 3000 });
          console.log(`[Composer Nightly] ${name}: confirming external renderer origin dialog`);
          await allowOriginBtn.click();
        } catch {
          // Loopback origins are auto-allowed by Composer.
        }

        const demosLink = page.locator('a[href="/demos"]').first();
        await demosLink.waitFor({ state: "visible", timeout: 30000 });
        await demosLink.click();

        // Wait for either demo cards or an empty/error state banner.
        const outcome = await page.waitForFunction(() => {
          if (document.querySelectorAll(".demo-card").length > 0) {
            return "cards";
          }
          const empty = document.querySelector(".empty-title");
          if (empty) {
            return `empty:${(empty.textContent || "").trim()}`;
          }
          return false;
        }, { timeout: 30000 });
        const outcomeValue = await outcome.jsonValue();
        if (outcomeValue !== "cards") {
          throw new Error(`${name}: Demos page did not load cards (${outcomeValue}).\n${formatDiagnostics()}`);
        }

        // Wait for every demo card surface to finish loading (either measured or error).
        await page.waitForFunction(() => {
          const surfaces = Array.from(document.querySelectorAll(".demo-card-surface"));
          if (surfaces.length === 0) {
            return false;
          }
          return surfaces.every((s) =>
            s.getAttribute("aria-busy") === "false" &&
            (s.classList.contains("is-measured") || Boolean(s.querySelector(".demo-card-error")))
          );
        }, { timeout: 45000 });

        const demoState = await page.evaluate(() => {
          const cards = Array.from(document.querySelectorAll(".demo-card")).map((card) => {
            const title = (card.querySelector(".demo-card-title")?.textContent || "").trim();
            const surface = card.querySelector(".demo-card-surface");
            const iframe = card.querySelector("iframe");
            return {
              title,
              isError: card.classList.contains("is-error") || Boolean(card.querySelector(".demo-card-error")),
              isMeasured: Boolean(surface?.classList.contains("is-measured")),
              iframeSrc: iframe?.getAttribute("src") || ""
            };
          });
          return { cards };
        });

        console.log(`[Composer Nightly] ${name} Demos:`, JSON.stringify(demoState.cards));

        if (demoState.cards.length < 5) {
          throw new Error(`${name}: Expected at least 5 demo cards, found ${demoState.cards.length}: ${JSON.stringify(demoState.cards.map((c) => c.title))}\n${formatDiagnostics()}`);
        }

        const titles = demoState.cards.map((c) => c.title);
        for (const expectedTitle of ["Interactive Button", "Profile Form"]) {
          if (!titles.includes(expectedTitle)) {
            throw new Error(`${name}: Expected demo card '${expectedTitle}' missing. Found: ${JSON.stringify(titles)}\n${formatDiagnostics()}`);
          }
        }

        const errorCards = demoState.cards.filter((c) => c.isError);
        if (errorCards.length > 0) {
          throw new Error(`${name}: Demo card(s) failed to load: ${JSON.stringify(errorCards)}\n${formatDiagnostics()}`);
        }

        const unmeasuredCards = demoState.cards.filter((c) => !c.isMeasured);
        if (unmeasuredCards.length > 0) {
          throw new Error(`${name}: Demo card(s) did not report measured resize: ${JSON.stringify(unmeasuredCards)}\n${formatDiagnostics()}`);
        }

        const wrongOriginCards = demoState.cards.filter((c) => !c.iframeSrc.startsWith(expectedRendererPrefix));
        if (wrongOriginCards.length > 0) {
          throw new Error(`${name}: Demo card iframe(s) did not load from '${expectedRendererPrefix}': ${JSON.stringify(wrongOriginCards)}\n${formatDiagnostics()}`);
        }

        // Navigate to Components Gallery and toggle theme to verify SET_THEME handling.
        const galleryLink = page.locator('a[href="/gallery"]').first();
        await galleryLink.waitFor({ state: "visible", timeout: 15000 });
        await galleryLink.click();

        await page.waitForFunction(
          (prefix) => Array.from(document.querySelectorAll("iframe")).some((f) => (f.getAttribute("src") || "").startsWith(prefix)),
          expectedRendererPrefix,
          { timeout: 30000 }
        );

        const themeToggle = page.locator("button.theme-toggle-button").first();
        await themeToggle.waitFor({ state: "visible", timeout: 15000 });
        await themeToggle.click();
        await page.waitForTimeout(500);

        if (badRendererResponses.length > 0) {
          throw new Error(`${name}: Renderer HTTP errors:\n${formatDiagnostics()}`);
        }

        if (pageErrors.length > 0) {
          throw new Error(`${name}: Unhandled page errors:\n${formatDiagnostics()}`);
        }

        results.push({ name, ok: true, cards: demoState.cards.length, consoleErrors: consoleErrors.length });
      } catch (err) {
        await page.screenshot({ path: `composer-nightly-${name}.png`, fullPage: true });
        throw err;
      } finally {
        await context.close();
      }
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
