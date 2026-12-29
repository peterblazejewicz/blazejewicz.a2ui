# Verification gate for Blazejewicz.A2Ui.
# Runs format check, Release build, and Tier 0/1 tests by default.
# Pass -E2E for Tier 2 Blazor browser E2E tests, -Visual for Avalonia Skia visual tests, and -Wasm for standalone WASM Composer host checks.
param(
    [switch]$E2E,
    [switch]$Visual,
    [switch]$Wasm,
    [switch]$NoRestore
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')

function Invoke-Step {
    param(
        [Parameter(Mandatory = $true)][string]$Name,
        [Parameter(Mandatory = $true)][string[]]$Arguments
    )

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        [Console]::Error.WriteLine("verify: ${Name}: FAILED (exit code $LASTEXITCODE)")
        exit $LASTEXITCODE
    }

    Write-Output "verify: ${Name}: ok"
}

Push-Location $repoRoot
try {
    Invoke-Step 'format (A2Ui.slnx)' @('format', 'A2Ui.slnx', '--verify-no-changes')

    $buildArgs = @('build', 'A2Ui.slnx', '--configuration', 'Release', '--tl:off')
    if ($NoRestore) {
        $buildArgs += '--no-restore'
    }
    Invoke-Step 'build (A2Ui.slnx Release)' $buildArgs

    Invoke-Step 'test Tier 0/1 (A2Ui.slnx)' @(
        'test', 'A2Ui.slnx', '--configuration', 'Release', '--no-build',
        '--', '--filter-not-trait', 'Category=E2E', '--filter-not-trait', 'Category=Visual', '--ignore-exit-code', '8'
    )

    if ($Visual) {
        Invoke-Step 'test Tier 2 Avalonia Visual' @(
            'test', 'tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj',
            '--configuration', 'Release', '--no-build',
            '--', '--filter-trait', 'Category=Visual'
        )
    }

    if ($E2E) {
        Invoke-Step 'test Tier 2 Blazor E2E' @(
            'test', 'tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj',
            '--configuration', 'Release', '--no-build',
            '--', '--filter-trait', 'Category=E2E'
        )
    }

    if ($Wasm) {
        Invoke-Step 'format (A2Ui.Wasm.slnx)' @('format', 'A2Ui.Wasm.slnx', '--verify-no-changes')
        Invoke-Step 'publish Blazor WASM Composer host' @(
            'publish', 'samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj',
            '--configuration', 'Release', '--tl:off'
        )
        Invoke-Step 'publish Avalonia WASM Composer host' @(
            'publish', 'samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj',
            '--configuration', 'Release', '--tl:off'
        )
        Invoke-Step 'build WASM E2E tests' @(
            'build', 'tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj',
            '--configuration', 'Release', '--tl:off'
        )
        Invoke-Step 'test Tier 3 WASM E2E' @(
            'test', 'tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj',
            '--configuration', 'Release', '--no-build',
            '--', '--filter-trait', 'Category=E2E', '--filter-not-trait', 'Layer=PagesStaticSite'
        )
    }

    Write-Output 'verify: all steps passed'
}
finally {
    Pop-Location
}
