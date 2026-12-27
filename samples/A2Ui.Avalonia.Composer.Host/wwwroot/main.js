import { dotnet } from "./_framework/dotnet.js";

const { getConfig, runMain } = await dotnet
  .withDiagnosticTracing(false)
  .withApplicationArgumentsFromQuery()
  .create();

const config = getConfig();
await runMain(config.mainAssemblyName, [globalThis.location.href]);
