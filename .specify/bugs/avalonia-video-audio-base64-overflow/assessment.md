# Bug Assessment: Avalonia Video and AudioPlayer dump raw base64 data: URIs into wrapped TextBlocks

- **Slug**: avalonia-video-audio-base64-overflow
- **Created**: 2026-12-28
- **Source**: pasted text (visual audit AVR-2 / W-27 in `docs/ideas/post-0.7-visual-parity-roadmap.md`)
- **Verdict**: valid
- **Severity**: critical

## Report (verbatim or summarized)

From `docs/ideas/post-0.7-visual-parity-roadmap.md` (`AVR-2`, `W-27`) and `.visual-cache/audit/manifest.json`:

> `Video` dumps entire raw base64 `posterUrl` URI as `10,476px`–`13,092px` of wrapped text; `AudioPlayer` prints raw base64 URI and drops `description`.

Observed in `.visual-cache/audit/manifest.json` (`avalonia`): `17-video` reports height `10476` (`fluent2` light/dark) and `13092` (`composer` light/dark), clamped at `FrameHeight = 1800`, and `16-audioplayer` prints the raw `data:` URI while omitting `description`.

## Symptom

When a `Video` (`url` or `posterUrl`) or `AudioPlayer` (`url`) component contains an allowed `data:` URI (such as a base64 PNG poster or inline audio clip), `Blazejewicz.A2Ui.Avalonia` renders the entire raw base64 payload string verbatim inside a wrapped `TextBlock`, producing a `10,000+ px` wall of unreadable text. Additionally, `AudioPlayerCatalogEntry` ignores `AudioPlayerComponent.Description`. Expected behavior: allowed `data:` URIs are formatted concisely by scheme and MIME type (never printing raw base64 payload bytes) so placeholder heights stay compact (`< 200px`), unsafe `data:` URIs remain `"blocked unsafe url"`, `http:`/`https:`/relative URLs remain intact, and `AudioPlayer` displays its `description` when present.

## Reproduction

1. Render a `VideoComponent` in `Blazejewicz.A2Ui.Avalonia` with an allowed `data:image/png;base64,...` `posterUrl` (e.g., a multi-kilobyte base64 PNG, as in audit scenario `components/17-video`) or an `AudioPlayerComponent` with a `data:audio/wav;base64,...` `url` and a `description` (as in `components/16-audioplayer`).
2. Inspect `tb.Text` (or render inside a `760px`-wide `Window` / `A2Ui.Avalonia.Composer.Host` iframe).
3. Observe the full raw base64 string appears inside `[Video: ..., Poster: data:image/png;base64,...]` / `[AudioPlayer: data:audio/wav;base64,...]`, inflating `TextBlock` height to `> 10,000px` on multi-kilobyte posters and omitting `AudioPlayerComponent.Description`.

## Suspected Code Paths

- `src/A2Ui.Core/Rendering/MediaUrlPolicy.cs:34,204-218` — `FormatSafeUrl(string? rawUrl)` returns `rawUrl` verbatim whenever `IsAllowed(rawUrl)` is `true`, even for allowed `data:` URIs up to `DefaultMaxDataUrlLength` (`2,097,152` characters, `:34`).
- `src/A2Ui.Core/Rendering/MediaUrlPolicy.cs:230-268` — `IsSafeDataUrl(string url)` already parses and validates the `data:` MIME type (`url.AsSpan(5)` before `,` and `;`), which can be reused via a small private helper to format safe `data:` URIs concisely.
- `src/A2Ui.Avalonia/Catalog/MediaSecurityHelper.cs:36,41-42` — `FormatSafeUrl` overloads delegate directly to `MediaUrlPolicy.FormatSafeUrl`.
- `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs:132-165` — `VideoCatalogEntry` (`Create` `:140-148`, `Update` `:151-164`) interpolates `this._policy.FormatSafeUrl(...)` for both `typed.Url` and `typed.PosterUrl` directly into a wrapped `TextBlock`.
- `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs:168-196` — `AudioPlayerCatalogEntry` (`Create` `:176-181`, `Update` `:184-195`) interpolates `this._policy.FormatSafeUrl(context.Resolve(typed.Url))` into a wrapped `TextBlock` and never reads `typed.Description` (`src/A2Ui.Core/Components/AudioPlayerComponent.cs:19-20`).

## Root Cause Hypothesis

Confidence: **high**. `MediaUrlPolicy.FormatSafeUrl` is a display-only formatter that returns allowed URLs verbatim, including multi-kilobyte/multi-megabyte `data:` payloads permitted by `IsAllowed`. `VideoCatalogEntry` and `AudioPlayerCatalogEntry` place that string directly into `TextBlock.Text` with `TextWrapping.Wrap`, turning inline base64 media payloads into huge wrapped text walls; separately, `AudioPlayerCatalogEntry` never resolves `AudioPlayerComponent.Description`.

## Proposed Remediation

**Preferred**:
1. In `src/A2Ui.Core/Rendering/MediaUrlPolicy.cs:204-218`, update `FormatSafeUrl(string? rawUrl)` (and its XML `<summary>` doc comment) so that when `this.IsAllowed(rawUrl, out Uri? safeUri)` succeeds and `safeUri.IsAbsoluteUri && string.Equals(safeUri.Scheme, "data", StringComparison.OrdinalIgnoreCase)`, it returns a concise, bounded summary containing the validated MIME type (e.g., `$"data:{mime} (inline)"`, reusing a small private MIME-extraction helper shared with `IsSafeDataUrl`) instead of the raw base64 payload. Keep `null` → `"no url"`, disallowed URLs (including unsafe `data:image/svg+xml` / `data:text/html`) → `"blocked unsafe url"`, and non-`data:` allowed URLs (`http:`, `https:`, relative) → `rawUrl` verbatim. Do **not** alter `IsAllowed(...)` (which still returns the full `Uri` for image/media loading).
2. In `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs:168-196` (`AudioPlayerCatalogEntry.Create` and `Update`), resolve `typed.Description` via `context.Resolve(typed.Description)` and include it when non-empty (e.g., `$"[AudioPlayer: {description} ({urlText})]"` when description is present, keeping `$"[AudioPlayer: {urlText}]"` when absent). Keep `TextBlock` with `Classes = { "Caption" }` and `TextWrapping = TextWrapping.Wrap` so all existing unit and contract tests continue passing.

**Alternatives**:
- Replace `VideoCatalogEntry` and `AudioPlayerCatalogEntry` `TextBlock`s with multi-control styled `Border` cards + decoded `posterUrl` `Image` previews — larger UI redesign that breaks existing `Assert.IsType<TextBlock>` tests (`tests/A2Ui.Avalonia.Tests/Catalog/LayoutCatalogEntryTests.cs:355,366`, `MediaSecurityHelperTests.cs:134,160`, `NewCatalogEntryTests.cs:89,105`, `V10ComponentUpdatesTests.cs:114,125`, `Controls/A2UiSurfaceTests.cs:182`); better deferred to Milestone `009` (`W-27`) where visual card design and contract updates are planned together.
- Truncate only inside `DisplayCatalogEntries.cs` instead of `MediaUrlPolicy.FormatSafeUrl` — leaves `MediaUrlPolicy.FormatSafeUrl` and `MediaSecurityHelper.FormatSafeUrl` returning raw multi-megabyte base64 strings to any other caller.

**Files likely to change**:
- `src/A2Ui.Core/Rendering/MediaUrlPolicy.cs`
- `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs`
- `tests/A2Ui.Core.Tests/Rendering/MediaAndCodecTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/MediaSecurityHelperTests.cs`
- `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs`

**Tests to add or update**:
- `tests/A2Ui.Core.Tests/Rendering/MediaAndCodecTests.cs`: verify `MediaUrlPolicy.Default.FormatSafeUrl` summarizes allowed `data:image/png;base64,...`, `data:audio/wav;base64,...`, and `data:video/mp4;base64,...` to `"data:<mime> (inline)"` (never containing raw base64 payload bytes), while still returning `"blocked unsafe url"` for `data:image/svg+xml,...`, `data:text/html,...`, and oversized `data:` URLs exceeding `MaxDataUrlLength`, and still returning `http:`/`https:`/relative URLs verbatim.
- `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs` (or `MediaSecurityHelperTests.cs`): verify `VideoCatalogEntry` (`Create` and `Update`) with a large `data:image/png;base64,...` `posterUrl` (e.g., 50 KB) renders compact text (`< 120` chars, no base64 payload, measured height `< 200px` in a `760px` headless `Window`), and `AudioPlayerCatalogEntry` (`Create` and `Update`) with a `data:audio/wav;base64,...` `url` + `description` renders the description and `"data:audio/wav (inline)"` without base64 bytes.

## Risks & Considerations

- **Caller expectations on `MediaUrlPolicy.FormatSafeUrl`**: `FormatSafeUrl` is a public method on `Blazejewicz.A2Ui.Core.Rendering.MediaUrlPolicy` (and forwarded by `MediaSecurityHelper.FormatSafeUrl`). Its XML doc states it formats a URL for display, returning `"the raw URL if allowed"`; no existing test in the repository asserts raw base64 output from `FormatSafeUrl`, and `IsAllowed` remains completely unchanged. Verify via full Tier 0/1 test run that no existing consumer relies on raw `data:` strings from `FormatSafeUrl`.
- **Existing `TextBlock` & `[Video:` / `[AudioPlayer:` contracts**: Keeping `TextBlock` and the `[Video: ...]` / `[AudioPlayer: ...]` prefix preserves compatibility with `LayoutCatalogEntryTests.cs`, `MediaSecurityHelperTests.cs`, `NewCatalogEntryTests.cs`, `V10ComponentUpdatesTests.cs`, `A2UiSurfaceTests.cs`, `DualThemeCompatibilityTests.cs`, and `tests/A2Ui.Renderer.ContractTests/Suites/BasicControlsContractSuite.cs:314-315`.
- **Very long `http:`/`https:` URLs** (not changed in this surgical fix): extremely long query-string `https:` URLs still wrap normally via `TextWrapping.Wrap`; only inline `data:` payloads are summarized here.
- **AOT / browser / upstream scope**: Pure C# string/span change in `A2Ui.Core` and `A2Ui.Avalonia`; zero upstream file changes, zero trimming/AOT warnings, zero Blazor CSP impact (`A2UiVideo.razor` and `A2UiAudioPlayer.razor` use `IsAllowed`, not `FormatSafeUrl`).

## Open Questions

- None blocking the fix. (Richer Avalonia `Video` poster thumbnail / styled media card replacement remains tracked for Milestone `009`, `W-27`.)
