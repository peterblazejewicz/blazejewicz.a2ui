import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";

const args = process.argv.slice(2);
const composerDist = args[0];
const blazorRoot = args[1];
const avaloniaRoot = args[2];

if (!composerDist || !blazorRoot || !avaloniaRoot) {
  console.error("Usage: node tools/verify-behavioral-parity.mjs <composerBrowserDist> <blazorWwwroot> <avaloniaWwwroot>");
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

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const CORPUS_PATH = path.resolve(SCRIPT_DIR, "../tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json");
const corpus = JSON.parse(fs.readFileSync(CORPUS_PATH, "utf8"));
const scenarios = corpus.scenarios.filter((s) => s.upstreamCompatible === true);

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

function startStaticServer(routes, { headersFn = null, customHandler = null, spaFallback = false } = {}) {
  return new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      const url = new URL(req.url || "/", "http://127.0.0.1");
      const headers = headersFn ? headersFn(url.pathname) : {};
      for (const [k, v] of Object.entries(headers)) {
        res.setHeader(k, v);
      }

      if (customHandler && customHandler(req, res, url)) {
        return;
      }

      if (url.pathname.endsWith("/composer-config.json")) {
        res.setHeader("Content-Type", "application/json; charset=utf-8");
        res.end(JSON.stringify({ allowedOrigins: [globalThis.__parityOrigin] }));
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

      if (target && fs.existsSync(target) && fs.statSync(target).isDirectory()) {
        const dirIndex = path.join(target, "index.html");
        if (fs.existsSync(dirIndex)) {
          target = dirIndex;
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

function escapeHtmlAttr(value) {
  return String(value).replace(/&/g, "&amp;").replace(/"/g, "&quot;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
}

function buildHostHtml(rendererUrl, targetOrigin) {
  const safeUrl = escapeHtmlAttr(rendererUrl);
  const safeOriginJson = JSON.stringify(targetOrigin);
  return `<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <title>A2UI Behavioral Parity Harness</title>
  <script>
    const expectedOrigin = ${safeOriginJson};
    window.__a2uiEvents = [];
    window.addEventListener("message", (event) => {
      const frame = document.getElementById("host");
      if (!frame || event.source !== frame.contentWindow || event.origin !== expectedOrigin) {
        return;
      }
      if (event.data && typeof event.data === "object") {
        window.__a2uiEvents.push(event.data);
      }
    });
    window.__sendA2Ui = (message) => {
      const frame = document.getElementById("host");
      if (frame && frame.contentWindow) {
        frame.contentWindow.postMessage(message, expectedOrigin);
      }
    };
  </script>
</head>
<body>
  <iframe id="host" src="${safeUrl}" width="1024" height="768"></iframe>
</body>
</html>`;
}

async function waitForReady(page) {
  await page.waitForFunction(
    () => window.__a2uiEvents.some((e) => e.type === "RENDERER_READY" || e.type === "READY"),
    { timeout: 30000 }
  );
}

async function sendAndAwaitRender(page, scenario) {
  const renderId = `parity-${scenario.scenarioId}-${Date.now()}`;
  const beforeCount = await page.evaluate(() => window.__a2uiEvents.length);
  await page.evaluate(
    ({ id, payload }) => {
      window.__sendA2Ui({ type: "RENDER_A2UI", renderId: id, payload });
    },
    { id: renderId, payload: scenario.messages }
  );

  await page.waitForFunction(
    ({ startIdx, id }) => {
      const events = window.__a2uiEvents.slice(startIdx);
      return events.some((e) => (e.type === "RENDER_SUCCESS" && (!e.renderId || e.renderId === id)) || e.type === "RENDER_ERROR");
    },
    { startIdx: beforeCount, id: renderId },
    { timeout: 30000 }
  );

  const errorEvent = await page.evaluate(
    ({ startIdx }) => window.__a2uiEvents.slice(startIdx).find((e) => e.type === "RENDER_ERROR") || null,
    { startIdx: beforeCount }
  );
  if (errorEvent) {
    throw new Error(`RENDER_ERROR: ${JSON.stringify(errorEvent)}`);
  }

  return beforeCount;
}

function stripTimeOffset(value) {
  return value.replace(/(?:Z|[+-]\d{2}:?\d{2})$/i, "");
}

async function executeBlindStep(frame, step) {
  const label = step.label || "";
  switch (step.action) {
    case "click":
      await frame.getByRole("button", { name: label }).first().click({ timeout: 10000 });
      break;
    case "setText":
      await frame.getByRole("textbox", { name: label }).first().fill(String(step.value), { timeout: 10000 });
      break;
    case "setChecked": {
      const cb = frame.getByRole("checkbox", { name: label }).first();
      await cb.setChecked(Boolean(step.checked), { timeout: 10000 });
      break;
    }
    case "filterChoices":
      await frame
        .getByRole("searchbox")
        .or(frame.getByLabel("Filter options"))
        .or(frame.getByPlaceholder("Filter options..."))
        .first()
        .fill(String(step.query), { timeout: 10000 });
      break;
    case "selectChoices": {
      const targets = Array.isArray(step.labels) && step.labels.length > 0 ? step.labels : (step.values || []);
      for (const target of targets) {
        const name = String(target);
        const btn = frame.getByRole("button", { name }).first();
        if ((await btn.count()) > 0) {
          await btn.click({ timeout: 10000 });
          continue;
        }
        const radio = frame.getByRole("radio", { name }).first();
        if ((await radio.count()) > 0) {
          await radio.check({ timeout: 10000 });
          continue;
        }
        await frame.getByRole("checkbox", { name }).first().check({ timeout: 10000 });
      }
      break;
    }
    case "setSlider": {
      const slider = frame
        .getByRole("slider", { name: label })
        .or(frame.locator('input[type="range"]'))
        .first();
      await slider.fill(String(step.numberValue), { timeout: 10000 });
      await slider.dispatchEvent("input");
      await slider.dispatchEvent("change");
      break;
    }
    case "setDateTime": {
      const raw = String(step.value).trim();
      const dateInput = frame.locator('input[type="date"]').first();
      const timeInput = frame.locator('input[type="time"]').first();
      const hasDate = (await dateInput.count()) > 0;
      const hasTime = (await timeInput.count()) > 0;
      if (hasDate && hasTime && /[Tt ]/.test(raw)) {
        const [d, t] = raw.split(/[Tt ]/);
        await dateInput.fill(d, { timeout: 10000 });
        await timeInput.fill(stripTimeOffset(t), { timeout: 10000 });
      } else if (hasDate) {
        await dateInput.fill(raw, { timeout: 10000 });
      } else if (hasTime) {
        await timeInput.fill(stripTimeOffset(raw), { timeout: 10000 });
      }
      break;
    }
    case "selectTab":
      await frame
        .getByRole("tab", { name: label })
        .or(frame.getByRole("button", { name: label }))
        .first()
        .click({ timeout: 10000 });
      break;
    case "closeModal":
      await frame.getByRole("button", { name: /close/i }).first().click({ timeout: 10000 });
      break;
    default:
      throw new Error(`Unsupported step action '${step.action}'`);
  }
}

async function assertBlindExpectation(page, frame, eventStartIdx, exp) {
  switch (exp.kind) {
    case "textVisible":
    case "labelVisible": {
      await frame.getByText(exp.text, { exact: false }).first().waitFor({ state: "visible", timeout: 10000 });
      break;
    }
    case "textAbsent": {
      const bodyText = await frame.locator("body").innerText();
      if (bodyText.includes(exp.text)) {
        throw new Error(`Forbidden text '${exp.text}' appeared in rendered output`);
      }
      break;
    }
    case "actionEmitted": {
      await page.waitForFunction(
        ({ startIdx, name }) =>
          window.__a2uiEvents.slice(startIdx).some((e) => {
            if (e.type !== "SEND_TO_SERVER" && e.type !== "USER_ACTION") return false;
            const actionName = e.payload?.action?.name || e.action?.name || e.name;
            return actionName === name;
          }),
        { startIdx: eventStartIdx, name: exp.name },
        { timeout: 10000 }
      );
      break;
    }
    case "modalOpen": {
      const dialog = frame.getByRole("dialog").first();
      await dialog.waitFor({ state: exp.expected ? "visible" : "hidden", timeout: 10000 });
      break;
    }
    case "valueEquals":
    case "nodeCount":
    case "validationVisible":
    case "errorBorder":
      // Model-pointer and internal check assertions are enforced by the .NET contract suite.
      break;
    default:
      throw new Error(`Unsupported expectation kind '${exp.kind}'`);
  }
}

async function runDomParityTarget(browser, harnessUrl, targetName, rendererOrigin) {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  const page = await context.newPage();
  const failures = [];
  const pageErrors = [];
  const consoleErrors = [];
  const badResponses = [];
  page.on("pageerror", (e) => pageErrors.push(String(e)));
  page.on("console", (msg) => {
    if (msg.type() === "error") consoleErrors.push(msg.text());
  });
  page.on("response", (res) => {
    if (res.url().startsWith(rendererOrigin) && res.status() >= 400) {
      badResponses.push(`${res.status()} ${res.url()}`);
    }
  });

  try {
    await page.route("https://example.com/**", (route) => route.fulfill({ status: 204, body: "" }));
    await page.goto(harnessUrl, { waitUntil: "domcontentloaded", timeout: 60000 });
    await waitForReady(page);
    const frameHandle = await page.locator("#host").elementHandle();
    const frame = await frameHandle.contentFrame();
    if (!frame) {
      throw new Error(`${targetName}: failed to acquire iframe contentFrame`);
    }

    for (const scenario of scenarios) {
      try {
        const startIdx = await sendAndAwaitRender(page, scenario);
        for (const step of scenario.steps || []) {
          await executeBlindStep(frame, step);
        }
        for (const exp of scenario.expectations || []) {
          await assertBlindExpectation(page, frame, startIdx, exp);
        }
        console.log(`[Behavioral Parity] PASS ${targetName} :: ${scenario.scenarioId}`);
      } catch (err) {
        failures.push({ target: targetName, scenarioId: scenario.scenarioId, error: String(err) });
        console.error(`[Behavioral Parity] FAIL ${targetName} :: ${scenario.scenarioId} -> ${err.message || err}`);
      }
    }

    if (badResponses.length > 0) {
      failures.push({ target: targetName, scenarioId: "<http>", error: badResponses.join("\n") });
    }
    if (consoleErrors.length > 0) {
      failures.push({ target: targetName, scenarioId: "<console>", error: consoleErrors.join("\n") });
    }
    if (pageErrors.length > 0) {
      failures.push({ target: targetName, scenarioId: "<pageerror>", error: pageErrors.join("\n") });
    }
  } finally {
    await context.close();
  }

  return failures;
}

async function runAvaloniaHealthTarget(browser, harnessUrl, rendererOrigin) {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  const page = await context.newPage();
  const failures = [];
  const pageErrors = [];
  const consoleErrors = [];
  const badResponses = [];
  page.on("pageerror", (e) => pageErrors.push(String(e)));
  page.on("console", (msg) => {
    if (msg.type() === "error") consoleErrors.push(msg.text());
  });
  page.on("response", (res) => {
    if (res.url().startsWith(rendererOrigin) && res.status() >= 400) {
      badResponses.push(`${res.status()} ${res.url()}`);
    }
  });

  try {
    await page.route("https://example.com/**", (route) => route.fulfill({ status: 204, body: "" }));
    await page.goto(harnessUrl, { waitUntil: "domcontentloaded", timeout: 60000 });
    await waitForReady(page);

    for (const scenario of scenarios) {
      try {
        const startIdx = await sendAndAwaitRender(page, scenario);
        await page.waitForFunction(
          ({ startIdx: idx }) =>
            window.__a2uiEvents.slice(idx).some(
              (e) =>
                e.type === "SURFACE_RESIZE" &&
                e.payload?.contentReady === true &&
                Number.isFinite(e.payload?.height) &&
                e.payload.height > 0
            ),
          { startIdx },
          { timeout: 15000 }
        );
        console.log(`[Behavioral Parity] PASS avalonia-wasm :: ${scenario.scenarioId}`);
      } catch (err) {
        failures.push({ target: "avalonia-wasm", scenarioId: scenario.scenarioId, error: String(err) });
        console.error(`[Behavioral Parity] FAIL avalonia-wasm :: ${scenario.scenarioId} -> ${err.message || err}`);
      }
    }

    if (badResponses.length > 0) {
      failures.push({ target: "avalonia-wasm", scenarioId: "<http>", error: badResponses.join("\n") });
    }
    if (consoleErrors.length > 0) {
      failures.push({ target: "avalonia-wasm", scenarioId: "<console>", error: consoleErrors.join("\n") });
    }
    if (pageErrors.length > 0) {
      failures.push({ target: "avalonia-wasm", scenarioId: "<pageerror>", error: pageErrors.join("\n") });
    }
  } finally {
    await context.close();
  }

  return failures;
}

async function run() {
  const composer = await startStaticServer([["/", composerDist]], {
    spaFallback: true,
    customHandler: (_req, res, url) => {
      if (url.pathname === "/harness/angular") {
        res.setHeader("Content-Type", "text/html; charset=utf-8");
        res.end(buildHostHtml(`${globalThis.__composerOrigin}/samples/ng-basic-catalog/`, globalThis.__composerOrigin));
        return true;
      }
      return false;
    }
  });
  globalThis.__composerOrigin = composer.origin;
  const hostServer = await startStaticServer(
    [
      ["/a2ui/blazor/", blazorRoot],
      ["/a2ui/avalonia/", avaloniaRoot]
    ],
    {
      headersFn: (pathname) => {
        if (pathname.startsWith("/a2ui/")) {
          return {
            "Content-Security-Policy": `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:; frame-ancestors 'self'`,
            "X-Content-Type-Options": "nosniff"
          };
        }
        return {};
      },
      customHandler: (_req, res, url) => {
        if (url.pathname === "/harness/blazor") {
          res.setHeader("Content-Type", "text/html; charset=utf-8");
          res.end(buildHostHtml(`${globalThis.__parityOrigin}/a2ui/blazor/`, globalThis.__parityOrigin));
          return true;
        }
        if (url.pathname === "/harness/avalonia") {
          res.setHeader("Content-Type", "text/html; charset=utf-8");
          res.end(buildHostHtml(`${globalThis.__parityOrigin}/a2ui/avalonia/`, globalThis.__parityOrigin));
          return true;
        }
        return false;
      }
    }
  );
  globalThis.__parityOrigin = hostServer.origin;

  const browser = await chromium.launch({ headless: true });
  try {
    const failures = [
      ...(await runDomParityTarget(browser, `${composer.origin}/harness/angular`, "upstream-angular", composer.origin)),
      ...(await runDomParityTarget(browser, `${hostServer.origin}/harness/blazor`, "blazor-wasm", hostServer.origin)),
      ...(await runAvaloniaHealthTarget(browser, `${hostServer.origin}/harness/avalonia`, hostServer.origin))
    ];

    if (failures.length > 0) {
      console.error("\n[Behavioral Parity] Summary of failures:");
      for (const f of failures) {
        console.error(`  - ${f.target} :: ${f.scenarioId}: ${f.error}`);
      }
      process.exitCode = 1;
      return;
    }

    console.log(`\n[Behavioral Parity] All ${scenarios.length} upstream-compatible scenarios passed.`);
  } finally {
    await browser.close();
    hostServer.server.close();
    composer.server.close();
  }
}

run().catch((err) => {
  console.error(err);
  process.exit(1);
});
