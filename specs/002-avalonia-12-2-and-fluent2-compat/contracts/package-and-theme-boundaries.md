# Contract: Package Versions, Theme Boundaries, and Release Train

**Feature**: `002-avalonia-12-2-and-fluent2-compat`  
**Date**: 2026-12-27

---

## 1. Central Package Management (`Directory.Packages.props`)

| Package ID | `0.4.0` Baseline | Milestone 2 Pin | Allowed Consumer Scope |
|------------|------------------|-----------------|------------------------|
| `Avalonia` | `12.1.5` | `12.2.2` | `src/`, `samples/`, `tests/` |
| `Avalonia.Browser` | `12.1.5` | `12.2.2` | `samples/A2Ui.Avalonia.Composer.Host` |
| `Avalonia.Desktop` | `12.1.5` | `12.2.2` | `samples/A2Ui.Avalonia.Gallery`, `samples/A2Ui.Avalonia.Shell` |
| `Avalonia.Fonts.Inter` | `12.1.5` | `12.2.2` | `samples/A2Ui.Avalonia.*` |
| `Avalonia.Themes.Fluent` | `12.1.5` | `12.2.2` | `tests/A2Ui.Avalonia.Tests`, `tests/A2Ui.Composer.Tests`, fallback/sample hosts only |
| `Avalonia.Themes.Fluent2` | *(absent)* | `12.2.2` | `tests/A2Ui.Avalonia.Tests`, adopted `samples/A2Ui.Avalonia.*` only |
| `Avalonia.Headless.XUnit` | `12.1.5` | `12.2.2` | `tests/A2Ui.Avalonia.Tests`, `tests/A2Ui.Composer.Tests` |
| `AvaloniaUI.DiagnosticsSupport` | `2.2.3` | `2.2.3` (unchanged) | Debug-only conditional ref in `A2Ui.Avalonia.Gallery`, `A2Ui.Avalonia.Shell` |

No individual `.csproj` may declare inline `Version` attributes on `<PackageReference>` (enforced by `ArchitectureInvariantTests.ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries`).

---

## 2. Forbidden Theme References in Shipped Libraries

The following shipped libraries MUST NOT declare any `<PackageReference>` whose `Include` starts with `Avalonia.Themes.` (case-insensitive):

- `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj`
- `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`

**Enforcement**: Add `ProjectFiles_AvaloniaLibraries_DoNotReferenceAvaloniaThemes` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.

---

## 3. Target Frameworks, AOT, and Isolation Contract

| Invariant | Required Value |
|-----------|----------------|
| SDK (`global.json`) | `11.0.101` (`latestMinor`) |
| `A2Ui.slnx` TFMs | `net10.0` exclusively (zero `net11.0`) |
| `A2Ui.Avalonia.Composer.Host` TFM | `net10.0-browser` exclusively (zero `net11.0-browser1.0`) |
| All 8 `src/` libraries | `<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />` |
| Shared rendering libraries (`A2Ui.Core`, `A2Ui.Avalonia`, `A2Ui.Blazor`) | Zero `#if BROWSER` conditional compilation |
| Renderers (`A2Ui.Avalonia`, `A2Ui.Blazor`) | Zero `ProjectReference` to `AgUi.Protocol` |
| Upstream references (`specification/`, `catalogs/basic/v1/`, `conformance/`) | Zero modifications |
| `A2UiRowPanel` & Composer bridge protocol | Unchanged |

---

## 4. Release Train Contract (`Directory.Build.props` & `CHANGELOG.md`)

- `Directory.Build.props`: `<VersionPrefix>0.4.0</VersionPrefix>` → `<VersionPrefix>0.5.0</VersionPrefix>`.
- `src/A2Ui.Composer/A2Ui.Composer.csproj`, `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`, `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`: keep `<VersionPrefix>0.1.0</VersionPrefix>` (`0.1.0-preview.1`) and omit `<LockStepTrain>`.
- `CHANGELOG.md`: finalize `## [0.5.0]` combining Milestone 1 (Fluent 2 DTCG token pivot and `0.4.0` → `0.5.0` migration tables) and Milestone 2 (Avalonia `12.2.2` upgrade, dual-theme compatibility, per-sample `<Fluent2Theme/>` adoption/fallback table, and Gallery Light/Dark toggles).
- Active documentation references to `Avalonia 12.1.5` (`README.md` lines 5, 13, 109 and `AGENTS.md` line 38) updated to `12.2.2`.
