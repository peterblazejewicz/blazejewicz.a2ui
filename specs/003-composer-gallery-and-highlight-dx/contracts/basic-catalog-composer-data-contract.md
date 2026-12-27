# Contract: `BasicCatalogComposerData` (18 Usages, Curated Demos, Custom Merge)

**Feature**: `003-composer-gallery-and-highlight-dx` | **Date**: 2026-12-27 | **Package**: `Blazejewicz.A2Ui.Composer`

## Public API Surface (`[NEW] src/A2Ui.Composer/BasicCatalogComposerData.cs`)

```csharp
namespace Blazejewicz.A2Ui.Composer;

public static class BasicCatalogComposerData
{
    public static IReadOnlyList<ComposerDemo> CreateDefaultDemos();

    public static IReadOnlyDictionary<string, ComposerComponentUsage> CreateDefaultComponentUsages();

    public static A2UiComposerOptions PopulateBasicCatalogDefaults(
        this A2UiComposerOptions options,
        JsonElement? basicCatalogSchema = null);

    public static A2UiComposerOptions MergeCustomCatalog(
        this A2UiComposerOptions options,
        JsonElement? catalogSchema = null,
        IEnumerable<ComposerDemo>? demos = null,
        IReadOnlyDictionary<string, ComposerComponentUsage>? componentUsages = null);
}
```

### Behavioral Guarantees
- `CreateDefaultDemos()` and `CreateDefaultComponentUsages()` return freshly cloned `JsonElement` trees so mutations by a caller never leak into subsequent calls.
- `PopulateBasicCatalogDefaults` optionally appends `basicCatalogSchema` (cloned) to `options.Catalogs`, adds all 5 default demos, and sets all 18 Basic Catalog `v1` component usages on `options.ComponentUsages`.
- `MergeCustomCatalog` adds a custom catalog schema to `options.Catalogs` (avoiding exact duplicate raw JSON entries), replaces an existing demo with the same `Id` or appends new demos, and upserts `componentUsages` keys (`StringComparer.Ordinal`). Throws `ArgumentNullException` on null `options`.
- Both `samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host` delegate to `PopulateBasicCatalogDefaults` instead of maintaining duplicate definitions.

## Required 18 Basic Catalog `v1` `ComponentUsages`

All keys match `catalogs/basic/v1/catalog.json` exactly and contain valid `v1.0` component objects:

| # | Component Key | Notable Properties / Data / Media Compliance |
|---|---|---|
| 1 | `AudioPlayer` | Inline minimal silent PCM WAV `data:audio/wav;base64,...` + `description` (allowed by `MediaUrlPolicy` and CSP `media-src 'self' https: data:`) |
| 2 | `Button` | `child` (`Text`), `variant: "primary"`, `action.event.name` |
| 3 | `Card` | `child` (`Text` inside card) |
| 4 | `CheckBox` | `label`, `value` bound via `@path` with seed `Data` |
| 5 | `ChoicePicker` | `label`, `options`, `value` bound via `@path` with seed `Data` |
| 6 | `Column` | `children` (`Text` items) |
| 7 | `DateTimeInput` | `label`, `value` bound via `@path` with seed `Data` |
| 8 | `Divider` | `axis: "horizontal"` |
| 9 | `Icon` | `name: "star"` (built-in Basic Catalog `v1` icon) |
| 10 | `Image` | Inline minimal raster PNG `data:image/png;base64,...` + `description` (never `image/svg+xml`) |
| 11 | `List` | `children` (static items) |
| 12 | `Modal` | `trigger` (`Button` + `Text`), `content` (`Text`) |
| 13 | `Row` | `children` (`Text` items) |
| 14 | `Slider` | `label`, `min`, `max`, `value` bound via `@path` with seed `Data` |
| 15 | `Tabs` | `tabs` array (2 tabs with `title` and `child`) |
| 16 | `Text` | `text` literal |
| 17 | `TextField` | `label`, `placeholder`, `value` bound via `@path` with seed `Data` |
| 18 | `Video` | `url: "https://example.com/sample-video.mp4"`, inline PNG `posterUrl` (allowed by `MediaUrlPolicy` and CSP `media-src`) |

## Required Curated Multi-Component `Demos`

| # | `Id` | `Name` | Showcased Capabilities |
|---|---|---|---|
| 1 | `interactive-button` | `"Interactive Button"` *(retained for `tools/verify-real-composer.mjs`)* | `Card`, `Column`, `Text`, `Button` action |
| 2 | `profile-form` | `"Profile Form"` *(retained for `tools/verify-real-composer.mjs`)* | Two-way binding (`TextField`, `CheckBox`, action context) |
| 3 | `validated-signup` | `"Validated Signup Form"` | Validation checks (`@checks` with `required` / `email`), `Slider`, `DateTimeInput`, `ChoicePicker` |
| 4 | `workspace-tabs-and-modal` | `"Tabs, List & Modal"` | `Tabs`, `List` with items, `Modal` trigger/content, `Divider`, `Row`, nested `Card` |
| 5 | `media-showcase` | `"Media & Icons Showcase"` | `Icon`, `Image` (`data:image/png`), `AudioPlayer` (`data:audio/wav`), `Video` (`https:` + PNG poster) |

All 5 demos target `A2UiProtocol.BasicCatalogIdV10` (`version: "1.0"`) and must render with zero errors on both Blazor and Avalonia Composer hosts.
