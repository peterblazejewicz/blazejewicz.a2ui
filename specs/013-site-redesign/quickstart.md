# Quickstart: Validate the Website Redesign

How to prove the feature works. Expected structure and copy are in [contracts/](contracts/); this file has only the steps.

## Prerequisites

- .NET SDK `11.0.101` and the `wasm-tools-net10` workload
- PowerShell 7+ (`pwsh`), and Bash (Git Bash on Windows)
- Node.js `24` with Corepack, to build Composer (`-BuildComposer`). `tools/assemble-pages.sh` also runs `node` whenever it includes a Composer build
- Playwright Chromium:

```powershell
dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet build A2Ui.slnx --configuration Release
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
```

Run all commands from the repository root.

## 1. Repository checks

```powershell
pwsh tools/verify.ps1 -E2E -Wasm
```

**Expected**: format, build and tests pass with no warnings. This does not include the static-site tests; scenario 2 does.

## 2. Assemble the site and test it

```powershell
pwsh -NoProfile -File tools/assemble-pages.ps1 -Output _site -BuildComposer
$env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite
Remove-Item Env:A2UI_PAGES_SITE_DIR
```

**Expected**: all tests pass. They cover the header and version on every page, accessibility, page widths, share links, the Composer bar and frame, and the download budgets.

After the first time, leave out `-BuildComposer`: both scripts reuse the build in `.composer-src/shell/dist/a2ui-composer-pages/`. Build again when `tests/composer-pin.json` changes.

Then compare both scripts from the same publish output (SC-011, same pages on Windows and Linux):

```bash
bash tools/assemble-pages.sh --skip-publish --output artifacts/site-sh
pwsh -NoProfile -File tools/assemble-pages.ps1 -SkipPublish -Output artifacts/site-ps
diff -r artifacts/site-sh artifacts/site-ps && echo identical
```

**Expected**: `identical`.

## 3. Assembly without Composer, and with a broken one

```bash
mkdir -p artifacts/broken-composer
echo '<!doctype html><html><head></head></html>' > artifacts/broken-composer/index.html
bash tools/assemble-pages.sh --skip-publish --output artifacts/site-broken --composer-dist artifacts/broken-composer; echo "exit $?"
pwsh -NoProfile -File tools/assemble-pages.ps1 -SkipPublish -Output artifacts/site-broken -ComposerDist artifacts/broken-composer; echo "exit $?"
```

**Expected**: both print the message from [site-assembly.md](contracts/site-assembly.md#composer-step) and a non-zero exit code.

A checkout without `.composer-src` still assembles, and the summary line says `composer: skipped`.

## 4. Look at the pages

Assemble a copy for a local address, so that the landing page's Composer links open the local renderers, and serve it. Python is only one way to do it; it does not support direct links such as `/composer/demos`, which the tests cover.

```bash
bash tools/assemble-pages.sh --skip-publish --base-url http://127.0.0.1:8080/blazejewicz.a2ui --output artifacts/preview/blazejewicz.a2ui
python -m http.server 8080 --bind 127.0.0.1 --directory artifacts/preview
```

Open `http://127.0.0.1:8080/blazejewicz.a2ui/` and compare each page with its canvas artboard in light and dark (SC-012, match with the canvas).

| Page | Look for |
| --- | --- |
| Landing | Hero complete at 1280 by 900. No sideways scrolling at 320px. "Błażejewicz" in Inter |
| Playground | Flight Status selected and visible in the list, JSON tab open. For the comparison, choose Login Form, because the canvas shows that example. Columns wrap in the order examples, surface, inspector |
| `/composer/`, from the four renderer links | The bar and frame follow Composer's theme button, not the system. No second scrollbar. No frame on Demos |
| `/blazor-composer/`, `/avalonia-composer/` | Site header, explanation, options table |

By hand, once, on the landing page, Playground and both host pages:

- At 200% zoom in a 1280px window, nothing is cut off and the page does not scroll sideways (SC-005, zoom and keyboard).
- With the keyboard alone, every link, button, field, tab and scrolling code block can be reached and used. Focus is always visible and follows the reading order, and the skip link comes first.

In the maintainer's review: in a Windows contrast theme, the selected row, the selected tab and the applied messages in the Playground can be told apart.

## 5. Playground flow

1. Choose Login Form, then the second message. **Expected**: "2 of 3 messages applied", and the form has no values from a third message.
2. Type into the email field, then choose the third message. **Expected**: the form is back to the example's own values.
3. Set the version select to "All (79)" and filter by `login`. **Expected**: three rows, each with a different label, one of them "minimal".
4. Choose "Custom catalog sample", then any example. **Expected**: only the example is selected.
5. Delete a bracket in the JSON tab and choose "Render JSON". **Expected**: an error under the editor; the text and the surface stay.
6. Replace the JSON with `[{"version":"1.0"}]` and choose "Render JSON". **Expected**: an error under the editor; the surface stays, with anything typed into it.
7. Choose "Copy share link" and open it in a new tab. **Expected**: the same surface.
8. Open the Playground with `#payload=%%%`. **Expected**: an error that stays, and no surface area.
9. With focus on a tab, press the right arrow, Home and End. **Expected**: the tabs change and the page does not scroll.

## 6. Hosted gallery and streaming demo

```powershell
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release
```

Open `/server`, `/wasm`, `/auto` and `/wasm-stream` at the address it prints.

**Expected**: the first three show the new layout with the heading "A2UI Blazor Gallery", the render-mode links and the mode badge. They show no site header and no "not sent to a server" note. The streaming demo renders and is readable. No console errors.

## 7. Showcase captures unchanged

```powershell
pwsh tools/visual-diff.ps1 -Base d2c955c -Renderer blazor -FailOnDiff
```

`d2c955c` is the last commit before this feature.

**Expected**: no differences (SC-010, captures and budgets unchanged).

## 8. Leftovers

```bash
git grep -nE "gallery-(kitchen-sink-btn|custom-catalog-toggle|preset-toggle|payload-input|payload-load)|step-all|--color-" -- site samples/A2Ui.Blazor.Gallery samples/A2Ui.Blazor.Gallery.Client tests docs/composer-dx.md
```

**Expected**: no output (SC-013, no leftovers of removed controls).

Read `docs/composer-dx.md` section 7 and `samples/A2Ui.Blazor.Gallery/README.md` once against the finished pages.
