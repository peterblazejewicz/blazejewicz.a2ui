# Deterministically assemble the GitHub Pages static showcase bundle (_site/).
# Requires only .NET SDK (with wasm-tools-net10 unless -SkipPublish) and PowerShell 5.1+.
# Usage: pwsh tools/assemble-pages.ps1 [-Output <dir>] [-BaseUrl <url>] [-SkipPublish] [-ComposerDist <dir>] [-BuildComposer]
param(
    [string]$Output = '_site',
    [string]$BaseUrl = 'https://peterblazejewicz.github.io/blazejewicz.a2ui',
    [switch]$SkipPublish,
    [string]$ComposerDist = '',
    [switch]$BuildComposer
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$hostedComposerOrigin = 'https://a2ui-project.github.io'
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

$normalizedBaseUrl = $BaseUrl.TrimEnd('/')
if ([string]::IsNullOrWhiteSpace($normalizedBaseUrl) -or
    $normalizedBaseUrl -cnotmatch "^https?://[A-Za-z0-9._~:@!\$'\(\)*+,;/\[\]-]+$") {
    [Console]::Error.WriteLine("assemble-pages: invalid -BaseUrl (must be http(s):// with no query string, fragment, '&', or whitespace): $BaseUrl")
    exit 2
}

$parsedUri = $null
if (-not [System.Uri]::TryCreate($normalizedBaseUrl, [System.UriKind]::Absolute, [ref]$parsedUri) -or
    [string]::IsNullOrWhiteSpace($parsedUri.Host)) {
    [Console]::Error.WriteLine("assemble-pages: invalid -BaseUrl (empty host): $BaseUrl")
    exit 2
}

$pagesOrigin = $parsedUri.GetLeftPart([System.UriPartial]::Authority)
$basePath = $parsedUri.AbsolutePath.TrimEnd('/')
if ($pagesOrigin -ceq $hostedComposerOrigin) {
    $expectedConfig = "{`"allowedOrigins`":[`"$hostedComposerOrigin`"]}"
} else {
    $expectedConfig = "{`"allowedOrigins`":[`"$pagesOrigin`",`"$hostedComposerOrigin`"]}"
}

if ([string]::IsNullOrWhiteSpace($Output)) {
    [Console]::Error.WriteLine("assemble-pages: -Output must not be empty")
    exit 2
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$outputPath = if ([System.IO.Path]::IsPathRooted($Output)) {
    [System.IO.Path]::GetFullPath($Output)
} else {
    [System.IO.Path]::GetFullPath((Join-Path $repoRoot $Output))
}

$outputRoot = [System.IO.Path]::GetPathRoot($outputPath)
$normOutput = $outputPath.TrimEnd('\', '/')
$normRepoRoot = $repoRoot.TrimEnd('\', '/')
$outputWithSep = $normOutput + [System.IO.Path]::DirectorySeparatorChar
if ($normOutput -eq $outputRoot.TrimEnd('\', '/') -or
    [string]::Equals($normOutput, $normRepoRoot, [System.StringComparison]::OrdinalIgnoreCase) -or
    $normRepoRoot.StartsWith($outputWithSep, [System.StringComparison]::OrdinalIgnoreCase)) {
    [Console]::Error.WriteLine("assemble-pages: refusing unsafe output directory (root, repo root, or ancestor): '$outputPath'")
    exit 2
}

function Invoke-ComposerBuild {
    param([string]$RepoRoot, [string]$BaseHref)

    $pinPath = Join-Path $RepoRoot 'tests\composer-pin.json'
    $pin = Get-Content -LiteralPath $pinPath -Raw | ConvertFrom-Json
    $nvmrcPath = Join-Path $RepoRoot '.nvmrc'
    $expectedNodeMajor = if (Test-Path -LiteralPath $nvmrcPath) {
        [int]((Get-Content -LiteralPath $nvmrcPath -Raw).Trim())
    } else {
        [int]$pin.nodeVersion
    }

    $nodeVersionText = (& node -v).Trim()
    $actualNodeMajor = [int](($nodeVersionText.TrimStart('v')).Split('.')[0])
    if ($actualNodeMajor -ne $expectedNodeMajor) {
        [Console]::Error.WriteLine("assemble-pages: Node.js $expectedNodeMajor.x is required to build Composer (found $nodeVersionText).")
        exit 2
    }

    $composerDir = Join-Path $RepoRoot '.composer-src'
    $outSubdir = 'dist/a2ui-composer-pages'
    $distDir = Join-Path $composerDir 'shell\dist\a2ui-composer-pages\browser'
    $gitDir = Join-Path $composerDir '.git'

    if (-not (Test-Path -LiteralPath $gitDir)) {
        if (Test-Path -LiteralPath $composerDir) {
            Remove-Item -LiteralPath $composerDir -Recurse -Force
        }
        & git clone --no-checkout $pin.repository $composerDir | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    $currentHead = (& git -C $composerDir rev-parse HEAD 2>$null)
    if ($LASTEXITCODE -ne 0 -or $currentHead.Trim() -ne $pin.commit -or -not (Test-Path -LiteralPath (Join-Path $composerDir 'package.json'))) {
        & git -C $composerDir cat-file -e "$($pin.commit)^{commit}" 2>$null
        if ($LASTEXITCODE -ne 0) {
            & git -C $composerDir fetch origin $pin.commit | Out-Host
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        }
        & git -C $composerDir checkout --force --detach $pin.commit | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    Push-Location $composerDir
    try {
        & corepack yarn install --immutable | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        & corepack yarn workspace a2ui-bridge build | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        foreach ($ws in @('ng-basic-catalog', 'lit-basic-catalog', 'react-basic-catalog', 'react-slack-catalog')) {
            & corepack yarn workspace $ws build | Out-Host
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        }

        & corepack yarn --cwd shell ng build "--base-href=$BaseHref" "--output-path=$outSubdir" | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    finally {
        Pop-Location
    }

    if (-not (Test-Path -LiteralPath (Join-Path $distDir 'index.html') -PathType Leaf)) {
        [Console]::Error.WriteLine("assemble-pages: built Composer dist missing index.html: $distDir")
        exit 1
    }

    return $distDir
}

function Remove-Ga4Scripts {
    param([string]$HtmlPath)

    $html = [System.IO.File]::ReadAllText($HtmlPath, $utf8NoBom)
    $cleaned = [System.Text.RegularExpressions.Regex]::Replace(
        $html,
        '<script\b[^>]*googletagmanager\.com/gtag/js[^>]*>.*?</script>',
        '',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase -bor [System.Text.RegularExpressions.RegexOptions]::Singleline
    )
    $cleaned = [System.Text.RegularExpressions.Regex]::Replace(
        $cleaned,
        '<script\b(?![^>]*\s+src\s*=)[^>]*>(?:(?!</script>).)*(?:gtag\s*\(|dataLayer)(?:(?!</script>).)*</script>',
        '',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase -bor [System.Text.RegularExpressions.RegexOptions]::Singleline
    )
    [System.IO.File]::WriteAllText($HtmlPath, $cleaned, $utf8NoBom)
}

function Clear-HostSidecarsAndStaleWasm {
    param([string]$HostDir, [string]$HostSlug)

    foreach ($brFile in @(Get-ChildItem -LiteralPath $HostDir -Recurse -File -Filter '*.br')) {
        Remove-Item -LiteralPath $brFile.FullName -Force
    }

    $frameworkDir = Join-Path $HostDir '_framework'
    $nativeWasms = @(Get-ChildItem -LiteralPath $frameworkDir -File -Filter 'dotnet.native.*.wasm')
    if ($nativeWasms.Count -gt 1) {
        $manifestText = ''
        foreach ($manifestName in @('blazor.boot.json', 'dotnet.boot.js')) {
            $manifestPath = Join-Path $frameworkDir $manifestName
            if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
                $manifestText += [System.IO.File]::ReadAllText($manifestPath, $utf8NoBom)
            }
        }

        $keep = $nativeWasms | Where-Object { $manifestText.Contains($_.Name) } | Select-Object -First 1
        if ($null -eq $keep) {
            $keep = $nativeWasms | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
        }

        foreach ($wasm in $nativeWasms) {
            if ($wasm.FullName -ne $keep.FullName) {
                Remove-Item -LiteralPath $wasm.FullName -Force
                $gzPair = "$($wasm.FullName).gz"
                if (Test-Path -LiteralPath $gzPair -PathType Leaf) {
                    Remove-Item -LiteralPath $gzPair -Force
                }
            }
        }
    }

    $remaining = @(Get-ChildItem -LiteralPath $frameworkDir -File -Filter 'dotnet.native.*.wasm')
    if ($remaining.Count -ne 1) {
        throw "self-check failed: expected exactly 1 dotnet.native.*.wasm in $HostSlug/_framework, found $($remaining.Count)"
    }
}

Push-Location $repoRoot
try {
    $propsDoc = [xml]([System.IO.File]::ReadAllText((Join-Path $repoRoot 'Directory.Build.props'), $utf8NoBom))
    $versionPrefix = ($propsDoc.Project.PropertyGroup | ForEach-Object { $_.VersionPrefix } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -First 1)
    if ([string]::IsNullOrWhiteSpace($versionPrefix)) {
        throw 'assemble-pages: could not read <VersionPrefix> from Directory.Build.props'
    }
    $versionPrefix = $versionPrefix.Trim()

    $blazorWwwroot = Join-Path $repoRoot 'samples\A2Ui.Blazor.Composer.Host\bin\Release\net10.0\publish\wwwroot'
    $avaloniaWwwroot = Join-Path $repoRoot 'samples\A2Ui.Avalonia.Composer.Host\bin\Release\net10.0-browser\publish\wwwroot'
    $playgroundWwwroot = Join-Path $repoRoot 'samples\A2Ui.Blazor.Gallery.Client\bin\Release\net10.0\publish\wwwroot'
    $catalogSrc = Join-Path $repoRoot 'catalogs\basic\v1\catalog.json'

    if (-not $SkipPublish) {
        foreach ($staleWwwroot in @($blazorWwwroot, $avaloniaWwwroot, $playgroundWwwroot)) {
            if (Test-Path -LiteralPath $staleWwwroot) {
                Remove-Item -LiteralPath $staleWwwroot -Recurse -Force
            }
        }

        & dotnet publish 'samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj' --configuration Release --tl:off
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        & dotnet publish 'samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj' --configuration Release --tl:off
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        & dotnet publish 'samples/A2Ui.Blazor.Gallery.Client/A2Ui.Blazor.Gallery.Client.csproj' --configuration Release --tl:off
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        & dotnet build 'samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj' --configuration Release --tl:off
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    if (-not (Test-Path -LiteralPath $blazorWwwroot -PathType Container)) {
        [Console]::Error.WriteLine("assemble-pages: missing Blazor WASM publish output: $blazorWwwroot")
        exit 1
    }

    if (-not (Test-Path -LiteralPath $avaloniaWwwroot -PathType Container)) {
        [Console]::Error.WriteLine("assemble-pages: missing Avalonia WASM publish output: $avaloniaWwwroot")
        exit 1
    }

    if (-not (Test-Path -LiteralPath $playgroundWwwroot -PathType Container)) {
        [Console]::Error.WriteLine("assemble-pages: missing Playground WASM publish output: $playgroundWwwroot")
        exit 1
    }

    $resolvedComposerDist = ''
    if (-not [string]::IsNullOrWhiteSpace($ComposerDist)) {
        $resolvedComposerDist = if ([System.IO.Path]::IsPathRooted($ComposerDist)) {
            [System.IO.Path]::GetFullPath($ComposerDist)
        } else {
            [System.IO.Path]::GetFullPath((Join-Path $repoRoot $ComposerDist))
        }
        if (-not (Test-Path -LiteralPath (Join-Path $resolvedComposerDist 'index.html') -PathType Leaf)) {
            [Console]::Error.WriteLine("assemble-pages: -ComposerDist missing index.html: $resolvedComposerDist")
            exit 1
        }
    } elseif ($BuildComposer) {
        $resolvedComposerDist = Invoke-ComposerBuild -RepoRoot $repoRoot -BaseHref "$basePath/composer/"
    } else {
        $cachedPagesDist = Join-Path $repoRoot '.composer-src\shell\dist\a2ui-composer-pages\browser'
        if (Test-Path -LiteralPath (Join-Path $cachedPagesDist 'index.html') -PathType Leaf) {
            $resolvedComposerDist = $cachedPagesDist
        }
    }

    $baseUrlEncoded = [System.Uri]::EscapeDataString($normalizedBaseUrl)

    $siteImagesDir = Join-Path $repoRoot 'site\images'
    if (-not (Test-Path -LiteralPath $siteImagesDir -PathType Container)) {
        [Console]::Error.WriteLine("assemble-pages: missing site/images directory: $siteImagesDir")
        exit 1
    }

    if (Test-Path -LiteralPath $outputPath) {
        Remove-Item -LiteralPath $outputPath -Recurse -Force
    }

    $cssDestDir = Join-Path $outputPath 'css'
    $imagesDestDir = Join-Path $outputPath 'images'
    $blazorDestDir = Join-Path $outputPath 'blazor-composer'
    $avaloniaDestDir = Join-Path $outputPath 'avalonia-composer'
    $playgroundDestDir = Join-Path $outputPath 'playground'
    $catalogDestDir = Join-Path $outputPath 'catalogs\basic\v1'

    New-Item -ItemType Directory -Path $cssDestDir, $imagesDestDir, $blazorDestDir, $avaloniaDestDir, $playgroundDestDir, $catalogDestDir -Force | Out-Null

    Copy-Item -LiteralPath (Join-Path $repoRoot 'site\css\site.css') -Destination (Join-Path $cssDestDir 'site.css') -Force
    Copy-Item -Path (Join-Path $siteImagesDir '*') -Destination $imagesDestDir -Force

    $template = [System.IO.File]::ReadAllText((Join-Path $repoRoot 'site\index.html'), $utf8NoBom)
    $rendered = $template.Replace('{{SITE_BASE_URL_ENCODED}}', $baseUrlEncoded).Replace('{{SITE_BASE_URL}}', $normalizedBaseUrl).Replace('{{VERSION}}', $versionPrefix)
    [System.IO.File]::WriteAllText((Join-Path $outputPath 'index.html'), $rendered, $utf8NoBom)

    [System.IO.File]::WriteAllBytes((Join-Path $outputPath '.nojekyll'), [byte[]]@())

    Copy-Item -Path (Join-Path $blazorWwwroot '*') -Destination $blazorDestDir -Recurse -Force
    Copy-Item -Path (Join-Path $avaloniaWwwroot '*') -Destination $avaloniaDestDir -Recurse -Force
    Copy-Item -Path (Join-Path $playgroundWwwroot '*') -Destination $playgroundDestDir -Recurse -Force

    $playgroundSrcHtml = Join-Path $playgroundDestDir 'playground.html'
    if (Test-Path -LiteralPath $playgroundSrcHtml -PathType Leaf) {
        Copy-Item -LiteralPath $playgroundSrcHtml -Destination (Join-Path $playgroundDestDir 'index.html') -Force
    }

    $examplesOut = Join-Path $playgroundDestDir 'examples.json'
    & dotnet run --no-build --configuration Release --project 'samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj' -- --export-examples $examplesOut
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (-not [string]::IsNullOrWhiteSpace($resolvedComposerDist)) {
        $composerDestDir = Join-Path $outputPath 'composer'
        New-Item -ItemType Directory -Path $composerDestDir -Force | Out-Null
        Copy-Item -Path (Join-Path $resolvedComposerDist '*') -Destination $composerDestDir -Recurse -Force

        $composerIndex = Join-Path $composerDestDir 'index.html'
        Remove-Ga4Scripts -HtmlPath $composerIndex
        Copy-Item -LiteralPath $composerIndex -Destination (Join-Path $composerDestDir '404.html') -Force

        $composerHtmlCheck = [System.IO.File]::ReadAllText($composerIndex, $utf8NoBom)
        if ($composerHtmlCheck -match 'googletagmanager\.com|google-analytics\.com|gtag\s*\(') {
            throw 'self-check failed: GA4 reference remained in composer/index.html'
        }
    }

    $catalogDest = Join-Path $catalogDestDir 'catalog.json'
    Copy-Item -LiteralPath $catalogSrc -Destination $catalogDest -Force

    Clear-HostSidecarsAndStaleWasm -HostDir $blazorDestDir -HostSlug 'blazor-composer'
    Clear-HostSidecarsAndStaleWasm -HostDir $avaloniaDestDir -HostSlug 'avalonia-composer'

    # Lock published origin allowlists to the Pages origin and hosted A2UI Composer origin;
    # source wwwroot/composer-config.json files keep loopback origins for local dev.
    [System.IO.File]::WriteAllText((Join-Path $blazorDestDir 'composer-config.json'), $expectedConfig, $utf8NoBom)
    [System.IO.File]::WriteAllText((Join-Path $avaloniaDestDir 'composer-config.json'), $expectedConfig, $utf8NoBom)
    foreach ($sidecar in @('composer-config.json.br', 'composer-config.json.gz')) {
        foreach ($hostDest in @($blazorDestDir, $avaloniaDestDir)) {
            $sidecarPath = Join-Path $hostDest $sidecar
            if (Test-Path -LiteralPath $sidecarPath -PathType Leaf) {
                Remove-Item -LiteralPath $sidecarPath -Force
            }
        }
    }

    # Post-assembly self-checks.
    if (-not (Test-Path -LiteralPath (Join-Path $outputPath '.nojekyll') -PathType Leaf)) {
        throw 'self-check failed: missing .nojekyll'
    }

    $indexOut = Join-Path $outputPath 'index.html'
    if (-not (Test-Path -LiteralPath $indexOut -PathType Leaf)) {
        throw 'self-check failed: missing index.html'
    }

    if (-not (Test-Path -LiteralPath (Join-Path $cssDestDir 'site.css') -PathType Leaf)) {
        throw 'self-check failed: missing css/site.css'
    }

    $copiedImages = @(Get-ChildItem -LiteralPath $imagesDestDir -File -Filter '*.png')
    if ($copiedImages.Count -eq 0) {
        throw 'self-check failed: missing PNG assets in images/'
    }

    $indexText = [System.IO.File]::ReadAllText($indexOut, $utf8NoBom)
    if ($indexText.Contains('{{SITE_BASE_URL')) {
        throw 'self-check failed: unreplaced {{SITE_BASE_URL placeholder in index.html'
    }
    if ($indexText.Contains('{{VERSION')) {
        throw 'self-check failed: unreplaced {{VERSION placeholder in index.html'
    }

    if (-not (Test-Path -LiteralPath (Join-Path $playgroundDestDir 'index.html') -PathType Leaf)) {
        throw 'self-check failed: missing playground/index.html'
    }

    if (-not (Test-Path -LiteralPath $examplesOut -PathType Leaf)) {
        throw 'self-check failed: missing playground/examples.json'
    }

    if (-not (Test-Path -LiteralPath (Join-Path $blazorDestDir '_framework') -PathType Container)) {
        throw 'self-check failed: missing blazor-composer/_framework'
    }

    if (-not (Test-Path -LiteralPath (Join-Path $avaloniaDestDir '_framework') -PathType Container)) {
        throw 'self-check failed: missing avalonia-composer/_framework'
    }

    $srcBytes = [System.IO.File]::ReadAllBytes($catalogSrc)
    $dstBytes = [System.IO.File]::ReadAllBytes($catalogDest)
    if (-not [System.Linq.Enumerable]::SequenceEqual($srcBytes, $dstBytes)) {
        throw 'self-check failed: catalog.json does not match upstream verbatim'
    }

    foreach ($hostDir in @('blazor-composer', 'avalonia-composer')) {
        $actualHostDir = Join-Path $outputPath $hostDir
        $actualConfig = [System.IO.File]::ReadAllText((Join-Path $actualHostDir 'composer-config.json'), $utf8NoBom)
        if ($actualConfig -cne $expectedConfig) {
            throw "self-check failed: $hostDir/composer-config.json mismatch: $actualConfig"
        }
        $remainingBr = @(Get-ChildItem -LiteralPath $actualHostDir -Recurse -File -Filter '*.br')
        if ($remainingBr.Count -ne 0) {
            throw "self-check failed: unexpected .br sidecar(s) in $hostDir"
        }
    }

    Write-Output "assemble-pages: assembled $outputPath (base URL: $normalizedBaseUrl, version: $versionPrefix, composer: $(if ($resolvedComposerDist) { 'included' } else { 'skipped' }))"
}
finally {
    Pop-Location
}
