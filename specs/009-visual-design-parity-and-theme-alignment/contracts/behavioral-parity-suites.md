# Contract: Two-Suite Transitive Blind Behavioral Parity

**Scope**: `tests/A2Ui.Renderer.ContractTests/` + `tools/verify-behavioral-parity.mjs` + `.github/workflows/composer-nightly.yml`  
**Parity Chain**: `Upstream Angular (ng-basic-catalog) ≡ Blazor WASM` (Suite 1, Layer 4) **+** `Blazor ≡ Avalonia` (Suite 2, Tier 1/2) **⇒** `Upstream Angular ≡ Blazor ≡ Avalonia`.

---

## 1. Shared Declarative JSON Corpus

- **Path**: `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` (embedded/copied to output in `A2Ui.Renderer.ContractTests.csproj`).
- **Schema per scenario** (see `data-model.md` §9):
  - `scenarioId`: unique kebab-case identifier
  - `component`: Basic Catalog `v1` component name
  - `upstreamCompatible`: boolean (`false` strictly for `@checks` under pinned `00a78e4`; non-standard `Button.variant = "danger"` is removed in `0.8.0`)
  - `messages`: ordered `v1.0` A2UI wire JSON envelopes
  - `steps`: ordered blind interaction objects (`action` ∈ `setText | click | setChecked | filterChoices | selectChoices | setSlider | setDateTime | selectTab | closeModal`, targeting component by `componentId` + accessible `label` / `role` hint for Suite 1)
  - `expectations`: ordered blind outcome assertions (`kind` ∈ `labelVisible | textVisible | textAbsent | actionEmitted | modalOpen | nodeCount | valueEquals | validationVisible | errorBorder`)

## 2. Driver Extension (`IA2UiRendererTestDriver.cs`)

Add to `IRenderedSurfaceHandle`:

```csharp
/// <summary>Enters filter text into a filterable <c>ChoicePicker</c> search input.</summary>
Task FilterChoicesAsync(
    string componentId,
    string query,
    int? templateIndex = 0,
    CancellationToken cancellationToken = default
);
```

Implementations required:
- `AvaloniaHeadlessTestDriver.cs`: locates the filter `TextBox` (`choice-filter`) inside the `ChoicePicker` container and sets `Text = query` (flushing layout/dispatch).
- `BlazorBunitTestDriver.cs`: locates `input.a2ui-choice-picker-filter` inside the component node and invokes `InputAsync(new ChangeEventArgs { Value = query })`.
- `PlaywrightRendererTestDriver.cs`: locates `input.a2ui-choice-picker-filter` inside the component node and calls `FillAsync(query)`.

## 3. Suite 2 — Pure `.NET`, Node-Free (`Blazor ⇔ Avalonia`)

- **Runner**: `tests/A2Ui.Renderer.ContractTests/Suites/BasicCatalogBehavioralParityContractSuite.cs`
- **Coverage**: Executes **100%** of scenarios from `basic-catalog-behaviors.json` (`upstreamCompatible: true` and `false`), covering:
  - `TextField` persistent `label` after typing & `placeholder` separation
  - `DateTimeInput` 4-state matrix (`(false, false)` omitted default renders no input, `(true, false)`, `(false, true)`, `(true, true)` dual write-back)
  - `ChoicePicker` 8 orthogonal modes + live `FilterChoicesAsync`
  - `Slider` persistent `label` + live numeric readout updating on interaction and model updates
  - `Button` failing `@checks` rendered visibly below the button (not tooltip-only)
  - Custom-token + custom-variant (`secondary`) passthrough verified in internal Blazor (strict-CSP CSS) and Avalonia (scoped XAML + brush resources) functional tests with zero C# changes
  - `AudioPlayer.description` visible & inline `data:` base64 strings never dumped in visible text
  - Multi-block Markdown headings/list items (links/images stripped)
  - `Image` omitted/unrecognized `variant` defaulting to `mediumFeature`
- **Wired into**: `AvaloniaContractTests.cs` and `BlazorContractTests.cs` (real-browser Blazor parity is executed by Suite 1 in `tools/verify-behavioral-parity.mjs`).

## 4. Suite 1 — Layer 4, Node + Playwright (`Upstream Angular ⇔ Blazor WASM`)

- **Script**: `tools/verify-behavioral-parity.mjs`
- **CLI signature** (matching `tools/verify-real-composer.mjs`):
  ```bash
  node tools/verify-behavioral-parity.mjs <composerBrowserDist> <blazorWwwroot> <avaloniaWwwroot>
  ```
- **Behavior**:
  1. Loads `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` and filters `upstreamCompatible === true`.
  2. Serves Upstream Composer (`composerBrowserDist`), Blazor WASM (`blazorWwwroot`), and Avalonia WASM (`avaloniaWwwroot`) locally on `127.0.0.1` with strict CSP headers (matching `tools/verify-real-composer.mjs`).
  3. Runs every `upstreamCompatible` scenario **identically and blindly** via Playwright ARIA roles, accessible labels, visible text, and `USER_ACTION` postMessage assertions against **both** Upstream Angular (`ng-basic-catalog`) and Blazor WASM Composer Host (zero `data-a2ui-id` selectors!).
  4. For Avalonia WASM (`<canvas>`), sends the same `RENDER_A2UI` payloads and asserts `RENDER_SUCCESS` + `SURFACE_RESIZE` (`contentReady: true`, finite positive height) with zero console/page errors.
  5. Exits non-zero with a scenario-by-scenario diff table on any mismatch.
- **CI integration**: Add a step in `.github/workflows/composer-nightly.yml` right after `Run Layer 4 Real Composer verification` (zero impact on Tier 0/1/2 Node-free CI jobs).
