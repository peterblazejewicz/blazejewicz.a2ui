# Cached same-OS before/after visual diff wrapper for Blazejewicz.A2Ui.
# Uses a single warm reusable git worktree under .visual-cache/worktree/ and pure .NET A2Ui.VisualDiff.
param(
    [string]$Base = 'HEAD',
    [ValidateSet('auto', 'avalonia', 'blazor', 'all')]
    [string]$Renderer = 'auto',
    [string]$Filter = '',
    [switch]$FailOnDiff,
    [switch]$RefreshBase,
    [string]$Out = '.visual-cache/report/index.html'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$cacheRoot = Join-Path $repoRoot '.visual-cache'
$worktreeDir = Join-Path $cacheRoot 'worktree'
$currentDir = Join-Path $cacheRoot 'current'
$reportPath = if ([System.IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $repoRoot $Out }

function Invoke-Checked {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [Parameter(Mandatory = $true)][string[]]$Arguments
    )

    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "visual-diff: command failed ($LASTEXITCODE): $FilePath $($Arguments -join ' ')"
    }
}

function Invoke-BuildAndCapture {
    param(
        [Parameter(Mandatory = $true)][string]$Root,
        [Parameter(Mandatory = $true)][string]$TargetRenderer,
        [Parameter(Mandatory = $true)][string]$OutputDir,
        [Parameter(Mandatory = $true)][bool]$ApplyFilter,
        [Parameter(Mandatory = $true)][bool]$DisableBuildServers
    )

    $captureOut = Join-Path $OutputDir $TargetRenderer
    if (Test-Path $captureOut) {
        Remove-Item -Recurse -Force $captureOut
    }
    New-Item -ItemType Directory -Force -Path $captureOut | Out-Null

    $prevDir = $env:A2UI_VISUAL_CAPTURE_DIR
    $prevFilter = $env:A2UI_VISUAL_FILTER
    try {
        $env:A2UI_VISUAL_CAPTURE_DIR = $captureOut
        if ($ApplyFilter -and -not [string]::IsNullOrEmpty($Filter)) {
            $env:A2UI_VISUAL_FILTER = $Filter
        } else {
            Remove-Item Env:A2UI_VISUAL_FILTER -ErrorAction SilentlyContinue
        }

        $proj = if ($TargetRenderer -eq 'avalonia') {
            Join-Path $Root 'tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj'
        } else {
            Join-Path $Root 'tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj'
        }

        $buildArgs = @('build', $proj, '--configuration', 'Release', '--tl:off')
        if ($DisableBuildServers) {
            # Isolate the nested worktree build from the parent repository's .globalconfig so Roslyn does not report MultipleGlobalAnalyzerKeys.
            $isolateTargets = Join-Path $cacheRoot 'worktree-isolate.targets'
            $parentGlobalConfig = Join-Path $repoRoot '.globalconfig'
            $targetsXml = @'
<Project>
  <Target Name="_ExcludeParentGlobalConfig" BeforeTargets="CoreCompile">
    <ItemGroup>
      <GlobalAnalyzerConfigFiles Remove="$(A2UiVisualDiffParentGlobalConfig)" />
      <EditorConfigFiles Remove="$(A2UiVisualDiffParentGlobalConfig)" />
    </ItemGroup>
  </Target>
</Project>
'@
            Set-Content -Path $isolateTargets -Value $targetsXml -Encoding utf8
            $buildArgs += @(
                '--disable-build-servers',
                '-p:UseSharedCompilation=false',
                "-p:CustomAfterMicrosoftCommonTargets=$isolateTargets",
                "-p:A2UiVisualDiffParentGlobalConfig=$parentGlobalConfig"
            )
        }
        Invoke-Checked 'dotnet' $buildArgs
        Invoke-Checked 'dotnet' @('test', $proj, '--configuration', 'Release', '--no-build', '--', '--filter-trait', 'Layer=VisualCapture')
    }
    finally {
        if ($null -eq $prevDir) { Remove-Item Env:A2UI_VISUAL_CAPTURE_DIR -ErrorAction SilentlyContinue } else { $env:A2UI_VISUAL_CAPTURE_DIR = $prevDir }
        if ($null -eq $prevFilter) { Remove-Item Env:A2UI_VISUAL_FILTER -ErrorAction SilentlyContinue } else { $env:A2UI_VISUAL_FILTER = $prevFilter }
    }
}

Push-Location $repoRoot
try {
    $prevEap = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        if ($Base.StartsWith('-', [System.StringComparison]::Ordinal)) {
            $baseSha = $null
            $revParseExit = 1
        } else {
            $baseSha = (& git rev-parse --verify --end-of-options "$Base^{commit}" 2>$null)
            $revParseExit = $LASTEXITCODE
        }
    }
    finally {
        $ErrorActionPreference = $prevEap
    }
    if ($revParseExit -ne 0 -or [string]::IsNullOrWhiteSpace($baseSha)) {
        [Console]::Error.WriteLine("visual-diff: unable to resolve git commit for --base '$Base'")
        exit 2
    }
    $baseSha = $baseSha.Trim()
    $baseSha7 = $baseSha.Substring(0, 7)

    # Auto-scope renderer from changed files when omitted.
    $effectiveRenderer = $Renderer
    if ($effectiveRenderer -eq 'auto') {
        $changedFiles = @(& git diff --name-only $baseSha)
        $hasAvalonia = $false
        $hasBlazor = $false
        $hasShared = $false
        foreach ($file in $changedFiles) {
            if ($file -match '^(src/A2Ui\.Avalonia/|tests/A2Ui\.Avalonia)') {
                $hasAvalonia = $true
            } elseif ($file -match '^(src/A2Ui\.Blazor/|tests/A2Ui\.Blazor|samples/A2Ui\.Blazor)') {
                $hasBlazor = $true
            } else {
                $hasShared = $true
            }
        }

        if ($hasShared -or ($hasAvalonia -and $hasBlazor) -or (-not $hasAvalonia -and -not $hasBlazor)) {
            $effectiveRenderer = 'all'
        } elseif ($hasAvalonia) {
            $effectiveRenderer = 'avalonia'
        } else {
            $effectiveRenderer = 'blazor'
        }
    }

    $renderers = if ($effectiveRenderer -eq 'all') { @('avalonia', 'blazor') } else { @($effectiveRenderer) }

    # Preflight check: fail fast if base commit predates showcase capture tests.
    foreach ($r in $renderers) {
        $requiredPath = if ($r -eq 'avalonia') {
            'tests/A2Ui.Avalonia.VisualTests/ThemeShowcaseCaptureTests.cs'
        } else {
            'tests/A2Ui.Blazor.E2E.Tests/Suites/ThemeShowcaseCaptureE2eTests.cs'
        }
        $prevEap = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            & git cat-file -e "${baseSha}:${requiredPath}" 2>$null
            $catExit = $LASTEXITCODE
        }
        finally {
            $ErrorActionPreference = $prevEap
        }
        if ($catExit -ne 0) {
            [Console]::Error.WriteLine("visual-diff: base commit $baseSha7 predates '$requiredPath'; choose a base commit that includes Milestone 8 visual capture tests.")
            exit 2
        }
    }

    $baseCacheDir = Join-Path $cacheRoot $baseSha7
    $needsBaseCapture = @()
    foreach ($r in $renderers) {
        $marker = Join-Path (Join-Path $baseCacheDir $r) '.complete'
        if ($RefreshBase -or -not (Test-Path $marker)) {
            $needsBaseCapture += $r
        }
    }

    if ($needsBaseCapture.Count -gt 0) {
        New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null
        if (-not (Test-Path (Join-Path $worktreeDir '.git'))) {
            if (Test-Path $worktreeDir) {
                Remove-Item -Recurse -Force $worktreeDir
            }
            Invoke-Checked 'git' @('worktree', 'add', '--detach', $worktreeDir, $baseSha)
        } else {
            $wtSha = (& git -C $worktreeDir rev-parse HEAD).Trim()
            if ($wtSha -ne $baseSha) {
                Invoke-Checked 'git' @('-C', $worktreeDir, 'checkout', '--detach', '--force', $baseSha)
                Invoke-Checked 'git' @('-C', $worktreeDir, 'clean', '-fd')
            }
        }

        foreach ($r in $needsBaseCapture) {
            Write-Output "visual-diff: capturing base ($baseSha7) for renderer '$r'..."
            Invoke-BuildAndCapture -Root $worktreeDir -TargetRenderer $r -OutputDir $baseCacheDir -ApplyFilter $false -DisableBuildServers $true
            Set-Content -Path (Join-Path (Join-Path $baseCacheDir $r) '.complete') -Value $baseSha -NoNewline
        }
    } else {
        Write-Output "visual-diff: reusing warm base cache for $baseSha7 ($($renderers -join ', '))"
    }

    foreach ($r in $renderers) {
        Write-Output "visual-diff: capturing working tree for renderer '$r'..."
        Invoke-BuildAndCapture -Root $repoRoot -TargetRenderer $r -OutputDir $currentDir -ApplyFilter $true -DisableBuildServers $false
    }

    $diffProj = Join-Path $repoRoot 'tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj'
    Invoke-Checked 'dotnet' @('build', $diffProj, '--configuration', 'Release', '--tl:off')

    $diffArgs = @(
        'run', '--project', $diffProj, '--no-build', '-c', 'Release', '--',
        '--before', $baseCacheDir,
        '--after', $currentDir,
        '--out', $reportPath,
        '--base-sha', $baseSha7,
        '--renderer', $effectiveRenderer
    )
    if (-not [string]::IsNullOrEmpty($Filter)) {
        $diffArgs += @('--filter', $Filter)
    }
    if ($FailOnDiff) {
        $diffArgs += '--fail-on-diff'
    }

    & dotnet @diffArgs
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
