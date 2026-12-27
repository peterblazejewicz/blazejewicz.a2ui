# Deterministically assemble the GitHub Pages static showcase bundle (_site/).
# Requires only .NET SDK (with wasm-tools-net10 unless -SkipPublish) and PowerShell 5.1+.
# Usage: pwsh tools/assemble-pages.ps1 [-Output <dir>] [-BaseUrl <url>] [-SkipPublish]
param(
    [string]$Output = '_site',
    [string]$BaseUrl = 'https://peterblazejewicz.github.io/blazejewicz.a2ui',
    [switch]$SkipPublish
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$expectedConfig = '{"allowedOrigins":["https://a2ui-project.github.io"]}'
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

$normalizedBaseUrl = $BaseUrl.TrimEnd('/')
if ([string]::IsNullOrWhiteSpace($normalizedBaseUrl) -or
    $normalizedBaseUrl -cnotmatch "^https?://[A-Za-z0-9._~:@!\$'\(\)*+,;/-]+$") {
    [Console]::Error.WriteLine("assemble-pages: invalid -BaseUrl (must be http(s):// with no query string, fragment, '&', or whitespace): $BaseUrl")
    exit 2
}

$parsedUri = $null
if (-not [System.Uri]::TryCreate($normalizedBaseUrl, [System.UriKind]::Absolute, [ref]$parsedUri) -or
    [string]::IsNullOrWhiteSpace($parsedUri.Host)) {
    [Console]::Error.WriteLine("assemble-pages: invalid -BaseUrl (empty host): $BaseUrl")
    exit 2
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

Push-Location $repoRoot
try {
    $blazorWwwroot = Join-Path $repoRoot 'samples\A2Ui.Blazor.Composer.Host\bin\Release\net10.0\publish\wwwroot'
    $avaloniaWwwroot = Join-Path $repoRoot 'samples\A2Ui.Avalonia.Composer.Host\bin\Release\net10.0-browser\publish\wwwroot'
    $catalogSrc = Join-Path $repoRoot 'catalogs\basic\v1\catalog.json'

    if (-not $SkipPublish) {
        & dotnet publish 'samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj' --configuration Release --tl:off
        if ($LASTEXITCODE -ne 0) {
            exit $LASTEXITCODE
        }

        & dotnet publish 'samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj' --configuration Release --tl:off
        if ($LASTEXITCODE -ne 0) {
            exit $LASTEXITCODE
        }
    }

    if (-not (Test-Path -LiteralPath $blazorWwwroot -PathType Container)) {
        [Console]::Error.WriteLine("assemble-pages: missing Blazor WASM publish output: $blazorWwwroot")
        exit 1
    }

    if (-not (Test-Path -LiteralPath $avaloniaWwwroot -PathType Container)) {
        [Console]::Error.WriteLine("assemble-pages: missing Avalonia WASM publish output: $avaloniaWwwroot")
        exit 1
    }

    if (-not (Test-Path -LiteralPath $catalogSrc -PathType Leaf)) {
        [Console]::Error.WriteLine("assemble-pages: missing upstream catalog file: $catalogSrc")
        exit 1
    }

    $baseUrlEncoded = [System.Uri]::EscapeDataString($normalizedBaseUrl)

    if (Test-Path -LiteralPath $outputPath) {
        Remove-Item -LiteralPath $outputPath -Recurse -Force
    }

    $cssDestDir = Join-Path $outputPath 'css'
    $blazorDestDir = Join-Path $outputPath 'blazor-composer'
    $avaloniaDestDir = Join-Path $outputPath 'avalonia-composer'
    $catalogDestDir = Join-Path $outputPath 'catalogs\basic\v1'

    New-Item -ItemType Directory -Path $cssDestDir, $blazorDestDir, $avaloniaDestDir, $catalogDestDir -Force | Out-Null

    Copy-Item -LiteralPath (Join-Path $repoRoot 'site\css\site.css') -Destination (Join-Path $cssDestDir 'site.css') -Force

    $template = [System.IO.File]::ReadAllText((Join-Path $repoRoot 'site\index.html'), $utf8NoBom)
    $rendered = $template.Replace('{{SITE_BASE_URL_ENCODED}}', $baseUrlEncoded).Replace('{{SITE_BASE_URL}}', $normalizedBaseUrl)
    [System.IO.File]::WriteAllText((Join-Path $outputPath 'index.html'), $rendered, $utf8NoBom)

    [System.IO.File]::WriteAllBytes((Join-Path $outputPath '.nojekyll'), [byte[]]@())

    Copy-Item -Path (Join-Path $blazorWwwroot '*') -Destination $blazorDestDir -Recurse -Force
    Copy-Item -Path (Join-Path $avaloniaWwwroot '*') -Destination $avaloniaDestDir -Recurse -Force

    $catalogDest = Join-Path $catalogDestDir 'catalog.json'
    Copy-Item -LiteralPath $catalogSrc -Destination $catalogDest -Force

    # Lock published origin allowlists to the hosted A2UI Composer origin only;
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

    $indexText = [System.IO.File]::ReadAllText($indexOut, $utf8NoBom)
    if ($indexText.Contains('{{SITE_BASE_URL')) {
        throw 'self-check failed: unreplaced {{SITE_BASE_URL placeholder in index.html'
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
        $actualConfig = [System.IO.File]::ReadAllText((Join-Path (Join-Path $outputPath $hostDir) 'composer-config.json'), $utf8NoBom)
        if ($actualConfig -cne $expectedConfig) {
            throw "self-check failed: $hostDir/composer-config.json mismatch: $actualConfig"
        }
    }

    Write-Output "assemble-pages: assembled $outputPath (base URL: $normalizedBaseUrl)"
}
finally {
    Pop-Location
}
