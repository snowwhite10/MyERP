<#
.SYNOPSIS
    Capture seeded real API screenshots for WU-DOC-P1-UI-SHOTS (-Batch all|sys|lists|fi|md|bi|sd|forms).
.DESCRIPTION
    Builds both apps, applies migrations, runs the Development seeder, starts
    the real API and production frontend proxy, and runs Playwright capture.
    No credentials are stored in screenshots or source files.
#>
param([switch]$NoBuild, [ValidateSet('all','sys','lists','fi','md','bi','sd','forms')][string]$Batch = 'all')

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$apiProject = Join-Path $repoRoot 'src/backend/MyERP.Api'
$apiDll = Join-Path $apiProject 'bin/Debug/net10.0/MyERP.Api.dll'
$nodeVersion = (Get-Content -LiteralPath (Join-Path $repoRoot '.nvmrc') -Encoding UTF8 -Raw).Trim().TrimStart('v')
$node = Join-Path $repoRoot ".tools/node-v$nodeVersion-win-x64/node.exe"
$e2e = Join-Path $repoRoot 'tests/e2e'
$logs = Join-Path $repoRoot 'logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null

function CheckExit([string]$Step) {
    if ($LASTEXITCODE -ne 0) { throw "$Step failed with exit code $LASTEXITCODE" }
}
function WaitReady([string]$Url, [System.Diagnostics.Process]$Process) {
    for ($i = 0; $i -lt 60; $i++) {
        if ($Process.HasExited) { throw "$Url process exited: $($Process.ExitCode)" }
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri $Url -TimeoutSec 5
            if ($response.StatusCode -eq 200) { return }
        } catch { Start-Sleep -Seconds 1 }
    }
    throw "Timed out waiting for $Url"
}

if (-not (Test-Path -LiteralPath $node)) { throw 'Portable Node is missing; run Invoke-Frontend.ps1 npm ci first.' }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
if (-not $NoBuild) {
    dotnet build (Join-Path $repoRoot 'src/backend/MyERP.sln') -c Debug --nologo -v q
    CheckExit 'Backend build'
    & (Join-Path $repoRoot 'tools/scripts/Invoke-Frontend.ps1') npx ng build
    CheckExit 'Frontend build'
}
dotnet ef database update --no-build -p (Join-Path $repoRoot 'src/backend/MyERP.Migrations') -s $apiProject
CheckExit 'Migration'
dotnet $apiDll --contentRoot $apiProject --seed
CheckExit 'Seeder'

$config = Get-Content -LiteralPath (Join-Path $apiProject 'appsettings.Development.json') -Encoding UTF8 -Raw | ConvertFrom-Json
$admin = @($config.SeedUsers | Where-Object Username -eq 'admin')[0]
if ($null -eq $admin) { throw 'Admin seed user is missing.' }
$env:MYERP_DOC_SHOT_USER = $admin.Username
$env:MYERP_DOC_SHOT_PASSWORD = $admin.Password
$env:MYERP_DOC_SHOT_URL = 'http://127.0.0.1:4301'
$env:E2E_API_URL = 'http://127.0.0.1:5180'
$env:PLAYWRIGHT_BROWSERS_PATH = Join-Path $repoRoot '.tools/ms-playwright'
$api = $null
$site = $null
try {
    $api = Start-Process -FilePath 'dotnet' -PassThru -WindowStyle Hidden -WorkingDirectory $repoRoot `
        -ArgumentList @($apiDll, '--contentRoot', $apiProject, '--urls', $env:E2E_API_URL) `
        -RedirectStandardOutput (Join-Path $logs 'doc-ui-api.out') -RedirectStandardError (Join-Path $logs 'doc-ui-api.err')
    WaitReady "$($env:E2E_API_URL)/health/ready" $api

    $site = Start-Process -FilePath $node -PassThru -WindowStyle Hidden -WorkingDirectory $e2e `
        -ArgumentList @('serve-dist.mjs', '--port', '4301') `
        -RedirectStandardOutput (Join-Path $logs 'doc-ui-site.out') -RedirectStandardError (Join-Path $logs 'doc-ui-site.err')
    WaitReady $env:MYERP_DOC_SHOT_URL $site

    Push-Location $e2e
    try {
        & $node 'capture-doc-ui.mjs' $Batch
        CheckExit 'Playwright capture'
    } finally { Pop-Location }
} finally {
    if ($site -and -not $site.HasExited) { Stop-Process -Id $site.Id -Force }
    if ($api -and -not $api.HasExited) { Stop-Process -Id $api.Id -Force }
    Remove-Item Env:MYERP_DOC_SHOT_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item Env:MYERP_DOC_SHOT_USER -ErrorAction SilentlyContinue
    Remove-Item Env:MYERP_DOC_SHOT_URL -ErrorAction SilentlyContinue
    Remove-Item Env:E2E_API_URL -ErrorAction SilentlyContinue
}
