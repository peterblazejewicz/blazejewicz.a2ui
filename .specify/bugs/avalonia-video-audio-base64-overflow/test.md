# Bug Verification: Avalonia Video and AudioPlayer dump raw base64 data: URIs into wrapped TextBlocks

- **Slug**: avalonia-video-audio-base64-overflow
- **Tested**: 2026-12-28
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: verified

## Summary

The raw base64 `data:` URI overflow and omitted `AudioPlayer.description` defects no longer reproduce in either `MediaUrlPolicy.FormatSafeUrl` or the headless `760px` Avalonia `VideoCatalogEntry`/`AudioPlayerCatalogEntry` reproduction tests. Allowed `data:` URLs summarize concisely to `"data:<mime> (inline)"` (with a 50 KB PNG poster staying under `120` chars and `< 200px` tall), `AudioPlayer` renders its `description`, unsafe/oversized `data:` URLs remain blocked, `IsAllowed` and non-`data:` URLs remain intact, and all format, Release build, and regression suites pass with zero warnings or errors.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix, core formatter) | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-method "*MediaUrlPolicy_FormatSafeUrl_SummarizesAllowedDataUrlsAndBlocksUnsafeDataUrls*"` | pass | 4 KB PNG/WAV/MP4 `data:` URLs format as `"data:<mime> (inline)"`; unsafe/oversized `data:` URLs return `"blocked unsafe url"`; `IsAllowed` retains full URI (`556ms`). |
| Reproduction (post-fix, headless Avalonia 50 KB poster & AudioPlayer description) | `dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release --no-build -- --filter-method "*VideoAndAudioPlayerCatalogEntries_SummarizeInlineDataUrlsAndRenderAudioDescription*"` | pass | 50 KB PNG poster `< 120` chars, no `AAAA`, desired/arranged height `< 200px` in `760px` `Window` + `StackPanel`; `AudioPlayer` renders description and inline summary (`496ms`). |
| Regression suite (`A2Ui.Core.Tests`) | `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build` | pass | 1,876 passed, 387 skipped, 0 failed (`1s 314ms`; includes `ArchitectureInvariantTests`). |
| Regression suite (`A2Ui.Avalonia.Tests`) | `dotnet test tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual` | pass | 758 passed, 1 skipped (pre-existing `Modal_EscapeKey_DismissesOpenPopupWhenSupported`), 0 failed (`3s 960ms`). |
| Regression suite (`A2Ui.Blazor.Tests`) | `dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release --no-build` | pass | 163 passed, 0 failed, 0 skipped (`933ms`). |
| Regression suite (`A2Ui.Composer.Tests`) | `dotnet test tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj --configuration Release --no-build` | pass | 74 passed, 0 failed, 0 skipped (`649ms`). |
| Lint / format (`A2Ui.slnx`) | `dotnet format A2Ui.slnx --verify-no-changes` | pass | Exit `0`, zero formatting changes required. |
| Release build (`A2Ui.slnx`) | `dotnet build A2Ui.slnx --configuration Release` | pass | Exit `0`, `0 Warning(s)`, `0 Error(s)`. |

## Output Excerpts

- New core test:
  `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1, Duration: 556ms - A2Ui.Core.Tests.dll (net10.0|x64)`
- New Avalonia test:
  `Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1, Duration: 496ms - A2Ui.Avalonia.Tests.dll (net10.0|x64)`
- Regression suites:
  `Passed! - Failed: 0, Passed: 1876, Skipped: 387, Total: 2263, Duration: 1s 314ms - A2Ui.Core.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 758, Skipped: 1, Total: 759, Duration: 3s 960ms - A2Ui.Avalonia.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 163, Skipped: 0, Total: 163, Duration: 933ms - A2Ui.Blazor.Tests.dll (net10.0|x64)`
  `Passed! - Failed: 0, Passed: 74, Skipped: 0, Total: 74, Duration: 649ms - A2Ui.Composer.Tests.dll (net10.0|x64)`
- Format & build:
  `FMT=0` / `Build succeeded. 0 Warning(s) 0 Error(s)` / `BUILD=0`
- Exit summary:
  `EXITS fmt=0 build=0 newCore=0 newAv=0 regCore=0 regAv=0 regBl=0 regComp=0`

## Residual Risks

- The Avalonia WASM Composer Host `components/17-video` visual capture from the original audit was not re-run in this verification; the shared `A2Ui.Core` + `A2Ui.Avalonia` fix is verified in the `760px` headless Avalonia layout test.
- Very long `http:`/`https:` query-string URLs still wrap normally via `TextWrapping.Wrap` (only inline `data:` payloads are summarized by this fix).
- `MediaSecurityHelper.FormatSafeUrl` XML docs (`src/A2Ui.Avalonia/Catalog/MediaSecurityHelper.cs:34,39`) still say `"the raw URL"` and were left outside this surgical bugfix.
- Richer styled `Video`/`AudioPlayer` cards and decoded `posterUrl` thumbnails remain planned for Milestone `009` (`W-27`).

## Recommendation

Close the bug — verified across core `MediaUrlPolicy` formatting tests, headless `760px` Avalonia `VideoCatalogEntry`/`AudioPlayerCatalogEntry` layout and description tests, format checks, Release builds, and Core/Avalonia/Blazor/Composer regression suites with zero warnings or errors.
