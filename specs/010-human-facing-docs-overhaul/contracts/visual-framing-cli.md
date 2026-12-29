# Contract: Visual Framing CLI (`A2Ui.VisualDiff frame`)

**Feature**: `010-human-facing-docs-overhaul` | **Date**: 2026-12-29 | **Spec**: [spec.md](../spec.md) (`FR-008`)

## 1. Backward Compatibility

Existing diff CLI mode (`--before <dir> --after <dir> --out <htmlPath> [...]`) remains completely unchanged. The framing subcommand activates **only** when `args.Length > 0 && args[0] == "frame"`.

## 2. Invocation Syntax

```text
dotnet run --project tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj -- frame \
  --input <path-to-input.png> \
  --output <path-to-output.png> \
  [--padding <non-negative-int>] \
  [--max-width <non-negative-int>] \
  [--max-bytes <positive-long>] \
  [--tolerance <0..255>]
```

| Option | Required | Default | Validation |
| :--- | :--- | :--- | :--- |
| `--input` | Yes | — | Must exist as a readable PNG file |
| `--output` | Yes | — | Parent directory created if absent |
| `--padding` | No | `24` | Integer `>= 0` (uniform pixels on all 4 sides) |
| `--max-width` | No | `0` | Integer `>= 0`; `0` disables downscaling; `> 0` scales down proportionally if output width exceeds limit |
| `--max-bytes` | No | `153600` | Long `> 0` (`150 * 1024` bytes = `150 KiB`) |
| `--tolerance` | No | `2` | Integer `0..255` (max per-channel absolute difference from `(0, 0)` background pixel) |

## 3. Deterministic Framing Algorithm (`PngFramingEngine`)

1. Decode input bytes to normalized `SKColorType.Rgba8888` / `SKAlphaType.Unpremul` using `PngDiffEngine.DecodeNormalized` (widened from `private static` to `internal static` in `tools/A2Ui.VisualDiff/PngDiffEngine.cs:140`).
2. Sample the background RGBA pixel at `(0, 0)`.
3. Find the tight bounding box `(minX, minY, maxX, maxY)` of all pixels where `max(|r - br|, |g - bg|, |b - bb|, |a - ba|) > tolerance`. If all pixels match the background (uniform image), preserve the full `(0, 0, width, height)` bounds.
4. Allocate an output `SKBitmap` sized `(trimWidth + 2 * padding, trimHeight + 2 * padding)`, fill with the sampled background color, and draw the trimmed region at `(padding, padding)`.
5. If `maxWidth > 0 && canvasWidth > maxWidth`, scale proportionally to `maxWidth` width using `SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)`.
6. Encode losslessly as PNG (`SKEncodedImageFormat.Png`, quality `100`), write to `--output`, and print a single summary line containing output path, dimensions, and byte size.
7. If encoded byte length `> maxBytes`, write an error to `stderr` and return exit code `1`.

## 4. Exit Codes

| Code | Meaning |
| :--- | :--- |
| `0` | Framed PNG written and `byteSize <= maxBytes` |
| `1` | Framed PNG written, but `byteSize > maxBytes` |
| `2` | Invalid arguments, missing input file, or PNG decode failure |

## 5. Curated Target Mapping (`site/images/`)

| Raw Capture File (from `A2UI_VISUAL_CAPTURE_DIR`) | Committed Output File |
| :--- | :--- |
| `blazor-web-fluent2-light-forms.png` | `site/images/blazor-fluent2-light-forms.png` |
| `avalonia-fluent2-fluent2-light-forms.png` | `site/images/avalonia-fluent2-light-forms.png` |
| `blazor-web-composer-dark-forms.png` | `site/images/blazor-composer-dark-forms.png` |
| `avalonia-fluent2-composer-dark-forms.png` | `site/images/avalonia-composer-dark-forms.png` |

## 6. Dependencies and Tests

- **NuGet dependencies**: Zero new packages (reuses `SkiaSharp` and `SkiaSharp.NativeAssets.Linux` in `tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj`).
- **Unit tests**: Added to `tests/A2Ui.Avalonia.VisualTests/VisualDiffTests.cs` (using existing `InternalsVisibleTo`) covering margin trimming, uniform padding, uniform-image fallback, `--max-width` downscaling, `--tolerance` behavior, and `--max-bytes` enforcement.
