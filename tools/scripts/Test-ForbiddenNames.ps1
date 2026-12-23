<#
.SYNOPSIS
  掃描已追蹤的檔案，檢查 MASTER_PROMPT 第 15 節「內部參考與名稱」列出的範圍有沒有禁用名稱；發現即以 1 結束。
.DESCRIPTION
  範圍：src、tests、database、docs/01-architecture、docs/02-modules、docs/05-doc-sources、README.md（內容與檔名）。
  既有 ADR 不得改寫（第 18 節），所以 ADR-001～ADR-292 不掃描；其後新增的 ADR 照樣檢查（ADR-293）。
#>
$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false) } catch { }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$scope = @('src', 'tests', 'database', 'docs/01-architecture', 'docs/02-modules', 'docs/05-doc-sources', 'README.md')
# 以字元碼組成漢字，避免 Windows PowerShell 5.1 按系統字碼頁誤讀
$wei = [char]0x5FAE
$pattern = 'blue[ _-]*whale|lanwei|' + [char]0x85CD + $wei + '|' + [char]0x84DD + $wei
$lastExemptAdr = 292

$files = @(git -C $root -c core.quotepath=off ls-files -- $scope)
if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) { Write-Host 'git ls-files failed'; exit 2 }
$textExt = '\.(cs|ts|js|mjs|json|config|xml|yml|yaml|md|ps1|psm1|sql|txt|html|scss|css|svg|props|targets|csproj|sln)$'
$hits = @()
foreach ($file in $files) {
    if ($file -match '^docs/01-architecture/adr/ADR-(\d+)' -and [int]$Matches[1] -le $lastExemptAdr) { continue }
    if ($file -match $pattern) { $hits += "$file  (file name)" }
    if ($file -notmatch $textExt) { continue }
    $path = Join-Path $root $file
    if (-not (Test-Path -LiteralPath $path)) { continue }
    foreach ($m in @(Select-String -LiteralPath $path -Pattern $pattern -Encoding UTF8)) {
        $hits += '{0}:{1}  {2}' -f $file, $m.LineNumber, $m.Line.Trim()
    }
}
if ($hits.Count -gt 0) {
    Write-Host ('Forbidden names: {0}' -f $hits.Count)
    $hits | ForEach-Object { Write-Host "  $_" }
    exit 1
}
Write-Host ('Forbidden names: 0 ({0} files listed)' -f $files.Count)
exit 0
