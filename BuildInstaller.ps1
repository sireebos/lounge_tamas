<#
.SYNOPSIS
    Builds, tests, publishes, digitally signs, and packages Tamas Lounge POS into a Windows installer.
#>
param(
    [switch]$SkipVerify,
    [string]$PfxPath = "",
    [string]$PfxPassword = ""
)

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
Set-Location $repoRoot

Write-Host "==================================================================" -ForegroundColor Cyan
Write-Host "TAMAS LOUNGE POS - RELEASE BUILD & INSTALLER PIPELINE" -ForegroundColor Cyan
Write-Host "==================================================================" -ForegroundColor Cyan

Write-Host "[0/8] Syncing version metadata across project, installer.iss, and version.json..." -ForegroundColor Yellow
[xml]$csprojXml = Get-Content (Join-Path $repoRoot "RestaurantManager.csproj") -Encoding UTF8
$appVersion = ($csprojXml.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1 -ExpandProperty Version).Trim()
if ([string]::IsNullOrWhiteSpace($appVersion)) {
    throw "Could not read <Version> from RestaurantManager.csproj"
}
$fileVersion = if ($appVersion -match '^\d+\.\d+\.\d+$') { "$appVersion.0" } else { $appVersion }
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$issPath = Join-Path $repoRoot "installer.iss"
if (Test-Path $issPath) {
    $issRaw = [System.IO.File]::ReadAllText($issPath)
    $issUpdated = $issRaw `
        -replace '(?m)^(\s*#define\s+MyAppVersion\s+")[^"]+(")', "`${1}$appVersion`${2}" `
        -replace '(?m)^(\s*AppVersion=).*$', "`${1}$appVersion" `
        -replace '(?m)^(\s*AppVerName=).*$', "`${1}Tamas Lounge POS $appVersion" `
        -replace '(?m)^(\s*VersionInfoVersion=).*$', "`${1}$fileVersion" `
        -replace '(?m)^(\s*VersionInfoProductVersion=).*$', "`${1}$appVersion" `
        -replace '(?m)^(\s*OutputBaseFilename=).*$', "`${1}TamasLounge_Setup_v$appVersion"
    if ($issUpdated -ne $issRaw) {
        [System.IO.File]::WriteAllText($issPath, $issUpdated, $utf8NoBom)
        Write-Host "  Synced installer.iss -> v$appVersion" -ForegroundColor DarkGray
    }
}

$versionJsonPath = Join-Path $repoRoot "version.json"
$expectedDownloadUrl = "https://github.com/sireebos/lounge_tamas/releases/download/v$appVersion/TamasLounge_Setup_v$appVersion.exe"
if (Test-Path $versionJsonPath) {
    $vj = Get-Content $versionJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($vj.version -ne $appVersion -or $vj.download_url -ne $expectedDownloadUrl) {
        $vj.version = $appVersion
        $vj.download_url = $expectedDownloadUrl
        $vj.release_date = (Get-Date).ToString("yyyy-MM-dd")
        [System.IO.File]::WriteAllText($versionJsonPath, ($vj | ConvertTo-Json -Depth 4), $utf8NoBom)
        Write-Host "  Synced version.json -> v$appVersion" -ForegroundColor DarkGray
    }
}

Write-Host "[1/8] Building Release configuration..." -ForegroundColor Yellow
dotnet build "RestaurantManager.csproj" -c Release
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

if (-not $SkipVerify) {
    Write-Host "[2/8] Running 14-point automated headless verification suite..." -ForegroundColor Yellow
    dotnet run --project "RestaurantManager.csproj" -c Release --no-build -- --verify
    if ($LASTEXITCODE -ne 0) { throw "Verification suite failed with exit code $LASTEXITCODE" }
} else {
    Write-Host "[2/8] Skipping verification suite (-SkipVerify)." -ForegroundColor DarkYellow
}

Write-Host "[3/8] Regenerating clean default_restaurant.db..." -ForegroundColor Yellow
dotnet run --project "RestaurantManager.csproj" -c Release --no-build -- --generate-default-db
if ($LASTEXITCODE -ne 0) { throw "--generate-default-db failed with exit code $LASTEXITCODE" }

Write-Host "[4/8] Publishing self-contained win-x64 release..." -ForegroundColor Yellow
dotnet publish "RestaurantManager.csproj" -c Release -r win-x64 --self-contained true -o "publish"
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
Copy-Item "default_restaurant.db" "publish\default_restaurant.db" -Force

Write-Host "[5/8] Signing application binaries..." -ForegroundColor Yellow
$signArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "scripts\Sign-Release.ps1", "-Stage", "Binaries")
if (-not [string]::IsNullOrWhiteSpace($PfxPath)) {
    $signArgs += @("-PfxPath", $PfxPath)
    if (-not [string]::IsNullOrEmpty($PfxPassword)) { $signArgs += @("-PfxPassword", $PfxPassword) }
}
powershell @signArgs
if ($LASTEXITCODE -ne 0) { throw "Binary code signing failed with exit code $LASTEXITCODE" }

Write-Host "[6/8] Compiling Inno Setup 6 installer (installer.iss)..." -ForegroundColor Yellow
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) { throw "Inno Setup 6 compiler (ISCC.exe) not found." }

& $iscc "installer.iss"
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed with exit code $LASTEXITCODE" }

Write-Host "[7/8] Signing setup executable and staging trust certificate..." -ForegroundColor Yellow
$instArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "scripts\Sign-Release.ps1", "-Stage", "Installer")
if (-not [string]::IsNullOrWhiteSpace($PfxPath)) {
    $instArgs += @("-PfxPath", $PfxPath)
    if (-not [string]::IsNullOrEmpty($PfxPassword)) { $instArgs += @("-PfxPassword", $PfxPassword) }
}
powershell @instArgs
if ($LASTEXITCODE -ne 0) { throw "Installer signing failed with exit code $LASTEXITCODE" }

Write-Host "[8/8] Syncing signed setup to root TamasLounge_Setup.exe..." -ForegroundColor Yellow
$latestSetup = Get-ChildItem -Path (Join-Path $repoRoot "dist") -Filter "TamasLounge_Setup_v*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($latestSetup) {
    Copy-Item $latestSetup.FullName (Join-Path $repoRoot "TamasLounge_Setup.exe") -Force
}

Write-Host "==================================================================" -ForegroundColor Green
Write-Host "BUILD COMPLETE: $($latestSetup.FullName)" -ForegroundColor Green
Write-Host "==================================================================" -ForegroundColor Green
