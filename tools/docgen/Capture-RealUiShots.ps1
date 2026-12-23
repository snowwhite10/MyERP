<#
.SYNOPSIS
    Capture seeded real API screenshots for WU-DOC-P1-UI-SHOTS / WU-DOC-P1-DEMO-DATA (-Batch all|sys|lists|fi|md|bi|sd|forms|dialogs; -Reset drops and rebuilds the demo database first).
.DESCRIPTION
    Builds both apps, applies migrations to the isolated English demo database
    (default myerp_demo, never the shared myerp development database), runs the
    Development seeder with Seed:Language=en, starts the real API, loads the
    English demo data through the API (tests/e2e/seed-demo-data.mjs), starts the
    production frontend proxy, and runs Playwright capture (ADR-290).
    -Layout writes the screen layouts for the SRS 4.5 wireframes (ui-shots/layout) instead of screenshots (ADR-295).
    No credentials are stored in screenshots or source files.
#>
param([switch]$NoBuild, [switch]$Reset, [switch]$Layout, [ValidateSet('all','sys','lists','fi','md','bi','sd','forms','dialogs','none')][string]$Batch = 'all',
    [ValidatePattern('^myerp_demo[a-z0-9_]*$')][string]$Database = 'myerp_demo')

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
$config = Get-Content -LiteralPath (Join-Path $apiProject 'appsettings.Development.json') -Encoding UTF8 -Raw | ConvertFrom-Json
# Screenshots use their own English demo database so E2E fixtures and Chinese seed names never appear (ADR-290).
$demoConnection = $config.ConnectionStrings.MyErp -replace 'Database=[^;]+', "Database=$Database"
if ($demoConnection -notmatch "Database=$Database;") { throw 'Development connection string has no Database= setting.' }
$env:ConnectionStrings__MyErp = $demoConnection
$env:Seed__Language = 'en'
# Captcha / refresh-token keys of the demo API go to their own Redis database.
$redis = if ($config.Redis.Configuration) { $config.Redis.Configuration } else { 'localhost:6379' }
$env:Redis__Configuration = "$redis,defaultDatabase=1"
if (-not $NoBuild) {
    dotnet build (Join-Path $repoRoot 'src/backend/MyERP.sln') -c Debug --nologo -v q
    CheckExit 'Backend build'
    & (Join-Path $repoRoot 'tools/scripts/Invoke-Frontend.ps1') npx ng build
    CheckExit 'Frontend build'
}
if ($Reset) {
    # Rebuild the demo database from scratch (e.g. after the demo company changed, ADR-294). ConnectionStrings__MyErp
    # already points at the validated myerp_demo* name; the dry run must name it before anything is dropped.
    $efProject = @('-p', (Join-Path $repoRoot 'src/backend/MyERP.Migrations'), '-s', $apiProject)
    $ErrorActionPreference = 'Continue'
    $dryRun = (dotnet ef database drop --dry-run --no-build @efProject 2>&1 | Out-String)
    $ErrorActionPreference = 'Stop'
    CheckExit 'Drop demo database (dry run)'
    if ($dryRun -notmatch "'$Database'") { throw "Refusing to drop: the dry run did not name $Database.`n$dryRun" }
    dotnet ef database drop --force --no-build @efProject
    CheckExit 'Drop demo database'
}
dotnet ef database update --no-build -p (Join-Path $repoRoot 'src/backend/MyERP.Migrations') -s $apiProject --connection $demoConnection
CheckExit 'Migration'
dotnet $apiDll --contentRoot $apiProject --seed
CheckExit 'Seeder'

$admin = @($config.SeedUsers | Where-Object Username -eq 'admin')[0]
if ($null -eq $admin) { throw 'Admin seed user is missing.' }
$env:MYERP_DOC_SHOT_USER = $admin.Username
$env:MYERP_DOC_SHOT_PASSWORD = $admin.Password
$env:MYERP_DOC_SHOT_URL = 'http://127.0.0.1:4301'
$env:MYERP_DOC_SHOT_MODE = if ($Layout) { 'layout' } else { 'screenshot' }
$env:E2E_API_URL = 'http://127.0.0.1:5180'
$env:PLAYWRIGHT_BROWSERS_PATH = Join-Path $repoRoot '.tools/ms-playwright'
$api = $null
$site = $null
try {
    $api = Start-Process -FilePath 'dotnet' -PassThru -WindowStyle Hidden -WorkingDirectory $repoRoot `
        -ArgumentList @($apiDll, '--contentRoot', $apiProject, '--urls', $env:E2E_API_URL) `
        -RedirectStandardOutput (Join-Path $logs 'doc-ui-api.out') -RedirectStandardError (Join-Path $logs 'doc-ui-api.err')
    WaitReady "$($env:E2E_API_URL)/health/ready" $api

    # Windows PowerShell turns the first stderr line of a native command into a terminating error under Stop,
    # which hides the API response the seed reports; let node finish and judge it by its exit code.
    $ErrorActionPreference = 'Continue'
    & $node (Join-Path $e2e 'seed-demo-data.mjs') 2>&1 | ForEach-Object { "$_" }
    $ErrorActionPreference = 'Stop'
    CheckExit 'Demo data'
    if ($Batch -eq 'none') { return }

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
    Remove-Item Env:MYERP_DOC_SHOT_MODE -ErrorAction SilentlyContinue
    Remove-Item Env:E2E_API_URL -ErrorAction SilentlyContinue
    Remove-Item Env:ConnectionStrings__MyErp -ErrorAction SilentlyContinue
    Remove-Item Env:Seed__Language -ErrorAction SilentlyContinue
    Remove-Item Env:Redis__Configuration -ErrorAction SilentlyContinue
}
