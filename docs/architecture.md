# Blazejewicz.A2Ui Architecture & Reference

This document details the protocol-to-renderer pipeline, threading and lifecycle guarantees, the 18 Basic Catalog `v1` components, built-in and opt-in functions, and WebAssembly hosting constraints.

For installation and tutorials, see [`README.md`](../README.md) and [`getting-started.md`](getting-started.md). For live project inventories and counts, see [`A2Ui.slnx`](../A2Ui.slnx) and [`A2Ui.Wasm.slnx`](../A2Ui.Wasm.slnx).

---

## 1. Architecture and Rendering Pipeline

An agent sends declarative A2UI JSON messages over a transport such as AG-UI SSE or A2A JSON-RPC, which `IVersionAdapter` normalizes into `SurfaceManager` and its reactive `DataModel`. The Blazor or Avalonia renderer subscribes to that surface state and renders native, validated UI controls without executing agent-supplied code. When the user interacts with a control, input changes write back to `DataModel` and button actions serialize into protocol envelopes sent back to the agent.

Core terms:
* **Surface** — a named UI region managed by `SurfaceManager` that holds one component tree and its state.
* **Catalog** — a versioned schema (such as Basic Catalog `v1` or a custom `@catalogId`) defining the allowed component types.
* **Data model** — the reactive JSON state backing a surface, addressed with RFC 6901 pointers like `/email`.

```mermaid
flowchart TD
    subgraph Transport["Agent Transport Layer"]
        SSE["AG-UI SSE Stream<br/>(Blazejewicz.AgUi.Protocol)"]
        A2A["A2A JSON-RPC 2.0<br/>(A2AAgentClient)"]
    end

    subgraph Bridge["Event Bridge (Blazejewicz.A2Ui.AgUi)"]
        EB["AgentEventBridge<br/>(Async Channel + IUiDispatcher)"]
    end

    subgraph Core["Protocol & Rendering Engine (Blazejewicz.A2Ui.Core)"]
        Adapter["IVersionAdapter<br/>(V09VersionAdapter / V10VersionAdapter)"]
        SM["SurfaceManager<br/>(Surface + CompositionValidator)"]
        DM["DataModel<br/>(RFC 6901 JSON Pointers)"]
        Functions["FunctionRegistry (13 + formatString)<br/>+ ExpressionParser + 12 opt-in helpers"]
        RPC["RpcHandler<br/>(Bidirectional Function Execution)"]
        Shared["Core.Rendering<br/>(CatalogRegistry, EvaluationSession, Policies)"]
    end

    subgraph Renderers["UI Renderers"]
        Avalonia["Blazejewicz.A2Ui.Avalonia<br/>(18 Controls + A2UiRenderer + A2UiSurface)"]
        Blazor["Blazejewicz.A2Ui.Blazor<br/>(18 Controls + A2UiSurface + a2ui-interop.js)"]
    end

    SSE --> EB
    EB --> Adapter
    A2A --> Adapter
    Adapter --> SM
    SM --> DM
    SM --> RPC
    SM --> Shared
    Shared --> Functions
    Shared --> Avalonia
    Shared --> Blazor
    Avalonia -- "InputHelper write-back" --> DM
    Blazor -- "InputValueCodec write-back" --> DM
    Avalonia -- "UserAction" --> RPC
    Blazor -- "ActionDispatcher" --> RPC
```

### Renderer Host Matrix

Both renderers run on `.NET 10` (`net10.0` LTS) over the shared `Blazejewicz.A2Ui.Core.Rendering` engine:

| Renderer Package | Web Target | Desktop / Mobile Target | Companion Composer Bridge (Preview) |
|---|---|---|---|
| `Blazejewicz.A2Ui.Blazor` (`0.8.0`) | ASP.NET Core Blazor (`Server`, `WebAssembly`, `Auto`, `Static SSR`) | Blazor Hybrid via `BlazorWebView` (`.NET MAUI`, `WPF`, `WinForms`; native .NET runtime, not WebAssembly — see [`getting-started.md §2.4`](getting-started.md#24-blazor-hybrid-maui-wpf-winforms)) | `Blazejewicz.A2Ui.Composer.Blazor` (`0.2.0-preview.1`, iframe bridge only) |
| `Blazejewicz.A2Ui.Avalonia` (`0.8.0`) | `Avalonia.Browser` (`WebAssembly`, `<canvas>`, partial ARIA) | `Avalonia.Desktop` (`Windows`, `macOS`, `Linux`; native UIA / NSAccessibility / AT-SPI2) | `Blazejewicz.A2Ui.Composer.Avalonia` (`0.2.0-preview.1`, iframe bridge only) |

---

## 2. Threading, Lifecycle, and Validation Guarantees

* **Threading and UI dispatch:** `AgentEventBridge` (`Blazejewicz.A2Ui.AgUi`) reads streaming events on a background `Channel<BaseEvent>` loop and marshals surface mutations through `IUiDispatcher` (`AvaloniaUiDispatcher` on Avalonia, `BlazorUiDispatcher` on Blazor), isolating subscriber exceptions. `SurfaceManager` synchronizes registry mutations under `System.Threading.Lock` and raises lifecycle events (`SurfaceCreated`, `ComponentsUpdated`, `DataModelUpdated`, `SurfaceDeleted`) outside the lock to prevent deadlocks; individual `Surface` and `DataModel` instances are not thread-safe, so `Process(...)` and reads/mutations must be serialized onto the owning UI thread.
* **In-place control updates:** `A2UiRenderer` (Avalonia) caches rendered controls by component ID and invokes `ICatalogEntry.Update()` (preserving focus on active input controls and resetting omitted properties) before falling back to `Create()`. On Blazor, `SurfaceStateTracker` coalesces burst surface mutations onto a single render pass on the owning `SynchronizationContext`.
* **Data binding and template expansion:** `DataModel` evaluates RFC 6901 JSON Pointers (`~0`/`~1` unescaping and `v1.0` `null` deletion) and version-scoped `DynamicValue` expressions (`@path`, `@call`, `@index`, `ObjectValue`), expanding `List` `children.template` items with per-index scoped contexts.
* **Security and validation:** Enforces Unicode Standard Annex 31 (UAX 31) identifier syntax (`Uax31Validator`), component hierarchy rules and cycle detection (`CompositionValidator`), linear-time portable regular expressions (`RegexSubset`), shared media URL scheme allowlisting (`MediaUrlPolicy` + Avalonia `MediaSecurityHelper`), and strict CSP compliance in Blazor (zero `MarkupString`, zero inline `style="..."` or scripts).
* **Shared renderer-agnostic engine (`Blazejewicz.A2Ui.Core.Rendering`):** Houses `IUiDispatcher`, `IUrlLauncher`, `CatalogRegistry<TEntry>`, `SurfaceEvaluationSession`, `SurfaceRpcCache`, `CheckEvaluator`, `ActionDispatcher`, `AccessibilityProjection`, `MediaUrlPolicy`, `IconResolver`, `InputValueCodec`, and `DataModelChangedEventArgs`. Neither renderer package references `AgUi.Protocol`.

---

## 3. Basic Catalog `v1` Components (18 Controls)

Both `Blazejewicz.A2Ui.Avalonia` and `Blazejewicz.A2Ui.Blazor` implement all 18 Basic Catalog `v1` components:

| Category | Components |
|----------|------------|
| Display | `Text`, `Image`, `Icon`, `Video`, `AudioPlayer`, `Divider` |
| Layout | `Row`, `Column`, `List`, `Card`, `Tabs`, `Modal` |
| Interactive | `Button`, `TextField`, `CheckBox`, `ChoicePicker`, `DateTimeInput`, `Slider` |

---

## 4. Built-in Functions (`FunctionRegistry` & `ExpressionParser`)

### Default Basic Catalog `v1` Functions (14 + `@index`)

By default, `FunctionRegistry.CreateDefault()` registers **13** Basic Catalog `v1` functions and `ExpressionParser` evaluates `formatString` / `${...}` interpolation (**14** Basic Catalog `v1` functions total, plus the `@index` scoped variable for `List` template expansion):

| Category | Functions |
|----------|-----------|
| Formatting | `formatNumber`, `formatCurrency`, `formatDate`, `formatString`, `pluralize` |
| Logical | `and`, `or`, `not` |
| Validation | `required`, `email`, `regex`, `length`, `numeric` |
| Action | `openUrl` |

### Opt-In Extended Helper Functions (12)

Applications can opt into **12** additional non-Basic helper functions via `FunctionRegistryExtensions.RegisterExtendedHelpers(FunctionRegistryBuilder)` (`src/A2Ui.Core/Functions/FunctionRegistryExtensions.cs`):

| Category | Opt-in Functions |
|----------|------------------|
| Formatting | `capitalize` |
| Arithmetic | `add`, `subtract`, `multiply`, `divide` |
| Comparison | `equals`, `not_equals`, `greater_than`, `less_than` |
| String | `contains`, `starts_with`, `ends_with` |

---

## 5. WebAssembly Hosting & A2UI Composer

The standalone static hosts under `samples/A2Ui.Blazor.Composer.Host/` and `samples/A2Ui.Avalonia.Composer.Host/` embed both renderers inside [A2UI Composer](https://github.com/a2ui-project/composer) using the preview `Blazejewicz.A2Ui.Composer*` packages (outside the `lock-step:a2ui` train). See [`composer-dx.md`](composer-dx.md) for local setup, `?preset=fluent2|composer`, `?catalog=sample`, and GitHub Pages constraints.

* **Recommended WASM publish settings:** `<PublishTrimmed>true</PublishTrimmed>`, `<TrimMode>full</TrimMode>`, `<InvariantGlobalization>true</InvariantGlobalization>`, `<InvariantTimezone>true</InvariantTimezone>`, and `<RunAOTCompilation>false</RunAOTCompilation>`. Building `A2Ui.Avalonia.Composer.Host` (`net10.0-browser`) requires `dotnet workload install wasm-tools-net10`.
* **Static hosting & CSP:** Serve from any subpath with `<base href="./" />`, `application/wasm` MIME type, and CSP allowing `script-src 'self' 'wasm-unsafe-eval'` and `style-src 'self'`.
* **Accessibility on WebAssembly:** Avalonia WebAssembly renders onto an HTML `<canvas>` and currently provides only **partial** ARIA accessibility support (desktop Avalonia on Windows UIA, macOS NSAccessibility, and Linux AT-SPI2 is unaffected). For accessible web deployments, prefer `Blazejewicz.A2Ui.Blazor`, which renders semantic HTML with WCAG 2.2 AA verification.
