<#
.SYNOPSIS
    Digitally signs Tamas Lounge POS binaries and the Inno Setup installer using Authenticode SHA-256.
    Supports either a commercial/Azure PFX code signing certificate (-PfxPath) or auto-provisions a
    local RSA-2048 Code Signing certificate for imax Digital Fusion and exports its public .cer.
#>
param(
    [ValidateSet("CertOnly", "Binaries", "Installer", "All")]
    [string]$Stage = "All",
    [string]$PfxPath = "",
    [string]$PfxPassword = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path $PSScriptRoot -Parent
$certsDir = Join-Path $repoRoot "certs"
$distDir = Join-Path $repoRoot "dist"
$publishDir = Join-Path $repoRoot "publish"
$publicCerPath = Join-Path $certsDir "imaxDigitalFusion_CodeSigning.cer"

if (-not (Test-Path $certsDir)) {
    New-Item -ItemType Directory -Path $certsDir -Force | Out-Null
}
if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

function Get-OrCreateSigningCertificate {
    if (-not [string]::IsNullOrWhiteSpace($PfxPath) -and (Test-Path $PfxPath)) {
        Write-Host "Loading code signing certificate from PFX: $PfxPath"
        if ([string]::IsNullOrEmpty($PfxPassword)) {
            $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($PfxPath)
        } else {
            $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(
                $PfxPath,
                $PfxPassword,
                [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable
            )
        }
        Export-Certificate -Cert $cert -FilePath $publicCerPath -Force | Out-Null
        return $cert
    }

    $existing = Get-ChildItem "Cert:\CurrentUser\My" -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -like "*CN=imax Digital Fusion*" -and $_.NotAfter -gt (Get-Date).AddDays(30) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -eq $existing) {
        Write-Host "Generating RSA-2048 SHA-256 Code Signing certificate for imax Digital Fusion..."
        $existing = New-SelfSignedCertificate `
            -Type CodeSigningCert `
            -Subject "CN=imax Digital Fusion, O=imax Digital Fusion, C=NG" `
            -FriendlyName "imax Digital Fusion Code Signing" `
            -KeyAlgorithm RSA `
            -KeyLength 2048 `
            -HashAlgorithm SHA256 `
            -KeyUsage DigitalSignature `
            -CertStoreLocation "Cert:\CurrentUser\My" `
            -NotAfter (Get-Date).AddYears(5)
    } else {
        Write-Host "Using existing Code Signing certificate: $($existing.Thumbprint)"
    }

    Export-Certificate -Cert $existing -FilePath $publicCerPath -Force | Out-Null

    # Add to TrustedPublisher non-interactively (only add to LocalMachine\Root when already elevated)
    $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator
    )
    if ($isAdmin) {
        Import-Certificate -FilePath $publicCerPath -CertStoreLocation "Cert:\LocalMachine\Root" | Out-Null
        Import-Certificate -FilePath $publicCerPath -CertStoreLocation "Cert:\LocalMachine\TrustedPublisher" | Out-Null
    } else {
        Import-Certificate -FilePath $publicCerPath -CertStoreLocation "Cert:\CurrentUser\TrustedPublisher" | Out-Null
    }

    return $existing
}

function Invoke-AuthenticodeSign {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [Parameter(Mandatory = $true)][System.Security.Cryptography.X509Certificates.X509Certificate2]$Cert
    )

    if (-not (Test-Path $FilePath)) {
        throw "File to sign not found: $FilePath"
    }

    Write-Host "Signing $FilePath ..."
    $sig = $null
    try {
        if (-not [string]::IsNullOrWhiteSpace($TimestampUrl)) {
            $sig = Set-AuthenticodeSignature -FilePath $FilePath -Certificate $Cert -HashAlgorithm SHA256 -TimestampServer $TimestampUrl -ErrorAction Stop
        }
    } catch {
        Write-Warning "Timestamp server unavailable ($($_.Exception.Message)); signing offline without timestamp..."
        $sig = $null
    }

    if ($null -eq $sig -or $sig.Status -eq 'NotSigned' -or $null -eq $sig.SignerCertificate) {
        $sig = Set-AuthenticodeSignature -FilePath $FilePath -Certificate $Cert -HashAlgorithm SHA256
    }

    $verify = Get-AuthenticodeSignature -FilePath $FilePath
    if ($verify.Status -eq 'NotSigned' -or $null -eq $verify.SignerCertificate) {
        throw "Authenticode signature failed for $FilePath (Status=$($verify.Status), Message=$($verify.StatusMessage))"
    }

    Write-Host "  Signed: Subject=$($verify.SignerCertificate.Subject) | Status=$($verify.Status)"
}

$cert = Get-OrCreateSigningCertificate
Write-Host "Exported public publisher certificate to: $publicCerPath"

if ($Stage -eq "Binaries" -or $Stage -eq "All") {
    $targets = @(
        (Join-Path $publishDir "TamasLounge.exe"),
        (Join-Path $publishDir "TamasLounge.dll")
    )
    foreach ($t in $targets) {
        Invoke-AuthenticodeSign -FilePath $t -Cert $cert
    }
}

if ($Stage -eq "Installer" -or $Stage -eq "All") {
    $setupExe = Get-ChildItem -Path $distDir -Filter "TamasLounge_Setup_v*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($null -eq $setupExe) {
        throw "No installer executable found in $distDir"
    }
    Invoke-AuthenticodeSign -FilePath $setupExe.FullName -Cert $cert

    Copy-Item $publicCerPath (Join-Path $distDir "imaxDigitalFusion_CodeSigning.cer") -Force
    Copy-Item (Join-Path $PSScriptRoot "Install-TrustedCertificate.ps1") (Join-Path $distDir "Install-TrustedCertificate.ps1") -Force

    $batContent = @"
@echo off
title Tamas Lounge POS - Trust Publisher Certificate
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-TrustedCertificate.ps1" -CertPath "%~dp0imaxDigitalFusion_CodeSigning.cer"
if %ERRORLEVEL% EQU 0 (
    echo.
    echo You can now run the Tamas Lounge POS Setup wizard with Trusted Publisher status.
)
pause
"@
    Set-Content -Path (Join-Path $distDir "Trust-Publisher-Certificate.bat") -Value $batContent -Encoding ASCII
}

Write-Host "Code signing stage '$Stage' completed."
