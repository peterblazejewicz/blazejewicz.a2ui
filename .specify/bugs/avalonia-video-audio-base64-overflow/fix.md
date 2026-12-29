# Bug Fix: Avalonia Video and AudioPlayer dump raw base64 data: URIs into wrapped TextBlocks

- **Slug**: avalonia-video-audio-base64-overflow
- **Fixed**: 2026-12-28
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Updated `MediaUrlPolicy.FormatSafeUrl` in `src/A2Ui.Core/Rendering/MediaUrlPolicy.cs` to summarize allowed `data:` URIs as `"data:<mime> (inline)"` (reusing a private `TryExtractDataMediaType` helper shared with `IsSafeDataUrl`) instead of returning raw base64 payloads verbatim, and updated `AudioPlayerCatalogEntry` in `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs` to include `typed.Description` when present. `IsAllowed(...)`, `http:`/`https:`/relative URLs, unsafe `data:` blocking, and existing `TextBlock` contracts remain unchanged.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `src/A2Ui.Core/Rendering/MediaUrlPolicy.cs` | modified | Extracted `TryExtractDataMediaType` shared with `IsSafeDataUrl`; updated `FormatSafeUrl` and its XML doc to return `"data:<mime> (inline)"` for allowed `data:` URLs. |
| `src/A2Ui.Avalonia/Catalog/Entries/DisplayCatalogEntries.cs` | modified | Added private `FormatText` helper on `AudioPlayerCatalogEntry` used by `Create` and `Update` to render `[AudioPlayer: {description} ({urlText})]` when `typed.Description` is non-whitespace. |
| `tests/A2Ui.Core.Tests/Rendering/MediaAndCodecTests.cs` | added test | Added `MediaUrlPolicy_FormatSafeUrl_SummarizesAllowedDataUrlsAndBlocksUnsafeDataUrls`. |
| `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs` | added test | Added `VideoAndAudioPlayerCatalogEntries_SummarizeInlineDataUrlsAndRenderAudioDescription`. |

## Diff Highlights

```csharp
if (
    safeUri.IsAbsoluteUri
    && string.Equals(safeUri.Scheme, "data", StringComparison.OrdinalIgnoreCase)
    && TryExtractDataMediaType(rawUrl, out ReadOnlySpan<char> mime)
)
{
    return $"data:{mime} (inline)";
}
```

```csharp
private string FormatText(AudioPlayerComponent typed, IRenderContext context)
{
    string urlText = this._policy.FormatSafeUrl(context.Resolve(typed.Url));
    string? description = context.Resolve(typed.Description);
    return !string.IsNullOrWhiteSpace(description)
        ? $"[AudioPlayer: {description} ({urlText})]"
        : $"[AudioPlayer: {urlText}]";
}
```

## Tests Added or Updated

- `tests/A2Ui.Core.Tests/Rendering/MediaAndCodecTests.cs::MediaUrlPolicy_FormatSafeUrl_SummarizesAllowedDataUrlsAndBlocksUnsafeDataUrls` — pins down `"data:<mime> (inline)"` summaries for 4 KB PNG/WAV/MP4 `data:` URLs, `"blocked unsafe url"` for `image/svg+xml`, `text/html`, and oversized `data:` URLs exceeding `MaxDataUrlLength`, verbatim relative URLs, and unchanged `IsAllowed` returning the full `data:` URI.
- `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs::VideoAndAudioPlayerCatalogEntries_SummarizeInlineDataUrlsAndRenderAudioDescription` — pins down compact `VideoCatalogEntry` (`Create` and `Update`) with a 50 KB base64 PNG poster (`< 120` chars, no `AAAA`, desired/arranged height `< 200px` inside a `760px` headless `Window` + `StackPanel`) and `AudioPlayerCatalogEntry` (`Create` and `Update`) rendering `description`, inline summary, verbatim HTTPS URL without description, and blocked unsafe URL with description.

## Local Verification

- Red phase (before `src/` edits):
  - `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release -- --filter-method "*MediaUrlPolicy_FormatSafeUrl_SummarizesAllowedDataUrlsAndBlocksUnsafeDataUrls*"` → failed (`Expected: "data:image/png (inline)"`, `Actual: "data:image/png;base64,AAAA..."`, 0 passed / 1 failed).
  - `dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release -- --filter-method "*VideoAndAudioPlayerCatalogEntries_SummarizeInlineDataUrlsAndRenderAudioDescription*"` → failed (`Not found: "Poster: data:image/png (inline)"`, 0 passed / 1 failed).
- Green phase (after `src/` edits):
  - `dotnet format A2Ui.slnx --verify-no-changes` → exit `0`.
  - `dotnet build A2Ui.slnx --configuration Release` → exit `0`, `0 Warning(s)`, `0 Error(s)`.
  - Tier 0/1 (`dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8`) → `AgUi.Protocol.Tests`: `86` passed; `A2Ui.AgUi.Tests`: `18` passed; `A2Ui.Composer.Tests`: `74` passed; `A2Ui.Blazor.Tests`: `163` passed; `A2Ui.Core.Tests`: `1876` passed / `387` skipped; initial `A2Ui.Avalonia.Tests` run failed only on the new test's `Window` host stretching `videoTb` directly to `600px` (fixed by wrapping `videoTb` in `StackPanel` and checking both `DesiredSize.Height` and `Bounds.Height`).
  - Re-verification after test-host fix: `dotnet format A2Ui.slnx --verify-no-changes` → exit `0`; `dotnet build A2Ui.slnx --configuration Release` → exit `0` (`0 Warning(s)`, `0 Error(s)`); `A2Ui.Avalonia.Tests` → `758` passed, `1` skipped (pre-existing `Modal_EscapeKey_DismissesOpenPopupWhenSupported`), `0` failed.
- Manual checks: none (verified via headless Avalonia layout test and core unit tests).

## Deviations from Assessment

- Added the Avalonia `VideoCatalogEntry` / `AudioPlayerCatalogEntry` regression test solely in `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs` (no edits needed in `tests/A2Ui.Avalonia.Tests/Catalog/MediaSecurityHelperTests.cs`, whose existing assertions continued passing untouched).

## Follow-ups

- Run `/speckit-bug-test slug=avalonia-video-audio-base64-overflow` to independently validate the fix.
- Milestone `009` (`W-27`): consider replacing Avalonia's text placeholders for `Video` and `AudioPlayer` with compact styled cards and optional decoded `posterUrl` thumbnails.
