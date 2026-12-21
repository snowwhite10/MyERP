<#
.SYNOPSIS
    Inventory English QA screenshots against the SRS 4.4 interface list.
.DESCRIPTION
    This is a source inventory for WU-DOC-P1-UI-SHOTS. A QA image is a
    candidate until its content and provenance are reviewed. Missing images
    must be captured from the seeded application before SDS 4.2 uses them.
#>
param(
    [string]$Output = 'docs/05-doc-sources/ui-shots-inventory.md'
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$sourceRoot = Join-Path $repoRoot 'docs/02-modules'
$qaRoot = Join-Path $repoRoot 'tests/qa'
$realRoot = Join-Path $repoRoot 'docs/05-doc-sources/ui-shots/system'
$target = Join-Path $repoRoot $Output

$interfaces = @{}
foreach ($source in Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Filter 'ui-spec.md') {
    foreach ($line in Get-Content -LiteralPath $source.FullName -Encoding UTF8) {
        if ($line -match '^\|\s*(\d+)\.(\d+)\s*\|\s*([^|]+?)\s*\|') {
            $key = "$($matches[1]).$($matches[2])"
            $name = $matches[3].Trim()
            if ($interfaces.ContainsKey($key) -and $interfaces[$key] -ne $name) {
                throw "Conflicting interface name for $key in $($source.FullName)"
            }
            $interfaces[$key] = $name
        }
    }
}

$qaFiles = @{}
foreach ($file in Get-ChildItem -LiteralPath $qaRoot -Recurse -File -Filter '*-en.png') {
    if ($file.Name -notmatch '^(\d+\.\d+)-') { continue }
    $key = $matches[1]
    if (-not $qaFiles.ContainsKey($key)) { $qaFiles[$key] = @() }
    $qaFiles[$key] += $file
}
$realFiles = @{}
if (Test-Path -LiteralPath $realRoot) {
    foreach ($file in Get-ChildItem -LiteralPath $realRoot -File -Filter '*-en.png') {
        if ($file.Name -notmatch '^(\d+\.\d+)-') { continue }
        $key = $matches[1]
        if (-not $realFiles.ContainsKey($key)) { $realFiles[$key] = @() }
        $realFiles[$key] += $file
    }
}

function RelativePath([System.IO.FileInfo]$File) {
    if ($null -eq $File) { return 'MISSING' }
    return $File.FullName.Substring($repoRoot.Length + 1).Replace('\', '/')
}

function Candidate([object[]]$Files, [string]$Suffix) {
    if (-not $Files) { return $null }
    return @($Files | Where-Object { $null -ne $_ -and $_.Name.EndsWith($Suffix, [StringComparison]::Ordinal) } |
        Sort-Object FullName | Select-Object -First 1)[0]
}

$builder = [System.Text.StringBuilder]::new()
[void]$builder.AppendLine('# English UI screenshot inventory')
[void]$builder.AppendLine()
[void]$builder.AppendLine('Source: SRS 4.4 interface tables in `docs/02-modules/*/ui-spec.md`. `system/` images were captured with a seeded real API. Existing QA images are candidates until their content and provenance are reviewed. A missing entry cannot be filled with an error, empty, translated, or prototype image.')
[void]$builder.AppendLine()
[void]$builder.AppendLine('`Normal light` and `Normal dark` show only the exact `normal-*-en.png` QA variant. Other English QA variants remain available in `tests/qa/` for manual review; they are deliberately not selected by this inventory.')
[void]$builder.AppendLine()
[void]$builder.AppendLine('| Interface | Name | Seeded real light | Seeded real dark | Normal light QA candidate | Normal dark QA candidate | Other English QA variants |')
[void]$builder.AppendLine('|---|---|---|---|---|---|---:|')

$lightCount = 0
$darkCount = 0
$realLightCount = 0
$realDarkCount = 0
foreach ($key in @($interfaces.Keys | Sort-Object { [int]($_ -split '\.')[0] }, { [int]($_ -split '\.')[1] })) {
    $files = if ($qaFiles.ContainsKey($key)) { @($qaFiles[$key]) } else { @() }
    $real = if ($realFiles.ContainsKey($key)) { @($realFiles[$key]) } else { @() }
    $light = Candidate $files '-normal-light-en.png'
    $dark = Candidate $files '-normal-dark-en.png'
    $realLight = Candidate $real '-normal-light-en.png'
    $realDark = Candidate $real '-normal-dark-en.png'
    if ($null -ne $light) { $lightCount++ }
    if ($null -ne $dark) { $darkCount++ }
    if ($null -ne $realLight) { $realLightCount++ }
    if ($null -ne $realDark) { $realDarkCount++ }
    $other = @($files | Where-Object { $_.FullName -ne $light.FullName -and $_.FullName -ne $dark.FullName }).Count
    $name = $interfaces[$key].Replace('|', '\|')
    [void]$builder.AppendLine("| $key | $name | $(RelativePath $realLight) | $(RelativePath $realDark) | $(RelativePath $light) | $(RelativePath $dark) | $other |")
}

[void]$builder.AppendLine()
[void]$builder.AppendLine("Inventory: $($interfaces.Count) interfaces; $realLightCount seeded real light and $realDarkCount seeded real dark images; $lightCount exact normal English light QA candidates; $darkCount exact normal English dark QA candidates. QA candidates still need provenance and content review before use in SRS 4.5 or SDS 4.2.")

$directory = Split-Path -Parent $target
if (-not (Test-Path -LiteralPath $directory)) { New-Item -ItemType Directory -Path $directory -Force | Out-Null }
[System.IO.File]::WriteAllText($target, $builder.ToString(), [System.Text.UTF8Encoding]::new($false))
Write-Output "Inventory: $($interfaces.Count) interfaces, $realLightCount/$realDarkCount real light/dark, $lightCount/$darkCount QA light/dark; $target"
