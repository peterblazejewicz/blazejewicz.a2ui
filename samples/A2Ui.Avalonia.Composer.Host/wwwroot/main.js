import { dotnet } from "./_framework/dotnet.js";

const rawPreset = new URLSearchParams(globalThis.location.search).get("preset");
const preset =
  typeof rawPreset === "string" && rawPreset.trim().toLowerCase() === "composer"
    ? "composer"
    : "fluent2";
document.documentElement.setAttribute("data-a2ui-preset", preset);

const { getConfig, runMain } = await dotnet
  .withDiagnosticTracing(false)
  .withApplicationArgumentsFromQuery()
  .create();

const config = getConfig();
await runMain(config.mainAssemblyName, [globalThis.location.href]);
