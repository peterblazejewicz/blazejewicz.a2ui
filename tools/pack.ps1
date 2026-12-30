# Packs the five libraries of src/ (Blazejewicz.AgUi.Protocol, Blazejewicz.A2Ui.Core,
# Blazejewicz.A2Ui.AgUi, Blazejewicz.A2Ui.Avalonia, and Blazejewicz.A2Ui.Blazor) into NuGet
# packages as the lock-step:a2ui train, and verifies the generated .nuspec metadata.
#
# Windows PowerShell 5.1+ compatible counterpart to tools/pack.sh.
#
# Usage:
#   powershell -NoProfile -File tools/pack.ps1 [-Local] [-Out <folder>] [-- <msbuild args>]
#
# Exit:
#   0  All five packages packed and verified (exact stamp, lock-step:a2ui tag, and [stamp]
#      intra-repository dependency ranges).
#   1  Dirty working tree in committed mode, existing local package collision, missing package,
#      version/tag/dependency mismatch in .nuspec, or lock-step prefix disagreement.
#   2  Bad arguments, missing required tool (dotnet, git), not a git checkout,
#      unlisted packable project in src/, or invalid VersionPrefix.

param(
    [switch]$Local,
    [string]$Out = '',
    [switch]$Help,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$ExtraArgs = @()
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Help) {
    Get-Content -LiteralPath $PSCommandPath -TotalCount 16 | ForEach-Object { $_ -replace '^# ?', '' }
    exit 0
}

$msbuildArgs = @()
if ($ExtraArgs.Count -gt 0) {
    if ($ExtraArgs[0] -eq '--') {
        if ($ExtraArgs.Count -gt 1) {
            $msbuildArgs = $ExtraArgs[1..($ExtraArgs.Count - 1)]
        }
    } else {
        [Console]::Error.WriteLine("==> 2: unknown argument '$($ExtraArgs[0])'. Usage: tools/pack.ps1 [-Local] [-Out <folder>] [-- <msbuild args>]")
        exit 2
    }
}

$here = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$plannedProjects = @(
    'src/AgUi.Protocol/AgUi.Protocol.csproj',
    'src/A2Ui.Core/A2Ui.Core.csproj',
    'src/A2Ui.AgUi/A2Ui.AgUi.csproj',
    'src/A2Ui.Avalonia/A2Ui.Avalonia.csproj',
    'src/A2Ui.Blazor/A2Ui.Blazor.csproj'
)
$nonTrainProjects = @(
    'src/A2Ui.Composer/A2Ui.Composer.csproj',
    'src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj',
    'src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj'
)
$train = 'a2ui'

function Write-Diag {
    param([string]$Message = '')
    if ($Local) {
        [Console]::Error.WriteLine($Message)
    } else {
        [Console]::Out.WriteLine($Message)
    }
}

function Get-MsBuildProperty {
    param(
        [string]$RelativeProject,
        [string]$PropertyName
    )
    $full = Join-Path $here $RelativeProject
    $output = & dotnet msbuild $full -nologo "-getProperty:$PropertyName" 2>$null
    if ($LASTEXITCODE -ne 0) {
        [Console]::Error.WriteLine("==> 2: dotnet msbuild could not read $PropertyName of $RelativeProject. NOTHING was packed.")
        exit 2
    }
    if ($null -eq $output) {
        return ''
    }
    return (($output | Out-String).Trim())
}

function Get-RelativeRepoPath {
    param([string]$FullPath)
    $normRoot = $here.TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar
    if ($FullPath.StartsWith($normRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $FullPath.Substring($normRoot.Length).Replace('\', '/')
    }
    return $FullPath.Replace('\', '/')
}

foreach ($tool in @('dotnet', 'git')) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        Write-Diag "==> 2: $tool is not on the PATH. NOTHING was packed."
        exit 2
    }
}

$prevErrorPref = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    & git -C $here rev-parse --git-dir *> $null
} finally {
    $ErrorActionPreference = $prevErrorPref
}
if ($LASTEXITCODE -ne 0) {
    Write-Diag "==> 2: $here is not a git checkout. NOTHING was packed."
    exit 2
}

if (-not [string]::IsNullOrWhiteSpace($Out) -and -not $Local -and (Test-Path -LiteralPath $Out -PathType Container)) {
    $existing = @(Get-ChildItem -LiteralPath $Out -Force)
    if ($existing.Count -gt 0) {
        Write-Diag "==> 2: -Out names a folder that is not empty, and a committed pack clears its output folder."
        Write-Diag "    Specify an empty folder. NOTHING was packed."
        exit 2
    }
}

foreach ($proj in $plannedProjects) {
    if (-not (Test-Path -LiteralPath (Join-Path $here $proj) -PathType Leaf)) {
        Write-Diag "==> 2: planned project $proj does not exist. NOTHING was packed."
        exit 2
    }
}

# Verify no packable project under src/ is missing from plannedProjects or nonTrainProjects.
$srcDir = Join-Path $here 'src'
foreach ($csproj in (Get-ChildItem -Path (Join-Path $srcDir '*\*.csproj') -File)) {
    $rel = Get-RelativeRepoPath -FullPath $csproj.FullName
    if ($plannedProjects -contains $rel) {
        continue
    }
    if ($nonTrainProjects -contains $rel) {
        $projTrain = Get-MsBuildProperty -RelativeProject $rel -PropertyName 'LockStepTrain'
        if (-not [string]::IsNullOrWhiteSpace($projTrain)) {
            Write-Diag "==> 2: non-train project $rel must not declare LockStepTrain (found '$projTrain'). NOTHING was packed."
            exit 2
        }
        continue
    }
    $isPackable = (Get-MsBuildProperty -RelativeProject $rel -PropertyName 'IsPackable').ToLowerInvariant()
    if ($isPackable -ne 'false') {
        Write-Diag "==> 2: $rel is packable and is not in plannedProjects or nonTrainProjects. NOTHING was packed."
        exit 2
    }
}

if (-not $Local) {
    $dirty = (& git -C $here status --porcelain | Out-String).Trim()
    if (-not [string]::IsNullOrWhiteSpace($dirty)) {
        Write-Diag "==> 1: the working tree is DIRTY, so a committed pack would name a commit that does"
        Write-Diag "    not match the packed bytes. Commit first, discard changes, or use -Local."
        foreach ($line in (& git -C $here status --short)) {
            Write-Diag "    $line"
        }
        exit 1
    }
}

$commit = (& git -C $here rev-parse HEAD | Out-String).Trim()
$count = (& git -C $here rev-list --count HEAD | Out-String).Trim()
$short = (& git -C $here rev-parse --short=7 HEAD | Out-String).Trim()

if ($Local) {
    $defaultOut = Join-Path $here 'artifacts\local-feed'
    $epochMs = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    $stampTail = "local.$count.g$short.$epochMs"
} else {
    $defaultOut = Join-Path $here 'artifacts\packages'
    $stampTail = "dev.$count.g$short"
}

$outDir = if ([string]::IsNullOrWhiteSpace($Out)) {
    $defaultOut
} elseif ([System.IO.Path]::IsPathRooted($Out)) {
    [System.IO.Path]::GetFullPath($Out)
} else {
    [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path $Out))
}

$ids = @()
$versions = @()
$prefixes = @()

foreach ($proj in $plannedProjects) {
    $prefix = Get-MsBuildProperty -RelativeProject $proj -PropertyName 'VersionPrefix'
    if ($prefix -notmatch '^0\.\d+\.\d+$') {
        Write-Diag "==> 2: $proj evaluates to VersionPrefix '$prefix'; expected 0.<minor>.<patch>. NOTHING was packed."
        exit 2
    }
    $id = Get-MsBuildProperty -RelativeProject $proj -PropertyName 'PackageId'
    if ([string]::IsNullOrWhiteSpace($id)) {
        Write-Diag "==> 2: $proj has an empty PackageId. NOTHING was packed."
        exit 2
    }
    $version = "$prefix-$stampTail"
    if ($version -notmatch '^\d+\.\d+\.\d+-(dev|local)\.\d+\.g[0-9a-f]{7,}(\.\d+)?$') {
        Write-Diag "==> 2: computed version '$version' does not match the required stamp format. NOTHING was packed."
        exit 2
    }
    $candidatePkg = Join-Path $outDir "$id.$version.nupkg"
    if ($Local -and (Test-Path -LiteralPath $candidatePkg -PathType Leaf)) {
        Write-Diag "==> 1: $(Get-RelativeRepoPath -FullPath $candidatePkg) already exists. Run again. NOTHING was packed."
        exit 1
    }
    $ids += $id
    $versions += $version
    $prefixes += $prefix
    Write-Diag "==> ${id}: $version"
}

for ($i = 0; $i -lt $ids.Count; $i++) {
    if ($prefixes[$i] -cne $prefixes[0]) {
        Write-Diag "==> 1: $($ids[$i]) has VersionPrefix $($prefixes[$i]) while $($ids[0]) has $($prefixes[0])."
        Write-Diag "    All members of lock-step:$train must share one VersionPrefix. NOTHING was packed."
        exit 1
    }
}

Write-Diag "==> packing into $(Get-RelativeRepoPath -FullPath $outDir) at commit $commit"
if (-not $Local -and (Test-Path -LiteralPath $outDir)) {
    Remove-Item -LiteralPath $outDir -Recurse -Force
}
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

foreach ($proj in $plannedProjects) {
    $packArgs = @('pack', (Join-Path $here $proj), '-c', 'Release', "-p:VersionSuffix=$stampTail", '-o', $outDir)
    if (-not $Local) {
        $packArgs += '-p:ContinuousIntegrationBuild=true'
    }
    if ($msbuildArgs.Count -gt 0) {
        $packArgs += $msbuildArgs
    }
    if ($Local) {
        $prevErrorPref = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $packOutput = & dotnet @packArgs 2>&1
            $packExit = $LASTEXITCODE
        } finally {
            $ErrorActionPreference = $prevErrorPref
        }
        foreach ($line in $packOutput) {
            [Console]::Error.WriteLine([string]$line)
        }
    } else {
        & dotnet @packArgs
        $packExit = $LASTEXITCODE
    }
    if ($packExit -ne 0) {
        exit $packExit
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

$stampById = @{}
for ($i = 0; $i -lt $ids.Count; $i++) {
    $stampById[$ids[$i]] = $versions[$i]
}

Write-Diag ''
Write-Diag "==> verifying packages from commit $commit"
$packed = 0
$wrong = 0

for ($i = 0; $i -lt $ids.Count; $i++) {
    $id = $ids[$i]
    $stamp = $versions[$i]
    $pkgPath = Join-Path $outDir "$id.$stamp.nupkg"
    if (-not (Test-Path -LiteralPath $pkgPath -PathType Leaf)) {
        Write-Diag "    ** missing package $id.$stamp.nupkg in $(Get-RelativeRepoPath -FullPath $outDir)"
        $wrong++
        continue
    }

    $packed++
    $sha256 = [System.Security.Cryptography.SHA256]::Create()
    $pkgStream = [System.IO.File]::OpenRead($pkgPath)
    try {
        $hashBytes = $sha256.ComputeHash($pkgStream)
        $sha = ([System.BitConverter]::ToString($hashBytes)).Replace('-', '').ToLowerInvariant()
    } finally {
        $pkgStream.Dispose()
        $sha256.Dispose()
    }
    Write-Diag "    $(Get-RelativeRepoPath -FullPath $pkgPath)"
    Write-Diag "        sha256 $sha"
    Write-Diag "        commit $commit"

    $zip = [System.IO.Compression.ZipFile]::OpenRead($pkgPath)
    try {
        $nuspecEntry = $zip.Entries | Where-Object { $_.FullName -like '*.nuspec' } | Select-Object -First 1
        if ($null -eq $nuspecEntry) {
            Write-Diag "        ** missing .nuspec inside $id.$stamp.nupkg"
            $wrong++
            continue
        }
        $reader = [System.IO.StreamReader]::new($nuspecEntry.Open(), [System.Text.Encoding]::UTF8)
        try {
            $nuspecText = $reader.ReadToEnd()
        } finally {
            $reader.Dispose()
        }
    } finally {
        $zip.Dispose()
    }

    [xml]$nuspecXml = $nuspecText
    $nsMgr = [System.Xml.XmlNamespaceManager]::new($nuspecXml.NameTable)
    $nsUri = $nuspecXml.DocumentElement.NamespaceURI
    $nsMgr.AddNamespace('n', $nsUri)

    $versionNode = $nuspecXml.SelectSingleNode('/n:package/n:metadata/n:version', $nsMgr)
    $actualVersion = if ($null -ne $versionNode) { $versionNode.InnerText.Trim() } else { '' }
    Write-Diag "        nuspec version $actualVersion"
    if ($actualVersion -cne $stamp) {
        Write-Diag "        ** nuspec version is '$actualVersion', expected '$stamp'"
        $wrong++
    }

    $tagsNode = $nuspecXml.SelectSingleNode('/n:package/n:metadata/n:tags', $nsMgr)
    $tags = if ($null -ne $tagsNode) { $tagsNode.InnerText } else { '' }
    Write-Diag "        lock-step train $train"
    if ($tags -notmatch "(^|[ ;])lock-step:$([regex]::Escape($train))([ ;]|$)") {
        Write-Diag "        ** nuspec of $id does not carry lock-step:$train in <tags>"
        $wrong++
    }

    $depNodes = $nuspecXml.SelectNodes('//n:dependency', $nsMgr)
    if ($null -ne $depNodes) {
        foreach ($dep in $depNodes) {
            $depId = $dep.GetAttribute('id')
            $depVersion = $dep.GetAttribute('version')
            Write-Diag "        <dependency id=`"$depId`" version=`"$depVersion`" />"
            if ($stampById.ContainsKey($depId)) {
                $expectedPin = "[$($stampById[$depId])]"
                if ($depVersion -cne $expectedPin) {
                    Write-Diag "        ** dependency on $depId does not pin exact version $expectedPin"
                    $wrong++
                }
            }
        }
    }
}

if ($packed -eq 0) {
    Write-Diag '==> 1: dotnet pack produced no packages.'
    exit 1
}
if ($wrong -ne 0) {
    Write-Diag "==> 1: $wrong verification error(s) above. Do not distribute these packages."
    exit 1
}

Write-Diag "==> 0: $packed package(s) packed at $commit with exact lock-step:$train dependencies."

if ($Local) {
    Write-Diag ''
    Write-Diag '==> Add a nuget.config next to your .NET 10 project combining nuget.org and this local feed:'
    Write-Diag '    <?xml version="1.0" encoding="utf-8"?>'
    Write-Diag '    <configuration>'
    Write-Diag '      <packageSources>'
    Write-Diag '        <clear />'
    Write-Diag '        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />'
    $xmlOutDir = [System.Security.SecurityElement]::Escape($outDir)
    Write-Diag "        <add key=`"a2ui-local`" value=`"$xmlOutDir`" />"
    Write-Diag '      </packageSources>'
    Write-Diag '    </configuration>'
    Write-Diag ''
    Write-Diag '==> Then install packages (omit --source so transitive dependencies restore from nuget.org):'
    for ($i = 0; $i -lt $ids.Count; $i++) {
        Write-Diag "    dotnet add package $($ids[$i]) --version $($versions[$i])"
    }
    for ($i = 0; $i -lt $ids.Count; $i++) {
        [Console]::Out.WriteLine("$($ids[$i]) $($versions[$i])")
    }
}
