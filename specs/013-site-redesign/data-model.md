# Data Model: Website Redesign

**Feature**: [spec.md](spec.md) | **Research**: [research.md](research.md)

The feature stores nothing and changes no protocol type. This file describes the state of the Playground workspace (`GalleryWorkspace.razor`) and the values the assemble scripts put into pages. Existing types are marked "existing"; the others are private to the component.

## 1. Playground workspace

### 1.1 `GalleryExampleItem` (existing, unchanged)

`samples/A2Ui.Gallery.Shared/Corpus/GalleryExampleItem.cs`. The fields used here:

| Field | Use |
| --- | --- |
| `Name` | Finds the default example (`v1_0/basic/flight-status.json`) |
| `Title`, `Description` | Row text, heading and description |
| `Filename` | Also matched by the name filter, as today |
| `ProtocolVersion` | `v1.0` or `v0.9.1`. The second also covers the v0.9 examples |
| `IsBasic` | `false` marks the minimal example set |
| `RawJsonMessages` | The messages, in order |

The 79 examples are 36 for v1.0, and 43 for v0.9 and v0.9.1 (36 basic and 7 minimal). None has more than six messages.

### 1.2 `Selection` (new, private record)

What the workspace shows. It replaces seven fields (research R12, one value for what is shown).

| Field | Type | Meaning |
| --- | --- | --- |
| `Key` | `string?` | The list row this belongs to. `null` for edited JSON and share links, so no row is marked |
| `Title` | `string` | The `h2` |
| `Description` | `string` | Text under the `h2` |
| `Messages` | `IReadOnlyList<string>` | Raw JSON messages |

Keys: `ExampleKey(item)` as today for examples, `kitchen-sink`, and `custom-catalog`.

| Source | Title | Messages from |
| --- | --- | --- |
| Example | `item.Title` | `item.RawJsonMessages` |
| Kitchen sink | As today | `GalleryKitchenSink.CreateBasicCatalogMessages()` |
| Custom catalog sample | As today | `GalleryKitchenSink.CreateCustomCatalogDemoMessages()` |
| Render JSON | "Your JSON" | `GalleryPayloadCodec.TryParseMessages` |
| Share link | "Shared JSON" | `GalleryPayloadCodec.Decode`, then `TryParseMessages` |

"Your JSON" and "Shared JSON" were chosen by the maintainer. They replace "Live JSON Playground", which names a control that goes away.

### 1.3 Workspace state

| Field | Start value | Rules |
| --- | --- | --- |
| `_selection` | `null` | Set only by `Show` |
| `_processedCount` | `0` | Always from 0 to `Messages.Count` |
| `_activeSurfaceId`, `_surfaceRenderKey` | As today | Reset together |
| `_versionFilter` | `"v1.0"` | `v1.0`, `v0.9.1` or `all` |
| `_searchText` | empty | Matches title or file name, ignoring case |
| `_activeTab` | `"live-json"` | `live-json`, `data-model`, `log`, `telemetry` or `host-code` |
| `_liveJsonText` | empty | The selection's messages as an indented JSON array, until the visitor edits it |
| `_jsonError` | `null` | Shown next to the editor, for rendering and for sharing |
| `_linkError` | `null` | Shown in the surface column |
| `_loadError` | `null` | As today |
| `_shareStatus`, `_shareUrl` | `null` | "Link copied", or the link to copy by hand |
| `_eventLog` | empty | Newest first, at most 50 entries |
| `_isDarkTheme`, `_useComposerPreset` | `false` | Changing them touches nothing else |

Removed: `_activeExample`, `_activeTitle`, `_activeDescription`, `_activeMessages`, `_selectedKey`, `_isCustomPayloadActive`, `_useCustomCatalog`, `_payloadLinkInput`, `_payloadError`.

`PersistState` keeps saving the examples and the selected key, so prerendered pages continue without a reload of the list.

### 1.4 `EventEntry` (new, private record)

| Field | Values |
| --- | --- |
| `Kind` | `ACTION`, `DATA`, `ERROR`, `DIAGNOSTIC` |
| `Text` | The rest of today's log line |

### 1.5 Example rows

- Rows are sorted by title, ignoring case, then by protocol version with the newest first.
- With the version filter on `v1.0`, a row shows its title only.
- With any other filter, a row also shows its protocol version, and "minimal" when `IsBasic` is `false`. Only "Login Form" is in both the minimal and the basic set, so the version alone would not separate those two rows.
- The numbers in the version select are counted from `_examples`.

### 1.6 Transitions

`Show(selection, count)` clears the surfaces, the event log and `_processedCount`, then applies the first `count` messages.

| Trigger | Condition | Result |
| --- | --- | --- |
| Examples load | No selection and no `_linkError` | `Show` the restored key, else Flight Status, else the first example, with all messages |
| Examples load | A share link was already handled | Selection and error stay |
| Row chosen | | `Show` it with all messages. Errors and share status cleared, JSON text replaced |
| Message N chosen | N from 1 to the message count | `Show` the same selection with N messages |
| Next message | Not at the end | One more message is applied to the current surface |
| Reset | Not at the start | `Show` the same selection with 0 messages |
| Render JSON | Fails the check below | `_jsonError` set. Nothing else changes |
| Render JSON | Passes | `_jsonError` cleared, new selection with `Key = null`. The text stays as typed |
| Copy share link | JSON is over 64 KiB | `_jsonError` set. No link is made |
| Copy share link | Copied | `_shareStatus` is "Link copied" |
| Copy share link | The browser does not allow copying | `_shareUrl` holds the link to copy by hand |
| Share link opened | Bad, oversized, or fails the check below | `_linkError` set. Nothing else changes |
| Share link opened | Valid | `_linkError` cleared, new selection with `Key = null`, JSON text replaced |
| Preset or theme changed | | Only the look changes |

**Check for new JSON**, made before anything is cleared:

1. `GalleryPayloadCodec.TryParseMessages` accepts the text. If not, its error is shown.
2. At least one message is a valid `createSurface` (`SurfaceManager.TryParse` returns `A2UiOperation.CreateSurface`). If not, the first message that cannot be read gives the error. If all can be read, the error is "The JSON has no createSurface message, so there is nothing to show." The maintainer chose that sentence; it is not in the hand-off.

### 1.7 Surface area

Checked from top to bottom. The first match is shown.

| Condition | Shown |
| --- | --- |
| `_linkError` set | The error with `role="alert"`, then whatever matches below |
| `_loadError` set and no selection | The existing load error with `role="alert"`, and no surface area |
| No selection | No surface area |
| `_processedCount == 0` | "Surface reset. Choose Next message to begin." |
| The active surface has no components (`Surface.Components.Count == 0`) | "Empty surface, ready for components" |
| Otherwise | `A2UiSurface` |

## 2. Assembled pages

### 2.1 Values

| Placeholder | Value | Source |
| --- | --- | --- |
| `{{VERSION}}` | `0.8.0` today | `<VersionPrefix>` in `Directory.Build.props` |
| `{{COMPOSER_VERSION}}` (new) | `0.2.0-preview.1` today | `<VersionPrefix>` and `<VersionSuffix>` in `src/A2Ui.Composer/A2Ui.Composer.csproj` |
| `{{SITE_BASE_URL}}`, `{{SITE_BASE_URL_ENCODED}}` | As today | Script argument |
| `{{ROOT}}` (new) | `./` or `../` | Per page, below |

### 2.2 Pages

| Page | Root | Current link | Header placed by |
| --- | --- | --- | --- |
| `index.html` | `./` | Overview | Marker in the source |
| `playground/index.html` | `../` | Playground | Marker in the source |
| `blazor-composer/index.html` | `../` | none | Marker in the source |
| `avalonia-composer/index.html` | `../` | none | Marker in the source |
| `composer/index.html`, `composer/404.html` | `../` | Composer | Bar inserted by the script |

**Rules for every page in the table**: exactly one site header, the build's version in it, at most one current link, and no `{{` left anywhere.
