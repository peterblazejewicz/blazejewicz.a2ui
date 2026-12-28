#!/usr/bin/env node
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import net from "node:net";
import { spawn, spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(scriptDir, "..");
const pinPath = path.join(repoRoot, "tests", "composer-pin.json");
const nvmrcPath = path.join(repoRoot, ".nvmrc");
const composerDir = path.join(repoRoot, ".composer-src");
const composerDist = path.join(composerDir, "shell", "dist", "a2ui-composer", "browser");
const stampPath = path.join(composerDir, ".a2ui-built-sha");

const HOSTS = {
  blazor: {
    prefix: "/a2ui/blazor/",
    project: "samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj",
    port: 5121,
    publishWwwroot: path.join(repoRoot, "samples", "A2Ui.Blazor.Composer.Host", "bin", "Release", "net10.0", "publish", "wwwroot"),
  },
  avalonia: {
    prefix: "/a2ui/avalonia/",
    project: "samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj",
    port: 5122,
    publishWwwroot: path.join(repoRoot, "samples", "A2Ui.Avalonia.Composer.Host", "bin", "Release", "net10.0-browser", "publish", "wwwroot"),
  },
};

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
  ".pdb": "application/octet-stream",
  ".ico": "image/x-icon",
};

function printHelp() {
  console.log(`Usage: node tools/composer-dev.mjs [options]

Options:
  --renderer blazor|avalonia|both   Which renderer host(s) to start/proxy (default: both)
  --port <n>                        Single loopback port on 127.0.0.1 (default: 4200)
  --published                       Serve trimmed Release publish/wwwroot/ instead of dotnet watch
  --custom-catalog                  Append ?catalog=sample to default renderer URL
  --route /demos|/gallery           Initial Composer route (default: /demos)
  --no-open                         Do not open the system browser
  --help, -h                        Show this help text`);
}

function parseArgs(argv) {
  const config = {
    renderer: "both",
    port: 4200,
    published: false,
    customCatalog: false,
    route: "/demos",
    openBrowser: true,
  };

  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    switch (arg) {
      case "--renderer": {
        const val = argv[++i];
        if (!val || !["blazor", "avalonia", "both"].includes(val)) {
          console.error(`composer-dev: --renderer must be blazor, avalonia, or both (got '${val ?? ""}')`);
          process.exit(2);
        }
        config.renderer = val;
        break;
      }
      case "--port": {
        const val = Number.parseInt(argv[++i] ?? "", 10);
        if (!Number.isInteger(val) || val < 1 || val > 65535) {
          console.error("composer-dev: --port must be an integer between 1 and 65535");
          process.exit(2);
        }
        config.port = val;
        break;
      }
      case "--published":
        config.published = true;
        break;
      case "--custom-catalog":
        config.customCatalog = true;
        break;
      case "--route": {
        const val = argv[++i];
        if (val !== "/demos" && val !== "/gallery") {
          console.error(`composer-dev: --route must be /demos or /gallery (got '${val ?? ""}')`);
          process.exit(2);
        }
        config.route = val;
        break;
      }
      case "--no-open":
        config.openBrowser = false;
        break;
      case "--help":
      case "-h":
        printHelp();
        process.exit(0);
        break;
      default:
        console.error(`composer-dev: unknown option '${arg}'`);
        printHelp();
        process.exit(2);
    }
  }

  return config;
}

function readPin() {
  const pin = JSON.parse(fs.readFileSync(pinPath, "utf8"));
  const nvmrcMajor = fs.existsSync(nvmrcPath)
    ? fs.readFileSync(nvmrcPath, "utf8").trim()
    : String(pin.nodeVersion);
  const expectedNodeMajor = Number.parseInt(nvmrcMajor || String(pin.nodeVersion), 10);
  if (!Number.isInteger(expectedNodeMajor)) {
    console.error("composer-dev: invalid Node major version in .nvmrc / tests/composer-pin.json");
    process.exit(2);
  }
  return { ...pin, expectedNodeMajor };
}

function invokeCommandSync(command, args, options = {}) {
  if (process.platform === "win32" && command.toLowerCase().endsWith(".cmd")) {
    const comSpec = process.env.ComSpec || "cmd.exe";
    return spawnSync(comSpec, ["/d", "/s", "/c", command, ...args], { ...options, shell: false });
  }

  return spawnSync(command, args, { ...options, shell: false });
}

const COREPACK_CMD = process.platform === "win32" ? "corepack.cmd" : "corepack";

function verifyPrerequisites(expectedNodeMajor) {
  const actualMajor = Number.parseInt(process.versions.node.split(".")[0], 10);
  if (actualMajor !== expectedNodeMajor) {
    console.error(
      `composer-dev: Node.js ${expectedNodeMajor}.x is required (found ${process.versions.node}). ` +
        `Install Node ${expectedNodeMajor} (for example via nvm/fnm/volta) and retry.`
    );
    process.exit(2);
  }

  const corepackCheck = invokeCommandSync(COREPACK_CMD, ["--version"], { stdio: "ignore" });
  if (corepackCheck.status !== 0) {
    console.error(
      "composer-dev: Corepack is required to run pinned Yarn for a2ui-project/composer. " +
        "Enable Corepack with 'corepack enable' and retry."
    );
    process.exit(2);
  }
}

function runChecked(command, args, cwd, label) {
  const res = invokeCommandSync(command, args, { cwd, stdio: "inherit" });
  if (res.error) {
    throw new Error(`${label} failed to start: ${res.error.message}`);
  }
  if (res.status !== 0) {
    throw new Error(`${label} failed with exit code ${res.status ?? 1}`);
  }
}

function ensureComposerBuilt(pin) {
  const hasBuiltDist = fs.existsSync(path.join(composerDist, "index.html"));
  const builtSha = fs.existsSync(stampPath) ? fs.readFileSync(stampPath, "utf8").trim() : "";
  if (hasBuiltDist && builtSha === pin.commit) {
    console.log(`[composer-dev] Using cached Composer build (${pin.commit.slice(0, 7)})`);
    return;
  }

  if (!fs.existsSync(path.join(composerDir, ".git"))) {
    console.log(`[composer-dev] Cloning pinned ${pin.repository} (${pin.commit.slice(0, 7)}) into .composer-src/ ...`);
    fs.rmSync(composerDir, { recursive: true, force: true });
    runChecked("git", ["clone", "--no-checkout", pin.repository, composerDir], repoRoot, "git clone composer");
  }

  const headCheck = spawnSync("git", ["-C", composerDir, "rev-parse", "HEAD"], { encoding: "utf8" });
  const currentHead = headCheck.status === 0 ? headCheck.stdout.trim() : "";
  const hasWorkingTree = fs.existsSync(path.join(composerDir, "package.json"));
  if (currentHead !== pin.commit || !hasWorkingTree) {
    console.log(`[composer-dev] Checking out Composer commit ${pin.commit.slice(0, 7)} ...`);
    const catCheck = spawnSync("git", ["-C", composerDir, "cat-file", "-e", `${pin.commit}^{commit}`], { stdio: "ignore" });
    if (catCheck.status !== 0) {
      runChecked("git", ["-C", composerDir, "fetch", "origin", pin.commit], repoRoot, "git fetch composer commit");
    }
    runChecked("git", ["-C", composerDir, "checkout", "--force", "--detach", pin.commit], repoRoot, "git checkout composer commit");
  }

  console.log("[composer-dev] Installing Composer dependencies (corepack yarn install --immutable) ...");
  runChecked(COREPACK_CMD, ["yarn", "install", "--immutable"], composerDir, "yarn install");
  console.log("[composer-dev] Building Composer (corepack yarn build) ...");
  runChecked(COREPACK_CMD, ["yarn", "build"], composerDir, "yarn build");

  if (!fs.existsSync(path.join(composerDist, "index.html"))) {
    throw new Error(`Expected Composer build output missing: ${path.join(composerDist, "index.html")}`);
  }

  fs.writeFileSync(stampPath, `${pin.commit}\n`, "utf8");
}

function getSelectedHostKeys(rendererMode) {
  if (rendererMode === "both") return ["blazor", "avalonia"];
  return [rendererMode];
}

function buildRendererCsp(origin, published) {
  const connectSrc = published ? "'self' https:" : "'self' https: ws://127.0.0.1:* wss://127.0.0.1:*";
  return `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src ${connectSrc}; frame-ancestors 'self' ${origin}`;
}

function acceptsEncoding(acceptHeader, encoding) {
  const target = encoding.toLowerCase();
  for (const part of String(acceptHeader || "").split(",")) {
    const [rawName, ...params] = part.trim().toLowerCase().split(";");
    if (rawName.trim() !== target) continue;
    const qParam = params.map((p) => p.trim()).find((p) => p.startsWith("q="));
    if (!qParam) return true;
    const q = Number.parseFloat(qParam.slice(2));
    return Number.isFinite(q) && q > 0;
  }
  return false;
}

function serveStaticFile(req, res, rootDir, relPath, { spaFallback = false, extraHeaders = {} } = {}) {
  const resolvedRoot = path.resolve(rootDir);
  const safeRel = relPath.replace(/^\/+/, "") || "index.html";
  let candidate = path.resolve(resolvedRoot, safeRel);
  if (candidate !== resolvedRoot && !candidate.startsWith(resolvedRoot + path.sep)) {
    res.writeHead(403, extraHeaders);
    res.end("Forbidden");
    return;
  }

  if (!fs.existsSync(candidate) || fs.statSync(candidate).isDirectory()) {
    if (spaFallback) {
      candidate = path.join(resolvedRoot, "index.html");
    } else {
      res.writeHead(404, extraHeaders);
      res.end("Not Found");
      return;
    }
  }

  if (!fs.existsSync(candidate)) {
    res.writeHead(404, extraHeaders);
    res.end("Not Found");
    return;
  }

  const ext = path.extname(candidate).toLowerCase();
  const headers = {
    ...extraHeaders,
    "Content-Type": MIME_TYPES[ext] || "application/octet-stream",
  };

  const acceptEnc = req.headers["accept-encoding"];
  const brCandidate = `${candidate}.br`;
  const gzCandidate = `${candidate}.gz`;
  if (acceptsEncoding(acceptEnc, "br") && fs.existsSync(brCandidate)) {
    headers["Content-Encoding"] = "br";
    headers["Vary"] = "Accept-Encoding";
    candidate = brCandidate;
  } else if (acceptsEncoding(acceptEnc, "gzip") && fs.existsSync(gzCandidate)) {
    headers["Content-Encoding"] = "gzip";
    headers["Vary"] = "Accept-Encoding";
    candidate = gzCandidate;
  }

  res.writeHead(200, headers);
  if (req.method === "HEAD") {
    res.end();
    return;
  }

  fs.createReadStream(candidate).pipe(res);
}

function proxyToBackend(req, res, targetPort, stripPrefix, extraHeaders) {
  const url = new URL(req.url || "/", "http://127.0.0.1");
  const forwardedPath = `/${url.pathname.slice(stripPrefix.length)}${url.search}`;
  const headers = { ...req.headers, host: `127.0.0.1:${targetPort}` };
  delete headers["accept-encoding"];

  const proxyReq = http.request(
    {
      hostname: "127.0.0.1",
      port: targetPort,
      path: forwardedPath,
      method: req.method,
      headers,
    },
    (proxyRes) => {
      const responseHeaders = { ...proxyRes.headers, ...extraHeaders };
      res.writeHead(proxyRes.statusCode || 502, responseHeaders);
      if (req.method === "HEAD") {
        proxyRes.resume();
        res.end();
        return;
      }

      proxyRes.pipe(res);
    }
  );

  proxyReq.on("error", (err) => {
    if (!res.headersSent) {
      res.writeHead(502, { ...extraHeaders, "Content-Type": "text/plain; charset=utf-8" });
      res.end(`Backend host on 127.0.0.1:${targetPort} unavailable: ${err.message}`);
    } else {
      res.destroy();
    }
  });

  req.pipe(proxyReq);
}

function proxyWebSocket(req, socket, head, targetPort, stripPrefix) {
  const upstreamPath = `/${(req.url || "/").slice(stripPrefix.length)}`;
  const upstream = net.connect(targetPort, "127.0.0.1", () => {
    const headerLines = [`${req.method} ${upstreamPath} HTTP/${req.httpVersion}`];
    for (let i = 0; i < req.rawHeaders.length; i += 2) {
      const key = req.rawHeaders[i];
      const val = key.toLowerCase() === "host" ? `127.0.0.1:${targetPort}` : req.rawHeaders[i + 1];
      headerLines.push(`${key}: ${val}`);
    }
    headerLines.push("", "");
    upstream.write(headerLines.join("\r\n"));
    if (head && head.length > 0) {
      upstream.write(head);
    }
    socket.pipe(upstream).pipe(socket);
  });

  upstream.on("error", () => socket.destroy());
  socket.on("error", () => upstream.destroy());
}

function waitForPort(port, child, label, timeoutMs = 60000) {
  const deadline = Date.now() + timeoutMs;
  return new Promise((resolve, reject) => {
    let settled = false;
    const finish = (err) => {
      if (settled) return;
      settled = true;
      if (err) reject(err);
      else resolve();
    };
    const onExit = (code) => finish(new Error(`${label} host exited early with code ${code ?? 1} before binding 127.0.0.1:${port}`));
    const onError = (err) => finish(new Error(`${label} host failed to start: ${err.message}`));
    child.once("exit", onExit);
    child.once("error", onError);

    const attempt = () => {
      if (settled) return;
      const req = http.get({ hostname: "127.0.0.1", port, path: "/", timeout: 1000 }, (res) => {
        res.resume();
        child.off("exit", onExit);
        child.off("error", onError);
        finish();
      });
      req.on("error", () => {
        if (settled) return;
        if (Date.now() > deadline) {
          child.off("exit", onExit);
          child.off("error", onError);
          finish(new Error(`Timed out waiting for host on 127.0.0.1:${port}`));
          return;
        }
        setTimeout(attempt, 350);
      });
      req.on("timeout", () => req.destroy());
    };
    attempt();
  });
}

function killProcessTree(child) {
  if (!child || child.exitCode !== null || !child.pid) {
    return;
  }

  if (process.platform === "win32") {
    spawnSync("taskkill", ["/PID", String(child.pid), "/T", "/F"], { stdio: "ignore" });
  } else {
    try {
      process.kill(-child.pid, "SIGTERM");
    } catch {
      child.kill("SIGTERM");
    }
  }
}

function openSystemBrowser(url) {
  if (process.platform === "win32") {
    spawn("cmd.exe", ["/c", "start", "", url], { detached: true, stdio: "ignore" }).unref();
  } else if (process.platform === "darwin") {
    spawn("open", [url], { detached: true, stdio: "ignore" }).unref();
  } else {
    spawn("xdg-open", [url], { detached: true, stdio: "ignore" }).unref();
  }
}

async function main() {
  const config = parseArgs(process.argv.slice(2));
  const pin = readPin();
  verifyPrerequisites(pin.expectedNodeMajor);
  ensureComposerBuilt(pin);

  const origin = `http://127.0.0.1:${config.port}`;
  const selectedKeys = getSelectedHostKeys(config.renderer);
  const children = [];
  let shuttingDown = false;

  const cleanup = () => {
    if (shuttingDown) return;
    shuttingDown = true;
    for (const child of children) {
      killProcessTree(child);
    }
  };

  process.on("exit", cleanup);
  for (const signal of ["SIGINT", "SIGTERM"]) {
    process.on(signal, () => {
      cleanup();
      process.exit(0);
    });
  }

  if (config.published) {
    for (const key of selectedKeys) {
      const indexFile = path.join(HOSTS[key].publishWwwroot, "index.html");
      if (!fs.existsSync(indexFile)) {
        console.error(`composer-dev: missing published output for ${key}: ${indexFile}`);
        console.error(`Run: dotnet publish ${HOSTS[key].project} --configuration Release`);
        process.exit(1);
      }
    }
  } else {
    const spawned = [];
    for (const key of selectedKeys) {
      const host = HOSTS[key];
      console.log(`[composer-dev] Starting dotnet watch for ${key} on http://127.0.0.1:${host.port} ...`);
      const child = spawn(
        "dotnet",
        ["watch", "run", "--project", host.project, "--launch-profile", "http", "--non-interactive"],
        {
          cwd: repoRoot,
          stdio: "inherit",
          detached: process.platform !== "win32",
        }
      );
      children.push(child);
      spawned.push({ key, host, child });
    }

    await Promise.all(spawned.map(({ key, host, child }) => waitForPort(host.port, child, key)));
  }

  const rendererCsp = buildRendererCsp(origin, config.published);
  const composerConfigBody = JSON.stringify({ allowedOrigins: [origin] });

  const server = http.createServer((req, res) => {
    let url;
    try {
      url = new URL(req.url || "/", origin);
    } catch {
      res.writeHead(400, { "Content-Type": "text/plain; charset=utf-8" });
      res.end("Bad Request");
      return;
    }

    if (url.pathname.endsWith("/composer-config.json")) {
      res.writeHead(200, {
        "Content-Type": "application/json; charset=utf-8",
        "Cache-Control": "no-store",
        "X-Content-Type-Options": "nosniff",
      });
      res.end(req.method === "HEAD" ? undefined : composerConfigBody);
      return;
    }

    for (const key of selectedKeys) {
      const host = HOSTS[key];
      if (url.pathname === host.prefix.slice(0, -1)) {
        res.writeHead(302, { Location: `${host.prefix}${url.search}` });
        res.end();
        return;
      }

      if (url.pathname.startsWith(host.prefix)) {
        const extraHeaders = {
          "Content-Security-Policy": rendererCsp,
          "X-Content-Type-Options": "nosniff",
        };
        if (config.published) {
          serveStaticFile(req, res, host.publishWwwroot, url.pathname.slice(host.prefix.length), {
            extraHeaders,
          });
        } else {
          proxyToBackend(req, res, host.port, host.prefix, extraHeaders);
        }
        return;
      }
    }

    serveStaticFile(req, res, composerDist, url.pathname, { spaFallback: true });
  });

  server.on("upgrade", (req, socket, head) => {
    if (config.published) {
      socket.destroy();
      return;
    }

    const url = new URL(req.url || "/", origin);
    for (const key of selectedKeys) {
      const host = HOSTS[key];
      if (url.pathname.startsWith(host.prefix)) {
        proxyWebSocket(req, socket, head, host.port, host.prefix);
        return;
      }
    }
    socket.destroy();
  });

  await new Promise((resolve, reject) => {
    server.once("error", reject);
    server.listen(config.port, "127.0.0.1", resolve);
  });

  const primaryHost = selectedKeys[0];
  const rendererTarget = `${origin}${HOSTS[primaryHost].prefix}${config.customCatalog ? "?catalog=sample" : ""}`;
  const launchUrl = `${origin}${config.route}?renderer=${encodeURIComponent(rendererTarget)}`;

  console.log(`[composer-dev] Listening on ${origin} (mode: ${config.published ? "published" : "watch"})`);
  for (const key of selectedKeys) {
    const target = `${origin}${HOSTS[key].prefix}${config.customCatalog ? "?catalog=sample" : ""}`;
    console.log(`[composer-dev]   ${key}: ${origin}${config.route}?renderer=${encodeURIComponent(target)}`);
  }
  console.log(`[composer-dev] Open: ${launchUrl}`);

  if (config.openBrowser) {
    openSystemBrowser(launchUrl);
  }
}

main().catch((err) => {
  console.error(`[composer-dev] ${err.message}`);
  process.exit(1);
});
